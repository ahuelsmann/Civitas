"""Classify a Git raw diff for the Civitas Core mutation gate."""
import html
import json
import os
from pathlib import Path, PurePosixPath
import re
import subprocess
import sys

SKIP_CANDIDATE_DIRS = (
    "src/Civitas.Client",
    "src/Civitas.Application",
    "tests/Civitas.Application.Tests",
)
SKIP_CANDIDATE_PREFIXES = tuple(folder + "/" for folder in SKIP_CANDIDATE_DIRS)
CHANGELOG = "CHANGELOG.md"
REGULAR_CHANGES = {
    b"A": (b"000000", b"100644"),
    b"D": (b"100644", b"000000"),
    b"M": (b"100644", b"100644"),
}
BUILD_SUFFIXES = {".props", ".targets", ".proj", ".csproj", ".fsproj", ".vbproj", ".sln", ".slnx"}
BUILD_NAMES = {"global.json", "nuget.config", "dotnet-tools.json"}


def eligible_paths(raw_diff: bytes) -> list[str]:
    """Return all changed paths only for a complete, verified diff confined to approved non-Core paths.

    Read output from git diff --raw -z --no-renames. An empty result means
    the full mutation matrix is required, including for unexpected formats.
    """
    fields = raw_diff.split(b"\0")
    if len(fields) < 3 or fields[-1] or len(fields) % 2 == 0:
        return []

    changed_paths = []
    for header, raw_path in zip(fields[0:-1:2], fields[1:-1:2], strict=True):
        match = re.fullmatch(rb":(\d{6}) (\d{6}) [0-9a-f]+ [0-9a-f]+ ([ADM])", header)
        if not match or match.group(1, 2) != REGULAR_CHANGES[match[3]]:
            return []

        try:
            path = raw_path.decode("utf-8")
        except UnicodeDecodeError:
            return []
        if (
            "\\" in path
            or any(ord(char) < 32 or ord(char) == 127 for char in path)
            or any(part in {"", ".", ".."} for part in path.split("/"))
        ):
            return []
        if path != CHANGELOG:
            if not path.startswith(SKIP_CANDIDATE_PREFIXES):
                return []
            name = PurePosixPath(path).name.lower()
            if PurePosixPath(name).suffix in BUILD_SUFFIXES or name in BUILD_NAMES:
                return []
        changed_paths.append(path)

    if not any(path != CHANGELOG for path in changed_paths):
        return []
    return changed_paths


FULL = "full"
VERIFIED_NON_CORE = "verified-non-core"
CORE_PROJECT = Path("src/Civitas.Core/Civitas.Core.csproj")
CORE_TEST_PROJECT = Path("tests/Civitas.Core.Tests/Civitas.Core.Tests.csproj")
CORE_REFERENCES = {CORE_TEST_PROJECT: {CORE_PROJECT}, CORE_PROJECT: set()}
SOURCE_ITEMS = ("Compile", "EmbeddedResource", "Content", "AdditionalFiles", "Analyzer", "None")


def command(*args: str, timeout: int = 30) -> bytes:
    return subprocess.check_output(args, stderr=subprocess.PIPE, timeout=timeout)


def check_core_graph() -> None:
    """Fail closed if the evaluated mutation projects gain unapproved inputs."""
    root = Path.cwd()
    excluded = tuple((root / folder).resolve() for folder in SKIP_CANDIDATE_DIRS)
    for project, expected in CORE_REFERENCES.items():
        data = json.loads(command(
            "dotnet", "msbuild", str(project), "-nologo", "-p:Configuration=Release",
            "-p:TargetFramework=net10.0", "-getItem:" + ",".join(("ProjectReference", *SOURCE_ITEMS)), timeout=75,
        ))
        items = data["Items"]
        references = {Path(item["FullPath"]).resolve() for item in items["ProjectReference"]}
        if references != {(root / path).resolve() for path in expected}:
            raise ValueError(f"{project}: unexpected Core mutation project references")
        for item_type in SOURCE_ITEMS:
            for item in items[item_type]:
                path = Path(item["FullPath"]).resolve()
                if any(path.is_relative_to(folder) for folder in excluded):
                    raise ValueError(f"{project}: {item_type} depends on an excluded directory")


def check_isolated_checkout(root: Path) -> None:
    for folder in SKIP_CANDIDATE_DIRS:
        try:
            (root / folder).lstat()
        except FileNotFoundError:
            continue
        raise ValueError(f"Cannot prove Core runtime independence while {folder} is present")


def git_oid(ref: str) -> str:
    value = command("git", "rev-parse", "--verify", ref + "^{commit}").decode("ascii").strip()
    if not re.fullmatch(r"[a-f0-9]{40}", value):
        raise ValueError("Invalid commit ID")
    return value


def preflight(expected_head: str) -> tuple[str, str, str, list[str], str]:
    """Use only the canonical main fetched by checkout and the promised run HEAD."""
    base = head = "unknown"
    paths = []
    try:
        head = git_oid("HEAD")
        base = git_oid("refs/remotes/origin/main")
        if head != expected_head:
            return FULL, base, head, paths, "Checked-out commit differs from run head"
        command("git", "merge-base", "--is-ancestor", base, head)
        raw_diff = command("git", "diff", "--raw", "-z", "--no-renames", "--no-ext-diff", base, head, "--")
        paths = [os.fsdecode(path) for path in raw_diff.split(b"\0")[1:-1:2]]
        if not eligible_paths(raw_diff):
            return FULL, base, head, paths, "Comparison is empty or contains unapproved changes"
        check_core_graph()
    except (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError):
        return FULL, base, head, paths, "Comparison or Core project graph could not be verified"
    return VERIFIED_NON_CORE, base, head, paths, "Path and project-graph checks passed; the isolated Core test is still required"


def gate_mode(preflight_result: str, scope: str, matrix_result: str) -> str:
    verified_skip = preflight_result == "success" and scope == VERIFIED_NON_CORE
    if verified_skip and matrix_result == "skipped":
        return "skip"
    if matrix_result == "success":
        return FULL
    raise ValueError(f"Core mutation matrix did not succeed: {matrix_result}")


def append_output(content: str) -> None:
    with Path(os.environ["GITHUB_OUTPUT"]).open("a", encoding="utf-8", newline="\n") as output:
        output.write(content + "\n")


def write_preflight() -> None:
    scope, base, head, paths, reason = preflight(os.environ["GITHUB_SHA"])
    append_output(f"scope={scope}")
    with Path(os.environ["GITHUB_STEP_SUMMARY"]).open("a", encoding="utf-8") as summary:
        summary.write(f"### Core mutation scope\n\n{reason}.\n\nBase: `{base}`  \nHead: `{head}`\n")
        if paths:
            listed = "\n".join(html.escape(json.dumps(path, ensure_ascii=True)) for path in paths)
            summary.write(f"\nChanged paths:\n\n<pre>{listed}</pre>\n")


if __name__ == "__main__":
    match sys.argv[1:]:
        case ["preflight"]:
            write_preflight()
        case ["check-graph"]:
            check_core_graph()
        case ["check-isolated"]:
            check_isolated_checkout(Path.cwd())
        case ["gate", decision, scope, matrix]:
            append_output(f"mode={gate_mode(decision, scope, matrix)}")
        case _:
            sys.exit("Expected preflight, check-graph, check-isolated, or gate <preflight-result> <scope> <matrix-result>")
