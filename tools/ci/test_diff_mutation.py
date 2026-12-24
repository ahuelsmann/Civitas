import unittest

from diff_mutation import changed_ranges, counts


class DiffMutationTests(unittest.TestCase):
    def test_intersects_half_open_source_spans_and_ignores_outside_patches(self):
        path = "src/Civitas.Core/AI/RivalNationState.cs"
        patch = f"""diff --git a/{path} b/{path}
+++ b/{path}
@@ -1,2 +1,0 @@
@@ -4 +8 @@
diff --git a/tests/Test.cs b/tests/Test.cs
+++ b/tests/Test.cs
@@ -2 +2 @@
"""
        self.assertEqual(changed_ranges(patch), {path: [(8, 8)]})

        def mutant(status, start, end, column):
            return {
                "status": status,
                "location": {"start": {"line": start}, "end": {"line": end, "column": column}},
            }

        report = {"files": {"C:\\sample\\src\\Civitas.Core\\AI\\RivalNationState.cs": {
            "mutants": [
                mutant("Killed", 7, 8, 2),
                mutant("Timeout", 8, 8, 4),
                mutant("Survived", 7, 8, 1),
                mutant("NoCoverage", 9, 9, 3),
                mutant("Ignored", 8, 8, 4),
            ],
        }}}
        result = counts(report, changed_ranges(patch), {path})
        self.assertEqual(result["scored_overlapping_changed_source"], {
            "scored": 2, "detected": 2, "timeout": 1, "percent": 100.0,
        })
        self.assertEqual(result["scored_outside_changed_source"]["percent"], 0.0)

    def test_zero_mutants_has_no_score(self):
        self.assertIsNone(counts({"files": {}}, {}, set())["scored_overlapping_changed_source"]["percent"])

    def test_unknown_report_path_is_not_counted_as_unchanged(self):
        with self.assertRaisesRegex(ValueError, "Unknown Core source path"):
            counts({"files": {"unknown.cs": {"mutants": []}}}, {}, set())

    def test_whole_report_requires_every_changed_file(self):
        first = "src/Civitas.Core/First.cs"
        second = "src/Civitas.Core/Second.cs"
        report = {"files": {"First.cs": {"mutants": []}, "Second.cs": {"language": "none", "mutants": []}}}
        with self.assertRaisesRegex(ValueError, "missing=.*Second"):
            counts(report, {}, {first, second}, {first, second})

    def test_whole_report_rejects_an_unexpected_file(self):
        first = "src/Civitas.Core/First.cs"
        second = "src/Civitas.Core/Second.cs"
        report = {"files": {"First.cs": {"mutants": []}, "Second.cs": {"mutants": []}}}
        with self.assertRaisesRegex(ValueError, "unexpected=.*Second"):
            counts(report, {}, {first, second}, {first})
