"""Classify changed C# source files and run Diff-Stryker on affected Civitas projects."""
import html
import json
import os
from pathlib import Path, PurePosixPath
import re
import subprocess
import sys

CORE_PREFIX = "src/Civitas.Core/"
APP_PREFIX = "src/Civitas.Application/"
CONFIG_PATH = Path("stryker-config.json")
EMPTY_TREE_OID = "4b825dc642cb6eb9a060e54bf8d69288fbee4904"
ZERO_OID = "0" * 40

TARGETS = (
    ("core", CORE_PREFIX, "Civitas.Core.csproj", Path("tests/Civitas.Core.Tests"), "Civitas.Core.Tests.csproj"),
    ("application", APP_PREFIX, "Civitas.Application.csproj", Path("tests/Civitas.Application.Tests"), "Civitas.Application.Tests.csproj"),
)


def run_command(*args: str, cwd: Path | None = None, timeout: int = 30) -> bytes:
    """Execute a subprocess and return stdout bytes."""
    return subprocess.check_output(args, cwd=cwd, stderr=subprocess.PIPE, timeout=timeout)


def git_commit_exists(ref: str, runner=run_command, cwd: Path | None = None) -> bool:
    """Return True if *ref* resolves to a commit object in the local repository."""
    if not ref or ref == ZERO_OID:
        return False
    try:
        oid = runner("git", "rev-parse", "--verify", "--quiet", f"{ref}^{{commit}}", cwd=cwd).decode("ascii").strip()
        return bool(re.fullmatch(r"[0-9a-f]{40}", oid))
    except (OSError, UnicodeDecodeError, subprocess.SubprocessError):
        return False


def git_is_ancestor(ancestor: str, descendant: str, runner=run_command, cwd: Path | None = None) -> bool:
    """Return True when *ancestor* is an ancestor of *descendant*."""
    try:
        runner("git", "merge-base", "--is-ancestor", ancestor, descendant, cwd=cwd)
        return True
    except (OSError, subprocess.SubprocessError):
        return False


def git_same_commit(left: str, right: str, runner=run_command, cwd: Path | None = None) -> bool:
    """Return True if two refs resolve to the same commit SHA."""
    try:
        left_oid = runner("git", "rev-parse", "--verify", "--quiet", f"{left}^{{commit}}", cwd=cwd).decode("ascii").strip()
        right_oid = runner("git", "rev-parse", "--verify", "--quiet", f"{right}^{{commit}}", cwd=cwd).decode("ascii").strip()
        return bool(left_oid) and left_oid == right_oid
    except (OSError, UnicodeDecodeError, subprocess.SubprocessError):
        return False


def resolve_diff_range(
    event_name: str,
    pr_base_sha: str = "",
    pr_base_ref: str = "",
    push_before: str = "",
    runner=run_command,
    cwd: Path | None = None,
) -> str | None:
    """Resolve the git diff range expression for the current CI event with safe fallbacks."""
    if event_name == "pull_request":
        for candidate in (pr_base_sha, f"origin/{pr_base_ref}" if pr_base_ref else "", "origin/main"):
            if git_commit_exists(candidate, runner=runner, cwd=cwd):
                try:
                    runner("git", "merge-base", candidate, "HEAD", cwd=cwd)
                    return f"{candidate}...HEAD"
                except (OSError, subprocess.SubprocessError):
                    return f"{candidate}..HEAD"
        if git_commit_exists("HEAD~1", runner=runner, cwd=cwd):
            return "HEAD~1..HEAD"
        return None

    if event_name == "push":
        if git_commit_exists(push_before, runner=runner, cwd=cwd) and git_is_ancestor(push_before, "HEAD", runner=runner, cwd=cwd):
            return f"{push_before}..HEAD"
        if git_commit_exists("origin/main", runner=runner, cwd=cwd) and not git_same_commit("origin/main", "HEAD", runner=runner, cwd=cwd):
            return "origin/main...HEAD"
        if git_commit_exists("HEAD~1", runner=runner, cwd=cwd):
            return "HEAD~1..HEAD"
        return f"{EMPTY_TREE_OID}..HEAD"

    if git_commit_exists("origin/main", runner=runner, cwd=cwd) and not git_same_commit("origin/main", "HEAD", runner=runner, cwd=cwd):
        return "origin/main...HEAD"
    if git_commit_exists("HEAD~1", runner=runner, cwd=cwd):
        return "HEAD~1..HEAD"
    return None


def list_changed_paths(diff_range: str | None, runner=run_command, cwd: Path | None = None) -> list[str]:
    """Return changed file paths (Added, Copied, Modified, Renamed) for *diff_range*."""
    if not diff_range:
        return []
    raw = runner("git", "diff", "--name-only", "-z", "--diff-filter=ACMR", diff_range, "--", cwd=cwd)
    return [entry.decode("utf-8") for entry in raw.split(b"\0") if entry]


def classify_changed_cs_files(
    changed_paths: list[str],
    repo_root: Path | None = None,
) -> dict[str, list[str]]:
    """Group existing changed C# files under src/Civitas.Core and src/Civitas.Application."""
    root = repo_root or Path.cwd()
    grouped: dict[str, list[str]] = {"core": [], "application": []}
    seen: dict[str, set[str]] = {"core": set(), "application": set()}

    for raw_path in changed_paths:
        normalized = raw_path.replace("\\", "/")
        while normalized.startswith("./"):
            normalized = normalized[2:]
        parts = PurePosixPath(normalized).parts
        if "obj" in parts or "bin" in parts or ".." in parts:
            continue
        if PurePosixPath(normalized).suffix.lower() != ".cs":
            continue
        if not (root / normalized).is_file():
            continue

        for key, prefix, _, _, _ in TARGETS:
            if normalized.startswith(prefix):
                rel = normalized.removeprefix(prefix)
                if rel and rel not in seen[key]:
                    seen[key].add(rel)
                    grouped[key].append(rel)
                break

    for key in grouped:
        grouped[key].sort()
    return grouped


def build_diff_stryker_config(
    base_config: dict,
    project_csproj: str,
    relative_files: list[str],
    coverage_analysis: str = "off",
) -> dict:
    """Create a Stryker configuration targeting only *relative_files* within *project_csproj*."""
    if not relative_files:
        raise ValueError("Cannot build a diff Stryker configuration without target files.")
    config = json.loads(json.dumps(base_config))
    settings = config["stryker-config"]
    settings["project"] = project_csproj
    settings["coverage-analysis"] = coverage_analysis
    settings["mutate"] = ["**/" + path for path in sorted(relative_files)]
    return config


def append_github_output(content: str) -> None:
    output_path = os.environ.get("GITHUB_OUTPUT")
    if not output_path:
        return
    with Path(output_path).open("a", encoding="utf-8", newline="\n") as handle:
        handle.write(content + "\n")


def append_step_summary(markdown: str) -> None:
    summary_path = os.environ.get("GITHUB_STEP_SUMMARY")
    if not summary_path:
        return
    with Path(summary_path).open("a", encoding="utf-8", newline="\n") as handle:
        handle.write(markdown + "\n")


def resolve_grouped_changes(repo_root: Path | None = None) -> tuple[str | None, dict[str, list[str]]]:
    """Resolve CI diff range and return classified changed C# source files."""
    root = repo_root or Path.cwd()
    event_name = os.environ.get("GITHUB_EVENT_NAME", "")
    diff_range = resolve_diff_range(
        event_name=event_name,
        pr_base_sha=os.environ.get("PR_BASE_SHA", ""),
        pr_base_ref=os.environ.get("PR_BASE_REF", ""),
        push_before=os.environ.get("PUSH_BEFORE", ""),
        cwd=root,
    )
    changed_paths = list_changed_paths(diff_range, cwd=root)
    return diff_range, classify_changed_cs_files(changed_paths, repo_root=root)


def inspect_diff(repo_root: Path | None = None) -> dict[str, list[str]]:
    """Inspect CI diff, emit GitHub Actions outputs/summary, and return classified C# files."""
    event_name = os.environ.get("GITHUB_EVENT_NAME", "")
    diff_range, grouped = resolve_grouped_changes(repo_root=repo_root)

    has_changes = bool(grouped["core"] or grouped["application"])
    append_github_output(f"has_changes={'true' if has_changes else 'false'}")
    append_github_output(f"core_count={len(grouped['core'])}")
    append_github_output(f"app_count={len(grouped['application'])}")
    append_github_output(f"diff_range={diff_range or 'none'}")

    lines = ["### Diff-Stryker Scope", ""]
    lines.append(f"- Event: `{event_name or 'local'}`")
    lines.append(f"- Diff range: `{diff_range or 'none'}`")
    lines.append(f"- `Civitas.Core` changed `.cs` files: `{len(grouped['core'])}`")
    lines.append(f"- `Civitas.Application` changed `.cs` files: `{len(grouped['application'])}`")
    if not has_changes:
        lines.append("")
        lines.append("0 changed `.cs` files in `src/Civitas.Core/` or `src/Civitas.Application/` — Stryker skipped (0s).")
    else:
        for key, prefix, _, _, _ in TARGETS:
            if grouped[key]:
                escaped = "\n".join(html.escape(prefix + item) for item in grouped[key])
                lines.append(f"\n**{key} targets:**\n\n<pre>{escaped}</pre>")
    append_step_summary("\n".join(lines))
    return grouped


def run_diff_stryker(repo_root: Path | None = None, coverage_analysis: str = "off") -> int:
    """Run dotnet-stryker on changed C# files in Civitas.Core and Civitas.Application."""
    root = repo_root or Path.cwd()
    _, grouped = resolve_grouped_changes(repo_root=root)
    if not grouped["core"] and not grouped["application"]:
        print("No changed .cs files in src/Civitas.Core/ or src/Civitas.Application/. Skipping Stryker.")
        return 0

    base_config = json.loads((root / CONFIG_PATH).read_text(encoding="utf-8"))
    break_at = int(base_config["stryker-config"]["thresholds"]["break"])
    artifacts_dir = root / "artifacts"
    artifacts_dir.mkdir(exist_ok=True)

    subprocess.run(["dotnet", "tool", "restore"], cwd=root, check=True)

    for key, _, project_csproj, test_dir, test_csproj in TARGETS:
        files = grouped[key]
        if not files:
            continue

        config = build_diff_stryker_config(
            base_config=base_config,
            project_csproj=project_csproj,
            relative_files=files,
            coverage_analysis=coverage_analysis,
        )
        config_file = artifacts_dir / f"diff-stryker-{key}.json"
        config_file.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")

        output_dir = artifacts_dir / "stryker-diff" / key
        output_dir.mkdir(parents=True, exist_ok=True)

        print(f"Running Diff-Stryker for {project_csproj} on {len(files)} file(s): {', '.join(files)}")
        subprocess.run(["dotnet", "restore", str(test_dir / test_csproj)], cwd=root, check=True)
        rel_config = os.path.relpath(config_file, root / test_dir).replace("\\", "/")
        rel_output = os.path.relpath(output_dir, root / test_dir).replace("\\", "/")
        subprocess.run(
            [
                "dotnet",
                "stryker",
                "--config-file",
                rel_config,
                "--skip-version-check",
                "--break-at",
                str(break_at),
                "--output",
                rel_output,
            ],
            cwd=root / test_dir,
            check=True,
        )
    return 0


if __name__ == "__main__":
    match sys.argv[1:]:
        case ["inspect"]:
            inspect_diff()
        case ["run"]:
            sys.exit(run_diff_stryker())
        case _:
            sys.exit("Expected 'inspect' or 'run'")
