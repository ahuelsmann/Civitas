"""Plan and verify a local, non-gating Core mutation run over changed source spans."""

import argparse
import hashlib
import json
from pathlib import Path
import re
import stat
import subprocess
import sys

from diff_mutation import CORE, TESTS, changed_ranges, counts
from mutation import read_counts, unique_keys
from mutation_scope import BUILD_NAMES, BUILD_SUFFIXES, CHANGELOG, REGULAR_CHANGES, SKIP_CANDIDATE_PREFIXES


def git(root, *args):
    return subprocess.check_output(
        ["git", "--literal-pathspecs", "-C", str(root), *args], stderr=subprocess.PIPE, timeout=30
    )


def parse_scope(raw, untracked=()):
    fields = raw.split(b"\0")
    if len(fields) % 2 != 1 or fields[-1]:
        raise ValueError("Malformed Git diff")
    changes = {}
    for header, raw_path in zip(fields[0:-1:2], fields[1:-1:2], strict=True):
        match = re.fullmatch(rb":(\d{6}) (\d{6}) [0-9a-f]+ [0-9a-f]+ ([AM])", header)
        if not match or match.group(1, 2) != REGULAR_CHANGES[match[3]]:
            raise ValueError("Deletion, nonregular file, or unsupported Git change")
        changes[raw_path.decode("utf-8")] = False
    for path in untracked:
        if path in changes:
            raise ValueError(f"Ambiguous working-tree change: {path}")
        changes[path] = True

    sources, tests = {}, []
    for path, is_untracked in sorted(changes.items()):
        if not re.fullmatch(r"[A-Za-z0-9_./-]+", path) or any(
            part in {"", ".", "..", "bin", "obj"} for part in path.split("/")
        ):
            raise ValueError(f"Unsupported path: {path}")
        name = Path(path).name.lower()
        if path.startswith(CORE) and path.endswith(".cs"):
            sources[path] = is_untracked
        elif path.startswith(TESTS) and path.endswith(".cs"):
            tests.append(path)
        elif path == CHANGELOG or (
            path.startswith(SKIP_CANDIDATE_PREFIXES)
            and Path(name).suffix not in BUILD_SUFFIXES
            and name not in BUILD_NAMES
        ):
            continue
        else:
            raise ValueError(f"Full run required for {path}")
    if not sources:
        raise ValueError("No changed Core source")
    return sources, tests


def read_source(root, path):
    file = root
    for part in path.split("/"):
        file /= part
        info = file.lstat()
        if stat.S_ISLNK(info.st_mode) or (
            getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT
        ):
            raise ValueError(f"Nonregular source path: {path}")
    if not stat.S_ISREG(info.st_mode):
        raise ValueError(f"Nonregular source file: {path}")
    return file.read_bytes().decode("utf-8-sig")


def character_patterns(path, source, line_ranges):
    # Roslyn measures text positions in UTF-16 code units, excluding the BOM.
    offsets = [0]
    for line in re.findall(r"[^\r\n]*(?:\r\n|\n|\r)|[^\r\n]+$", source):
        offsets.append(offsets[-1] + len(line.encode("utf-16-le")) // 2)
    patterns = []
    for first, last in line_ranges:
        if not 1 <= first <= last < len(offsets):
            raise ValueError(f"Diff hunk outside the source file: {path}")
        start, end = offsets[first - 1], offsets[last] - 1
        patterns.append("**/" + path.removeprefix(CORE) + f"{{{start}..{end}}}")
    if not patterns:
        raise ValueError(f"No head-side source range: {path}")
    return patterns


def plan(root, base_ref, working_tree):
    base = git(root, "rev-parse", "--verify", "--end-of-options", base_ref + "^{commit}").decode().strip()
    head = git(root, "rev-parse", "--verify", "HEAD^{commit}").decode().strip()
    git(root, "merge-base", "--is-ancestor", base, head)
    if not working_tree and git(root, "status", "--porcelain", "--untracked-files=normal"):
        raise ValueError("Use a clean checkout or explicitly enable working-tree diagnostics")
    revisions = (base,) if working_tree else (base, head)
    untracked = ()
    if working_tree:
        untracked = git(root, "ls-files", "--others", "--exclude-standard", "-z").decode("utf-8").split("\0")[:-1]
    sources, tests = parse_scope(git(root, "diff", "--no-ext-diff", "--no-renames", "--raw", "-z", *revisions, "--"), untracked)
    fingerprint = hashlib.sha256(git(root, "diff", "--no-ext-diff", "--no-textconv", "--binary", *revisions, "--"))
    for path in tests:
        if path in untracked:
            fingerprint.update(read_source(root, path).encode("utf-8"))
            continue
        patch = git(root, "diff", "--no-ext-diff", "--no-textconv", "--unified=0", *revisions, "--", path)
        if re.search(rb"^-(?!-{2} )", patch, re.MULTILINE):
            raise ValueError(f"Removed Core test lines require the full run: {path}")
    ranges, patterns = {}, []
    for path, is_untracked in sources.items():
        source = read_source(root, path)
        fingerprint.update(path.encode('utf-8') + b'\0' + source.encode('utf-8') + b'\0')
        if is_untracked:
            line_count = len(re.findall(r"\r\n|\n|\r", source)) + int(bool(source) and not source.endswith(("\n", "\r")))
            ranges[path] = [(1, line_count)]
        else:
            patch = git(root, "diff", "--no-ext-diff", "--no-textconv", "--no-renames", "--unified=0", *revisions, "--", path).decode("utf-8")
            if re.search(r"^@@ -\d+(?:,\d+)? \+\d+,0 @@", patch, re.MULTILINE):
                raise ValueError(f"Deletion has no head-side source range: {path}")
            ranges[path] = changed_ranges(patch).get(path, [])
        patterns.extend(character_patterns(path, source, ranges[path]))
    return {"mode": "span", "diagnostic_only": True, "base": base, "head": head,
            "working_tree": working_tree, "fingerprint": fingerprint.hexdigest(), "ranges": ranges, "patterns": patterns, "core_tests": tests}


def verify_report(report_path, ranges):
    expected = {path.removeprefix(CORE) for path in ranges}
    read_counts(report_path, expected)
    report = json.loads(report_path.read_text(encoding="utf-8-sig"), object_pairs_hook=unique_keys)
    scores = counts(report, ranges, set(ranges), set(ranges))
    changed = scores["scored_overlapping_changed_source"]
    if not changed["scored"] or scores["scored_outside_changed_source"]["scored"]:
        raise ValueError("Report has zero changed mutants or includes scored mutants outside the selected source")
    detected = changed["detected"]
    total = changed["scored"]
    scores["meets_70_percent"] = 100 * detected >= 70 * total
    scores["kills_alone_meet_70_percent"] = 100 * (detected - changed["timeout"]) >= 70 * total
    return scores


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repository", type=Path, required=True)
    parser.add_argument("--base", required=True)
    parser.add_argument("--working-tree", action="store_true")
    parser.add_argument("--report", type=Path)
    args = parser.parse_args()
    try:
        result = plan(args.repository, args.base, args.working_tree)
        if args.report:
            result["result"] = verify_report(args.report, result["ranges"])
    except (ValueError, OSError, subprocess.SubprocessError) as error:
        print(json.dumps({"mode": "full", "diagnostic_only": True, "reason": str(error)}))
        return 2
    print(json.dumps(result, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
