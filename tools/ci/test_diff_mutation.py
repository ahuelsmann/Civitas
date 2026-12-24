import json
from pathlib import Path
import tempfile
import unittest

from diff_mutation import changed_ranges, counts
from span_mutation import character_patterns, parse_scope, read_source, verify_report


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


class SpanMutationTests(unittest.TestCase):
    def test_offsets_match_roslyn_on_bom_crlf_and_lf(self):
        path = "src/Civitas.Core/Example.cs"
        self.assertEqual(character_patterns(path, "a\U0001f600\r\nbc\r\n", [(2, 2)]), ["**/Example.cs{5..8}"])
        self.assertEqual(character_patterns(path, "a\U0001f600\nbc", [(2, 2)]), ["**/Example.cs{4..5}"])
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / path).parent.mkdir(parents=True)
            (root / path).write_bytes("a\U0001f600\r\nbc\r\n".encode("utf-8-sig"))
            self.assertEqual(character_patterns(path, read_source(root, path), [(2, 2)]), ["**/Example.cs{5..8}"])

    def test_mixed_and_untracked_source_changes(self):
        core = "src/Civitas.Core/Example.cs"
        test = "tests/Civitas.Core.Tests/ExampleTests.cs"
        raw = f":100644 100644 a b M\0{core}\0:100644 100644 a b M\0{test}\0".encode()
        self.assertEqual(parse_scope(raw), ({core: False}, [test]))
        self.assertEqual(parse_scope(b'', [core, test]), ({core: True}, [test]))
        with self.assertRaisesRegex(ValueError, "No changed Core source"):
            parse_scope(b'', [test])

    def test_deletion_unknown_build_config_and_symlinks_require_full(self):
        core = b":100644 100644 a b M\0src/Civitas.Core/Example.cs\0"
        cases = [
            b":100644 000000 a b D\0src/Civitas.Core/Removed.cs\0",
            b":100644 000000 a b D\0tests/Civitas.Core.Tests/Removed.cs\0",
            b":100644 100644 a b M\0stryker-config.json\0",
            b":100644 100644 a b M\0src/Civitas.Application/Civitas.Application.csproj\0",
            b":100644 120000 a b M\0src/Civitas.Core/Linked.cs\0",
        ]
        for change in cases:
            with self.subTest(change=change), self.assertRaises(ValueError):
                parse_scope(core + change)

    def test_unscored_or_outside_report_fails_and_spanning_mutant_counts(self):
        path = "src/Civitas.Core/Example.cs"
        mutant = {"id": "1", "status": "Timeout",
                  "location": {"start": {"line": 2}, "end": {"line": 7, "column": 4}}}
        report = {"files": {"Example.cs": {"language": "cs", "mutants": [mutant]}}}
        with tempfile.TemporaryDirectory() as directory:
            file = Path(directory) / "mutation-report.json"
            file.write_text(json.dumps(report), encoding="utf-8")
            score = verify_report(file, {path: [(4, 4)]})
            self.assertTrue(score["meets_70_percent"])
            self.assertFalse(score["kills_alone_meet_70_percent"])
            with self.assertRaisesRegex(ValueError, "outside"):
                verify_report(file, {path: [(9, 9)]})
            mutant["status"] = "Ignored"
            file.write_text(json.dumps(report), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "No scored mutants"):
                verify_report(file, {path: [(4, 4)]})
