using System.Globalization;

namespace Civitas.Rendering.Contracts.Space;

/// <summary>
/// Deterministic generator for the canonical Civitas 3 spiral galaxy blueprint.
/// </summary>
public static class GalaxyBlueprintGenerator
{
    public const int CanonicalSeed = 2026114;

    private sealed record StarSeed(
        string Id,
        string Name,
        StarSpectralKind Spectral,
        float X,
        float Y,
        float Z,
        float StarRadius,
        string RingAccent,
        int PlanetCount,
        string DescriptionDe,
        string DescriptionEn);

    /// <summary>
    /// Creates the canonical 3-arm spiral galaxy with 30 named star systems (including SOL and KEPLER),
    /// 3 glowing orange-amber Wormholes, and a connected Master-of-Orion-style star-lane constellation web.
    /// </summary>
    public static GalaxyMapBlueprint CreateCanonicalCivitasGalaxy()
    {
        IReadOnlyList<StarSeed> seeds = CreateCanonicalStarSeeds();
        var systems = new List<StarSystemBlueprint>(seeds.Count);
        int state = CanonicalSeed;

        foreach (StarSeed seed in seeds)
        {
            IReadOnlyList<PlanetBodyBlueprint> planets = seed.Id switch
            {
                "sol" => CreateSolPlanets(),
                "kepler" => CreateKeplerPlanets(),
                _ when seed.Spectral == StarSpectralKind.Wormhole => [],
                _ => CreateProceduralPlanets(seed.Id, seed.Name, seed.PlanetCount, ref state),
            };

            systems.Add(new StarSystemBlueprint(
                Id: seed.Id,
                Name: seed.Name,
                SpectralKind: seed.Spectral,
                GalaxyX: seed.X,
                GalaxyY: seed.Y,
                GalaxyZ: seed.Z,
                StarRadius: seed.StarRadius,
                RingAccent: seed.RingAccent,
                DescriptionDe: seed.DescriptionDe,
                DescriptionEn: seed.DescriptionEn,
                Planets: planets));
        }

        IReadOnlyList<StarLaneBlueprint> lanes = BuildConstellationLanes(systems);

        return new GalaxyMapBlueprint(
            Name: "Civitas 3 — Milchstraße & Orion-Sektor",
            Seed: CanonicalSeed,
            GalaxyRadius: 48.0f,
            DefaultSystemId: "sol",
            Systems: systems,
            StarLanes: lanes);
    }

    private static IReadOnlyList<StarSeed> CreateCanonicalStarSeeds()
    {
        return
        [
            // Arm 1 (South-West -> West -> North-West) — Sol Sector (Cyan)
            new("sol", "SOL", StarSpectralKind.YellowG, -15.5f, 0.3f, 15.0f, 1.35f, "cyan", 8,
                "Heimatsystem der Menschheit mit der blauen Erde und den Gasriesen.",
                "Humanity's home system with temperate Earth and outer gas giants."),
            new("proxima", "PROXIMA", StarSpectralKind.RedDwarfM, -24.5f, -0.4f, 19.5f, 0.92f, "cyan", 3,
                "Nächster Nachbarstern im Sol-Sektor mit felsigen inneren Welten.",
                "Nearest neighbor in the Sol sector with rocky inner worlds."),
            new("sirius", "SIRIUS", StarSpectralKind.BlueWhiteB, -26.0f, 0.5f, 9.0f, 1.28f, "cyan", 4,
                "Strahlender Doppelstern am Rand des Orion-Spiralarms.",
                "Radiant blue-white beacon along the Orion spiral arm."),
            new("orion", "ORION", StarSpectralKind.BlueWhiteB, -35.5f, -0.6f, 13.5f, 1.30f, "cyan", 5,
                "Sternenreiche Nebelregion mit ressourcenreichen Gasplaneten.",
                "Nebula-rich star system with resource-bearing gas giants."),
            new("ceti", "CETI", StarSpectralKind.YellowG, -35.0f, 0.2f, 2.5f, 1.12f, "none", 4,
                "Ruhiger Gelber Zwerg mit aussichtsreichen Ozeanwelten.",
                "Calm yellow dwarf with promising ocean worlds."),
            new("rigel", "RIGEL", StarSpectralKind.BlueWhiteB, -42.5f, 0.8f, -4.0f, 1.36f, "none", 3,
                "Blauer Überriese am äußeren westlichen Spiralarm.",
                "Blue supergiant anchoring the outer western spiral arm."),
            new("capella", "CAPELLA", StarSpectralKind.YellowG, -29.0f, -0.3f, -7.5f, 1.18f, "violet", 4,
                "Goldenes Sternensystem am Übergang zum nördlichen Sektor.",
                "Golden star system bridging the northern frontier."),
            new("polaris", "POLARIS", StarSpectralKind.YellowG, -20.5f, 0.6f, -15.5f, 1.22f, "violet", 5,
                "Navigations-Leuchtfeuer hoch über der galaktischen Ebene.",
                "Navigation beacon high above the galactic plane."),
            new("auriga", "AURIGA", StarSpectralKind.OrangeK, -33.5f, -0.5f, -16.5f, 1.05f, "none", 3,
                "Orangener K-Stern inmitten alter Staubwolken.",
                "Orange K-type star nestled inside ancient dust lanes."),
            new("perseus", "PERSEUS", StarSpectralKind.BlueWhiteB, -12.0f, 0.4f, -19.5f, 1.18f, "violet", 4,
                "Junger heißer Stern im nördlichen Perseus-Arm.",
                "Young luminous star along the northern Perseus arm."),

            // Arm 2 (North -> North-East -> East) — Kepler & Lyra Sector (Emerald / Violet)
            new("kepler", "KEPLER", StarSpectralKind.OrangeK, 14.5f, 0.4f, -11.5f, 1.26f, "emerald", 5,
                "Heimat des üppigen Exoplaneten Kepler-442b und eines beringten Gasriesen.",
                "Home to the lush exoplanet Kepler-442b and a ringed gas giant."),
            new("lyra", "LYRA", StarSpectralKind.BlueWhiteB, -2.5f, -0.3f, -14.5f, 1.20f, "violet", 4,
                "Kristallklarer Stern oberhalb des galaktischen Kerns.",
                "Crystalline star poised north of the galactic core."),
            new("vega", "VEGA", StarSpectralKind.BlueWhiteB, 6.5f, 0.7f, -19.0f, 1.30f, "emerald", 5,
                "Heller blauer Hauptreihenstern mit dichtem Trümmerring.",
                "Bright blue main-sequence star with a rich planetary disk."),
            new("deneb", "DENEB", StarSpectralKind.BlueWhiteB, 21.5f, -0.4f, -19.5f, 1.34f, "emerald", 4,
                "Fernes Leuchtfeuer im äußeren nordöstlichen Arm.",
                "Distant beacon along the outer northeastern arm."),
            new("cygnus", "CYGNUS", StarSpectralKind.YellowG, 29.0f, 0.5f, -12.0f, 1.15f, "emerald", 5,
                "Wichtiger Knotenpunkt zwischen Kepler und den äußeren Sektoren.",
                "Key crossroads linking Kepler to the outer sectors."),
            new("altair", "ALTAIR", StarSpectralKind.BlueWhiteB, 23.0f, -0.2f, -2.5f, 1.24f, "none", 4,
                "Schnell rotierender weiß-blauer Stern am Ostrand des Kerns.",
                "Fast-spinning blue-white star east of the galactic core."),
            new("aquila", "AQUILA", StarSpectralKind.OrangeK, 35.5f, 0.6f, -3.5f, 1.08f, "none", 3,
                "Ruhiges Grenzsystem am äußeren Rand der Galaxie.",
                "Quiet frontier system along the outer galactic rim."),
            new("draco", "DRACO", StarSpectralKind.RedDwarfM, 39.5f, -0.5f, 6.0f, 0.96f, "violet", 4,
                "Roter Stern in einem alten, metallreichen Sternhaufen.",
                "Red star inside an ancient metal-rich cluster."),
            new("arcturus", "ARCTURUS", StarSpectralKind.OrangeK, 17.5f, 0.3f, 8.5f, 1.32f, "amber", 5,
                "Leuchtender orangener Riese mit weiten Planetenbahnen.",
                "Luminous orange giant with wide planetary orbits."),
            new("antares", "ANTARES", StarSpectralKind.RedDwarfM, 28.5f, -0.6f, 13.5f, 1.35f, "amber", 4,
                "Tiefroter Überriese im südöstlichen Sektor.",
                "Deep crimson supergiant in the southeastern sector."),

            // Arm 3 (South-East -> South -> Inner Rim)
            new("spica", "SPICA", StarSpectralKind.BlueWhiteB, 14.0f, 0.5f, 19.0f, 1.22f, "none", 3,
                "Heißes Doppelsternsystem auf dem südlichen Bogen.",
                "Hot binary star system along the southern arc."),
            new("regulus", "REGULUS", StarSpectralKind.BlueWhiteB, 4.5f, -0.4f, 15.0f, 1.18f, "none", 4,
                "Südliches Kern-Tor zwischen Sol und Arcturus.",
                "Southern core gateway between Sol and Arcturus."),
            new("hydra", "HYDRA", StarSpectralKind.OrangeK, -5.5f, 0.2f, 21.0f, 1.10f, "none", 5,
                "Weitläufiges Planetensystem mit vereisten Außenwelten.",
                "Expansive planetary system with icy outer worlds."),
            new("corvus", "CORVUS", StarSpectralKind.YellowG, -15.0f, -0.5f, 25.0f, 1.08f, "none", 3,
                "Südlicher Außenposten hinter dem Sol-Sektor.",
                "Southern outpost beyond the Sol sector."),
            new("carina", "CARINA", StarSpectralKind.BlueWhiteB, 25.5f, 0.4f, 23.0f, 1.26f, "amber", 4,
                "Sternengeburtsregion im fernen Südosten.",
                "Star-forming region in the far southeast."),
            new("vela", "VELA", StarSpectralKind.OrangeK, 5.5f, 0.6f, 25.5f, 1.06f, "none", 3,
                "Verbindet die südlichen Handelsrouten der Galaxie.",
                "Links the southern trade routes of the galaxy."),
            new("phoenix", "PHOENIX", StarSpectralKind.RedDwarfM, -34.5f, 0.4f, 22.5f, 0.98f, "none", 2,
                "Entlegener Roter Zwerg am südwestlichen Rand.",
                "Remote red dwarf at the southwestern rim."),
            new("centauri", "CENTAURI", StarSpectralKind.YellowG, -14.0f, -0.2f, 4.5f, 1.16f, "cyan", 4,
                "Inneres Kern-Brückensystem nahe Sol.",
                "Inner core-bridge system close to Sol."),
            new("cassiopeia", "CASSIOPEIA", StarSpectralKind.YellowG, -16.5f, 0.5f, -6.0f, 1.14f, "violet", 3,
                "Leuchtender Wachtposten westlich des galaktischen Kerns.",
                "Bright sentinel west of the galactic core."),
            new("andromeda-gate", "TARANDUS", StarSpectralKind.OrangeK, 12.5f, -0.3f, -1.5f, 1.12f, "emerald", 4,
                "Inneres Tor östlich des leuchtenden Galaxiekerns.",
                "Inner gateway east of the luminous galactic core."),

            // 3 Glowing Orange-Amber Wormholes
            new("wormhole-alpha", "WORMHOLE", StarSpectralKind.Wormhole, -23.0f, 0.1f, -23.5f, 1.15f, "amber", 0,
                "Instabiler Wurmloch-Korridor im Nordwest-Sektor.",
                "Unstable wormhole corridor in the northwest sector."),
            new("wormhole-beta", "WORMHOLE", StarSpectralKind.Wormhole, 34.0f, -0.2f, 18.5f, 1.15f, "amber", 0,
                "Tiefraum-Wurmloch im fernen Südost-Spiralarm.",
                "Deep-space wormhole in the far southeast spiral arm."),
            new("wormhole-gamma", "WORMHOLE", StarSpectralKind.Wormhole, -41.0f, 0.2f, 7.5f, 1.15f, "amber", 0,
                "Äußeres Wurmloch-Tor am Westrand der Galaxie.",
                "Outer wormhole gate at the western rim of the galaxy."),
        ];
    }

    private static IReadOnlyList<PlanetBodyBlueprint> CreateSolPlanets()
    {
        return
        [
            new("sol-mercury", "Merkur", PlanetKind.BarrenRock, 6.2f, 0.42f, 22.0f, 0.42f, false, false, null,
                "Sonnennaher, kraterübersäter Gesteinsplanet.",
                "Sun-scorched cratered rocky world."),
            new("sol-venus", "Venus", PlanetKind.DesertWorld, 9.2f, 0.30f, 145.0f, 0.68f, false, false, null,
                "Dichte goldene Schwefelwolken über vulkanischer Kruste.",
                "Dense golden cloud deck over volcanic plains."),
            new("sol-earth", "Erde", PlanetKind.TerrestrialEarth, 13.0f, 0.21f, 38.0f, 0.86f, false, true, "earth",
                "Blaue Heimatwelt — 24×24 Weg-C-Kontinent mit Alpen, Wäldern & Ozeanen.",
                "Blue homeworld — 24x24 Weg C continent with Alps, forests & oceans.",
                Moons:
                [
                    new("sol-moon", "Mond", PlanetKind.BarrenRock, 1.35f, 1.25f, 45.0f, 0.24f,
                        "Natürlicher Trabant der Erde mit dunklen Mare-Basaltebenen.",
                        "Earth's natural satellite with ancient basalt maria."),
                ]),
            new("sol-mars", "Mars", PlanetKind.DesertWorld, 17.2f, 0.16f, 212.0f, 0.66f, false, true, "mars",
                "Rostrote Wüstenwelt — landbare 24×24 Weg-C-Oberfläche mit Olympus Mons, Valles Marineris & Polkappen.",
                "Rust-red desert world — landable 24x24 Weg C surface with Olympus Mons, Valles Marineris & polar ice caps.",
                Moons:
                [
                    new("sol-phobos", "Phobos", PlanetKind.BarrenRock, 1.05f, 2.05f, 120.0f, 0.14f,
                        "Innerer, kraterreicher Marsmond auf enger Umlaufbahn.",
                        "Inner cratered Martian moon in a close orbit."),
                ]),
            new("sol-jupiter", "Jupiter", PlanetKind.GasGiantRinged, 23.2f, 0.10f, 308.0f, 1.72f, false, false, null,
                "Gewaltiger Gasriese mit wirbelnden Sturmbändern und Galileischen Monden.",
                "Colossal gas giant with swirling storm bands and Galilean moons.",
                Moons:
                [
                    new("sol-io", "Io", PlanetKind.DesertWorld, 2.55f, 1.65f, 25.0f, 0.22f,
                        "Vulkanisch aktivster Mond im Sol-System mit gelber Schwefelkruste.",
                        "Most volcanically active moon in Sol with sulfurous plains."),
                    new("sol-europa", "Europa", PlanetKind.IceWorld, 3.30f, 1.15f, 148.0f, 0.21f,
                        "Eismond mit tiefem subglazialem Ozean unter zerklüfteter Eiskruste.",
                        "Icy moon harboring a deep subsurface ocean beneath fractured ice."),
                    new("sol-ganymede", "Ganymed", PlanetKind.BarrenRock, 4.15f, 0.78f, 276.0f, 0.29f,
                        "Größter Mond des Sol-Systems mit eigenem Magnetfeld.",
                        "Largest moon in the Sol system with its own magnetosphere."),
                ]),
            new("sol-saturn", "Saturn", PlanetKind.GasGiantRinged, 30.8f, 0.075f, 162.0f, 1.44f, true, false, null,
                "Majestätischer Gasriese mit goldenen Eis- und Staubringen.",
                "Majestic gas giant encircled by luminous ice rings.",
                Moons:
                [
                    new("sol-titan", "Titan", PlanetKind.DesertWorld, 4.35f, 0.86f, 64.0f, 0.28f,
                        "Größter Saturnmond mit dichter goldener Stickstoff-Methan-Atmosphäre.",
                        "Saturn's largest moon shrouded in a dense golden haze."),
                ]),
            new("sol-uranus", "Uranus", PlanetKind.IceWorld, 37.2f, 0.055f, 255.0f, 1.02f, true, false, null,
                "Cyanfarbener Eisriese mit zartem Ringsystem.",
                "Pale cyan ice giant with delicate rings.",
                Moons:
                [
                    new("sol-titania", "Titania", PlanetKind.IceWorld, 3.05f, 0.96f, 195.0f, 0.19f,
                        "Größter Uranusmond aus Wassereis und Gesteinsschluchten.",
                        "Largest moon of Uranus carved by icy canyons."),
                ]),
            new("sol-neptune", "Neptun", PlanetKind.OceanWorld, 42.0f, 0.042f, 218.0f, 0.98f, false, false, null,
                "Tiefblauer Eis- und Sturmriese am Rand des Sol-Systems.",
                "Deep cobalt ice giant at the edge of the Sol system.",
                Moons:
                [
                    new("sol-triton", "Triton", PlanetKind.IceWorld, 2.25f, -1.08f, 310.0f, 0.22f,
                        "Rückläufiger Eismond mit Stickstoff-Geysiren am Rand des Sol-Systems.",
                        "Retrograde icy moon with nitrogen geysers at Sol's frontier."),
                ]),
        ];
    }

    private static IReadOnlyList<PlanetBodyBlueprint> CreateKeplerPlanets()
    {
        return
        [
            new("kepler-442a", "Kepler-442a", PlanetKind.BarrenRock, 6.8f, 0.36f, 65.0f, 0.50f, false, false, null,
                "Heißer innerer Gesteinsplanet nahe dem K-Stern.",
                "Hot inner rocky planet orbiting close to the K-star."),
            new("kepler-442b", "Kepler-442b", PlanetKind.ExoplanetLush, 12.2f, 0.22f, 32.0f, 0.96f, false, true, "kepler",
                "Üppiger Super-Erde-Exoplanet — 12×12 Weg-C-Welt mit Amethyst-Wäldern & Türkis-Ozeanen.",
                "Lush super-Earth exoplanet — 12x12 Weg C world with amethyst canopies & teal-indigo oceans."),
            new("kepler-442c", "Kepler-442c", PlanetKind.GasGiantRinged, 19.6f, 0.12f, 195.0f, 1.56f, true, false, null,
                "Beringter Gasriese mit violett-türkisen Wolkenbändern.",
                "Ringed gas giant with violet-teal atmospheric bands."),
            new("kepler-442d", "Kepler-442d", PlanetKind.IceWorld, 26.8f, 0.075f, 310.0f, 0.88f, false, false, null,
                "Leuchtende Eiswelt mit gefrorenen Methan-Gletschern.",
                "Luminous ice world with frozen glaciers."),
            new("kepler-442e", "Kepler-442e", PlanetKind.DesertWorld, 33.4f, 0.052f, 118.0f, 0.74f, false, false, null,
                "Ockerfarbene Dünenwelt am äußeren Rand des Systems.",
                "Ochre desert world at the outer rim of the system."),
        ];
    }

    private static List<PlanetBodyBlueprint> CreateProceduralPlanets(string systemId, string systemName, int count, ref int state)
    {
        PlanetKind[] pool =
        [
            PlanetKind.BarrenRock,
            PlanetKind.DesertWorld,
            PlanetKind.ExoplanetLush,
            PlanetKind.OceanWorld,
            PlanetKind.GasGiantRinged,
            PlanetKind.IceWorld,
        ];

        string[] numerals = ["I", "II", "III", "IV", "V", "VI"];
        var list = new List<PlanetBodyBlueprint>(count);
        float orbit = 7.2f;

        for (int i = 0; i < count; i++)
        {
            PlanetKind kind = i == 0 && count >= 3
                ? PlanetKind.BarrenRock
                : pool[NextIndex(ref state, pool.Length)];
            bool isGas = kind == PlanetKind.GasGiantRinged;
            bool hasRings = isGas && NextUnitFloat(ref state) < 0.65f;
            bool canLand = kind is PlanetKind.ExoplanetLush or PlanetKind.TerrestrialEarth;
            string? surfaceId = canLand ? "kepler" : null;
            float radius = isGas ? 1.25f + NextUnitFloat(ref state) * 0.42f : 0.48f + NextUnitFloat(ref state) * 0.42f;
            float speed = MathF.Max(0.045f, 0.34f / (1.0f + i * 0.58f));
            float angle = NextUnitFloat(ref state) * 360.0f;
            string numeral = i < numerals.Length ? numerals[i] : (i + 1).ToString(CultureInfo.InvariantCulture);

            list.Add(new PlanetBodyBlueprint(
                Id: $"{systemId}-{i + 1}",
                Name: $"{systemName} {numeral}",
                Kind: kind,
                OrbitRadius: orbit,
                OrbitSpeed: speed,
                InitialAngleDegrees: angle,
                Radius: radius,
                HasRings: hasRings,
                CanLand: canLand,
                SurfaceBlueprintId: surfaceId,
                SummaryDe: canLand
                    ? "Bewohnbarer Exoplanet — Landung auf 12×12 Weg-C-Oberfläche möglich."
                    : "Unbewohnter Himmelskörper im Planetensystem.",
                SummaryEn: canLand
                    ? "Habitable exoplanet — ready for 12x12 Weg C surface landing."
                    : "Uninhabited celestial body in this star system."));

            orbit += isGas ? 6.6f : 5.1f;
        }

        return list;
    }

    private static int NextIndex(ref int state, int length)
    {
        unchecked
        {
            state = (state * 1103515245) + 12345;
            int value = (state >> 16) & 0x7FFF;
            return value % length;
        }
    }

    private static float NextUnitFloat(ref int state)
    {
        unchecked
        {
            state = (state * 1103515245) + 12345;
            int value = (state >> 16) & 0x7FFF;
            return value / 32768.0f;
        }
    }

    private static List<StarLaneBlueprint> BuildConstellationLanes(List<StarSystemBlueprint> systems)
    {
        var lanes = new List<StarLaneBlueprint>();
        var edgeSet = new HashSet<string>(StringComparer.Ordinal);

        // 1. Connect each system to its 2 nearest neighbors (skipping direct crossings over the galactic core)
        for (int i = 0; i < systems.Count; i++)
        {
            StarSystemBlueprint a = systems[i];
            var candidates = new List<(StarSystemBlueprint Target, float DistSq)>();

            for (int j = 0; j < systems.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                StarSystemBlueprint b = systems[j];
                float dx = a.GalaxyX - b.GalaxyX;
                float dz = a.GalaxyZ - b.GalaxyZ;
                float distSq = dx * dx + dz * dz;
                if (distSq > 26.0f * 26.0f)
                {
                    continue;
                }

                if (CrossesGalacticCore(a.GalaxyX, a.GalaxyZ, b.GalaxyX, b.GalaxyZ, 7.6f))
                {
                    continue;
                }

                candidates.Add((b, distSq));
            }

            candidates.Sort((x, y) => x.DistSq.CompareTo(y.DistSq));
            int maxLinks = a.SpectralKind == StarSpectralKind.Wormhole ? 2 : 3;
            int added = 0;
            foreach ((StarSystemBlueprint target, float distSq) in candidates)
            {
                if (added >= maxLinks)
                {
                    break;
                }

                if (added >= 2 && distSq > 16.5f * 16.5f)
                {
                    break;
                }

                bool isWormhole = a.SpectralKind == StarSpectralKind.Wormhole || target.SpectralKind == StarSpectralKind.Wormhole;
                string accent = ResolveLaneAccent(a, target, isWormhole);
                TryAddLane(lanes, edgeSet, a.Id, target.Id, isWormhole, accent);
                added++;
            }
        }

        // 2. Ensure iconic direct backbone corridors (Sol <-> Centauri, Kepler <-> Tarandus)
        TryAddLane(lanes, edgeSet, "sol", "centauri", false, "cyan");
        TryAddLane(lanes, edgeSet, "kepler", "andromeda-gate", false, "emerald");

        return lanes;
    }

    private static string ResolveLaneAccent(StarSystemBlueprint a, StarSystemBlueprint b, bool isWormhole)
    {
        if (isWormhole)
        {
            return "amber";
        }

        if (a.RingAccent == b.RingAccent && a.RingAccent != "none")
        {
            return a.RingAccent;
        }

        return "slate";
    }

    private static bool CrossesGalacticCore(float ax, float az, float bx, float bz, float coreRadius)
    {
        float abx = bx - ax;
        float abz = bz - az;
        float abLenSq = abx * abx + abz * abz;
        if (abLenSq < 1e-4f)
        {
            return false;
        }

        float t = Math.Clamp(-(ax * abx + az * abz) / abLenSq, 0.0f, 1.0f);
        float px = ax + abx * t;
        float pz = az + abz * t;
        return (px * px + pz * pz) < (coreRadius * coreRadius);
    }

    private static void TryAddLane(
        List<StarLaneBlueprint> lanes,
        HashSet<string> edgeSet,
        string fromId,
        string toId,
        bool isWormholeLink,
        string accentColor)
    {
        string key = string.CompareOrdinal(fromId, toId) < 0
            ? $"{fromId}|{toId}"
            : $"{toId}|{fromId}";
        if (edgeSet.Add(key))
        {
            lanes.Add(new StarLaneBlueprint(fromId, toId, isWormholeLink, accentColor));
        }
    }
}
