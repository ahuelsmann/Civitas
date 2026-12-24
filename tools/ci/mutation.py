"""Run from the repository root. Each shard uses the unchanged Core test project."""
import json
import subprocess
import sys
from collections import Counter
from pathlib import Path

CORE = "src/Civitas.Core/"
CONFIG = Path("stryker-config.json")
SHARDS = {
    "terrain": ("Generation", "World", "Weather"),
    "simulation": ("Simulation",),
    "agents": ("AI", "Events"),
    "settlements": ("Catalogs", "City", "Economy", "Sites"),
    "space": ("Space",),
    "universe": ("Universe", "Improvements"),
    "units-progression": ("Units", "Progression"),
}
# Split timeout-prone groups by whole source files. New files stay
# with their folder owner unless explicitly moved to a smaller shard.
SPLITS = {
    "universe-builder": ("universe", {
        "Universe/UniverseBuilder.cs",
    }),
    "galaxies": ("terrain", {
        "Generation/DeterministicNoise.cs",
        "Generation/GalaxyGenerator.cs",
        "Generation/GalaxyMap.cs",
        "Generation/PlanetDescriptor.cs",
        "Generation/PlanetMap.cs",
        "Generation/WorldSeed.cs",
    }),
    "solar-weather": ("terrain", {
        "Generation/StarSystemGenerator.RealSol.cs",
        "Weather/WeatherCell.cs",
        "Weather/WeatherGrid.cs",
        "Weather/WeatherKind.cs",
        "Weather/WeatherSimulation.cs",
    }),
    "biomes": ("terrain", {
        "Generation/PlanetMapGenerator.Biomes.cs",
        "Generation/PlanetMapGenerator.ExoticArchetypes.cs",
    }),
    "templates": ("terrain", {
        "Generation/PlanetMapGenerator.BiomeBands.cs",
        "Generation/PlanetMapGenerator.CatalogBiomes.cs",
        "Generation/PlanetMapGenerator.EarthTemplateV4.cs",
        "Generation/PlanetMapGenerator.MarsV4.cs",
    }),
    "planets": ("terrain", {
        "Generation/PlanetMapGenerator.cs",
        "Generation/PlanetMapGenerator.DepositTables.cs",
        "Generation/PlanetMapGenerator.Parallel.cs",
        "Generation/PlanetMapGenerator.Rivers.cs",
    }),
    "planet-geography": ("terrain", {
        "Generation/PlanetMapGenerator.BordersAndDeposits.cs",
        "Generation/PlanetMapGenerator.Continents.cs",
        "Generation/PlanetMapGenerator.Foothills.cs",
    }),
    "variants": ("simulation", {
        "Simulation/TerrainVariantCatalog.cs",
    }),
    "actions": ("simulation", {
        "Simulation/PlanetTurnSession.RivalsAndWeather.cs",
        "Simulation/PlanetTurnSession.SitesAndCities.cs",
        "Simulation/PlanetTurnSession.UnitsAndActions.cs",
        "Simulation/PlanetTurnSession.Yields.cs",
    }),
}
DETECTED = {"Killed", "Timeout"}
VALID = DETECTED | {"Survived", "NoCoverage"}
STATUSES = VALID | {"CompileError", "RuntimeError", "Ignored"}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def roster(files):
    groups = {name: set() for name in SHARDS}
    for path in files:
        owners = [name for name, folders in SHARDS.items()
                  if path.startswith(tuple(folder + "/" for folder in folders))]
        require(len(owners) == 1, f"{path} must have exactly one owner, got {owners}")
        groups[owners[0]].add(path)
    for target, (source, paths) in SPLITS.items():
        require(target not in groups and source in SHARDS and paths <= groups[source],
                f"Invalid, overlapping or stale split: {target}")
        groups[source] -= paths
        groups[target] = paths.copy()
    require(all(groups.values()), "Empty Core mutation shard")
    return groups


def configure(name, files):
    config = json.loads(CONFIG.read_text())
    settings = config["stryker-config"]
    # Only the combined score decides the gate. Tool/test failures still fail the job.
    settings["thresholds"]["break"] = 0
    settings["mutate"] = ["**/" + path for path in sorted(files)]
    Path("artifacts").mkdir(exist_ok=True)
    Path(f"artifacts/{name}.json").write_text(json.dumps(config, indent=2))
    print(f"{name}: {len(files)} source files")


def unique_keys(items):
    result = {}
    for key, value in items:
        require(key not in result, f"Duplicate JSON key: {key}")
        result[key] = value
    return result


def read_counts(report, expected):
    data = json.loads(report.read_text(encoding="utf-8-sig"), object_pairs_hook=unique_keys)
    counts = Counter()
    seen = set()
    for path, file in data["files"].items():
        mutants = file["mutants"]
        require(isinstance(mutants, list), f"Invalid mutants in {path}")
        # Stryker.NET 5.2 emits placeholders for files excluded by the mutate filter.
        if file["language"] == "none" and not mutants:
            continue
        path = path.replace("\\", "/").split("/" + CORE)[-1]
        require(file["language"] == "cs" and path in expected and path not in seen,
                f"Unexpected or duplicate source file: {path}")
        seen.add(path)
        ids = set()
        for mutant in mutants:
            key, status = mutant["id"], mutant["status"]
            require(isinstance(key, str) and key and key not in ids, f"Invalid mutant ID in {path}")
            ids.add(key)
            require(status in STATUSES, f"Invalid or unfinished mutant in {path}: {status}")
            counts[status] += 1
    require(seen == expected, f"{report}: missing source files {sorted(expected - seen)}")
    require(any(counts[s] for s in VALID), f"No scored mutants in {report}")
    return counts


def verdict(directory, groups, result):
    require(result == "success", f"Mutation matrix did not succeed: {result}")
    groups = {"stryker-core-" + name: files for name, files in groups.items()}
    require({p.name for p in directory.iterdir()} == set(groups), "Unexpected or missing shards")
    total = Counter()
    for name, files in groups.items():
        reports = list((directory / name).rglob("mutation-report.json"))
        require(len(reports) == 1, f"Expected one report for {name}, got {len(reports)}")
        counts = read_counts(reports[0], files)
        print(f"{name}: {dict(counts)}")
        total.update(counts)
    # Match Stryker.NET ProjectComponent.GetMutationScore, without rounding at the gate.
    detected = sum(total[s] for s in DETECTED)
    valid = sum(total[s] for s in VALID)
    threshold = json.loads(CONFIG.read_text())["stryker-config"]["thresholds"]["break"]
    require(threshold >= 70, "Core mutation threshold must be at least 70%")
    print(f"Core: {detected}/{valid} = {100 * detected / valid:.3f}% (required {threshold}%)")
    require(100 * detected >= threshold * valid, "Core mutation score below threshold")


def tracked_sources():
    tracked = subprocess.check_output(["git", "ls-files", "-z", "--", CORE + "*.cs"]).decode()
    return {path.removeprefix(CORE) for path in tracked.split("\0") if path}


if __name__ == "__main__":
    groups = roster(tracked_sources())
    if sys.argv[1] == "configure":
        configure(sys.argv[2], groups[sys.argv[2]])
    elif sys.argv[1] == "verdict":
        verdict(Path("artifacts/reports"), groups, sys.argv[2])
    else:
        sys.exit("Expected configure <shard> or verdict <matrix-result>")
