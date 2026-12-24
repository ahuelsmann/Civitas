"""Compare Stryker JSON reports from two non-gating diagnostic runs."""

import argparse
import collections
import json
from pathlib import Path
import re
import subprocess

from mutation import STATUSES, VALID as SCORED, unique_keys

CORE = "src/Civitas.Core/"
TESTS = "tests/Civitas.Core.Tests/"


def changed_ranges(patch):
    """Return inclusive head-side ranges, indexed by Core source path."""
    ranges = collections.defaultdict(list)
    path = None
    for line in patch.splitlines():
        if line.startswith("diff --git "):
            path = None
        elif line.startswith("+++ b/"):
            path = line.removeprefix("+++ b/")
        elif path and path.startswith(CORE) and line.startswith("@@"):
            hunk = re.match(r"^@@ -\d+(?:,\d+)? \+(\d+)(?:,(\d+))? @@", line)
            if hunk is None:
                raise ValueError(f"Unrecognized diff hunk: {line}")
            start = int(hunk[1])
            count = int(hunk[2]) if hunk[2] is not None else 1
            if count:
                ranges[path].append((start, start + count - 1))
    return ranges


def report_path(name, paths):
    parts = name.replace("\\", "/").split("/")
    for index in range(len(parts) - 1):
        if parts[index:index + 2] == ["src", "Civitas.Core"]:
            return "/".join(parts[index:])
    suffix = "/".join(parts)
    matches = [path for path in paths if path.endswith("/" + suffix)]
    if len(matches) > 1:
        raise ValueError(f"Ambiguous source path in Stryker report: {name}")
    return matches[0] if matches else None


def counts(report, ranges, core_paths, expected_paths=None):
    all_statuses = collections.Counter()
    changed = collections.Counter()
    unchanged = collections.Counter()
    seen_paths = set()
    for name, file_report in report["files"].items():
        if file_report.get("language") == "none" and not file_report["mutants"]:
            continue
        path = report_path(name, core_paths)
        if path not in core_paths:
            raise ValueError(f"Unknown Core source path in Stryker report: {name}")
        if path in seen_paths:
            raise ValueError(f"Duplicate Core source path in Stryker report: {name}")
        seen_paths.add(path)
        for mutant in file_report["mutants"]:
            status = mutant["status"]
            if status not in STATUSES:
                raise ValueError(f"Unexpected mutation status in {name}: {status}")
            all_statuses[status] += 1
            if status not in SCORED:
                continue
            start = mutant["location"]["start"]["line"]
            end = mutant["location"]["end"]
            last_line = end["line"] - int(end.get("column") == 1 and end["line"] > start)
            target = changed if any(
                start <= last and last_line >= first for first, last in ranges.get(path, ())
            ) else unchanged
            target[status] += 1
    if expected_paths is not None and seen_paths != expected_paths:
        missing = sorted(expected_paths - seen_paths)
        unexpected = sorted(seen_paths - expected_paths)
        raise ValueError(f"Whole-file report scope mismatch: missing={missing}, unexpected={unexpected}")
    return {
        "reported_statuses": dict(sorted(all_statuses.items())),
        "scored_overlapping_changed_source": score(changed),
        "scored_outside_changed_source": score(unchanged),
    }


def score(statuses):
    total = sum(statuses.values())
    detected = statuses["Killed"] + statuses["Timeout"]
    return {
        "scored": total,
        "detected": detected,
        "timeout": statuses["Timeout"],
        "percent": round(100 * detected / total, 3) if total else None,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repository", type=Path, required=True)
    parser.add_argument("--base", required=True)
    parser.add_argument("--head", required=True)
    parser.add_argument("--whole", type=Path, required=True, help="Whole-file mutation-report.json")
    parser.add_argument("--since", type=Path, required=True, help="Since-mode mutation-report.json")
    args = parser.parse_args()

    def git(*command):
        return subprocess.check_output(
            ["git", "-C", str(args.repository), *command], text=True, encoding="utf-8"
        ).strip("\0\n")

    base = git("rev-parse", "--verify", f"{args.base}^{{commit}}")
    head = git("rev-parse", "--verify", f"{args.head}^{{commit}}")
    core_paths = {
        path for path in git("ls-tree", "-r", "--name-only", "-z", head, "--", CORE).split("\0")
        if path.endswith(".cs")
    }
    paths = git("diff", "--name-only", "-z", base, head, "--", CORE, TESTS).split("\0")
    ranges = changed_ranges(git("diff", "--no-ext-diff", "--no-renames", "--unified=0", base, head, "--", CORE))
    def analyze(path, expected_paths=None):
        report = json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=unique_keys)
        return counts(report, ranges, core_paths, expected_paths)

    changed_sources = [path for path in paths if path.startswith(CORE)]
    expected_whole = set(changed_sources)
    if not expected_whole or not expected_whole <= core_paths:
        raise ValueError("Whole-file comparison requires existing changed Core source files")

    comparison = {
        "diagnostic_only": True,
        "base": base,
        "head": head,
        "core_source_changes": changed_sources,
        "core_test_changes": [path for path in paths if path.startswith(TESTS)],
        "whole_file": analyze(args.whole, expected_whole),
        "since": analyze(args.since),
    }
    print(json.dumps(comparison, indent=2))


if __name__ == "__main__":
    main()
