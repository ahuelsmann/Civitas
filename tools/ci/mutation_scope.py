"""Classify a Git raw diff for the Civitas Core mutation gate."""
from pathlib import PurePosixPath
import re

CLIENT_PREFIX = "src/Civitas.Client/"
CHANGELOG = "CHANGELOG.md"
REGULAR_CHANGES = {
    b"A": (b"000000", b"100644"),
    b"D": (b"100644", b"000000"),
    b"M": (b"100644", b"100644"),
}
BUILD_SUFFIXES = {".props", ".targets", ".proj", ".csproj", ".fsproj", ".vbproj", ".sln", ".slnx"}
BUILD_NAMES = {"global.json", "nuget.config", "dotnet-tools.json"}


def client_only_paths(raw_diff: bytes) -> list[str]:
    """Return all changed paths only for a complete, verified client-only raw diff.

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
        if "\\" in path or any(part in {"", ".", ".."} for part in path.split("/")):
            return []
        if path != CHANGELOG:
            if not path.startswith(CLIENT_PREFIX):
                return []
            name = PurePosixPath(path).name.lower()
            if PurePosixPath(name).suffix in BUILD_SUFFIXES or name in BUILD_NAMES:
                return []
        changed_paths.append(path)

    if not any(path.startswith(CLIENT_PREFIX) for path in changed_paths):
        return []
    return changed_paths
