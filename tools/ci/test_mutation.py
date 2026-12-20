"""Regression tests for the mandatory Core mutation verdict."""
import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import mutation


class MutationTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.groups = {"a": {"A.cs"}, "b": {"B.cs"}}
        self.a = self.root / "stryker-core-a" / "mutation-report.json"
        self.b = self.root / "stryker-core-b" / "mutation-report.json"
        for report in [self.a, self.b]:
            report.parent.mkdir()
        self.write(self.a, "A.cs", ["Killed"] * 6 + ["Timeout", "Survived", "NoCoverage",
                                                    "Ignored", "CompileError", "RuntimeError"])
        self.write(self.b, "B.cs", ["Survived"])

    @staticmethod
    def write(report, name, statuses):
        mutants = [{"id": str(i), "status": status} for i, status in enumerate(statuses)]
        report.write_text(json.dumps({"files": {
            "/ci/src/Civitas.Core/" + name: {"language": "cs", "mutants": mutants},
            "other.cs": {"language": "none", "mutants": []},
        }}))

    def check(self, result="success"):
        mutation.verdict(self.root, self.groups, result)

    def test_exact_weighted_threshold_passes_even_with_one_zero_score_shard(self):
        self.check()  # 7/10, not the mean of 7/9 and 0/1.

    def test_high_scoring_small_shard_cannot_mask_low_total(self):
        self.write(self.a, "A.cs", ["Killed"] * 5 + ["Survived"] * 4)
        self.write(self.b, "B.cs", ["Killed"])
        with self.assertRaisesRegex(ValueError, "below threshold"):
            self.check()

    def test_unsuccessful_matrix_even_with_valid_reports(self):
        for result in ("failure", "cancelled", "skipped", ""):
            with self.subTest(result=result), self.assertRaisesRegex(ValueError, "did not succeed"):
                self.check(result)

    def test_missing_and_duplicate_reports(self):
        self.a.unlink()
        with self.assertRaisesRegex(ValueError, "got 0"):
            self.check()
        self.a.touch()
        duplicate = self.a.parent / "other" / self.a.name
        duplicate.parent.mkdir()
        duplicate.touch()
        with self.assertRaisesRegex(ValueError, "got 2"):
            self.check()
        self.b.unlink()
        self.b.parent.rmdir()
        with self.assertRaisesRegex(ValueError, "missing shards"):
            self.check()

    def test_invalid_or_unscored_reports(self):
        for payload in ("", '{"files":{},"files":{}}', '{"files":{}}'):
            self.a.write_text(payload)
            with self.assertRaises(ValueError):
                self.check()
        for statuses in ([], ["Ignored"], ["Pending"], ["Killed", "Unknown"]):
            self.write(self.a, "A.cs", statuses)
            with self.assertRaises(ValueError):
                self.check()

    def test_unexpected_or_missing_file(self):
        self.write(self.a, "B.cs", ["Killed"])
        with self.assertRaisesRegex(ValueError, "Unexpected"):
            self.check()
        self.groups["a"].add("B.cs")
        with self.assertRaisesRegex(ValueError, "missing source"):
            self.check()

    def test_split_preserves_exact_union_and_matrix(self):
        files = {folders[0] + "/Example.cs" for folders in mutation.SHARDS.values()}
        for _, paths in mutation.SPLITS.values():
            files.update(paths)
        groups = mutation.roster(files)
        self.assertEqual(set().union(*groups.values()), files)
        self.assertEqual(sum(map(len, groups.values())), len(files))
        matrix = next(line for line in Path(".github/workflows/quality.yml").read_text(
            encoding="utf-8").splitlines() if line.strip().startswith("shard: ["))
        self.assertCountEqual(matrix.strip()[8:-1].split(", "), groups.keys())

    def test_stale_or_overlapping_split_fails(self):
        with patch.object(mutation, "SHARDS", {"a": ("A",)}):
            split = ("a", {"A/file.cs"})
            with patch.object(mutation, "SPLITS", {"b": split, "c": split}):
                with self.assertRaisesRegex(ValueError, "split: b"):
                    mutation.roster(["A/other.cs"])
                with self.assertRaisesRegex(ValueError, "split: c"):
                    mutation.roster(["A/file.cs", "A/other.cs"])

    @patch.object(mutation, "SPLITS", {})
    def test_roster_rejects_unknown_folder_overlap_and_empty_shard(self):
        with patch.object(mutation, "SHARDS", {"a": ("A", "B"), "b": ("B", "C")}):
            for paths in (["D/file.cs"], ["B/file.cs"], ["A/file.cs"]):
                with self.assertRaises(ValueError):
                    mutation.roster(paths)


if __name__ == "__main__":
    unittest.main()
