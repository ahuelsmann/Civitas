"""Regression cases for deciding whether a raw diff touches Core inputs."""
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

from mutation_scope import append_output, check_core_graph, client_only_paths, gate_mode, preflight, write_preflight


CLIENT = b"src/Civitas.Client/Camera.cs"


def entry(path, status=b"M", old_mode=b"100644", new_mode=b"100644"):
    return b":" + b" ".join((old_mode, new_mode, b"0000000", b"0000000", status)) + b"\0" + path + b"\0"


class MutationScopeTests(unittest.TestCase):
    def test_client_edit_with_optional_root_changelog(self):
        self.assertEqual(client_only_paths(entry(CLIENT)), [CLIENT.decode()])
        self.assertEqual(
            client_only_paths(entry(CLIENT) + entry(b"CHANGELOG.md")),
            [CLIENT.decode(), "CHANGELOG.md"],
        )

    def test_empty_and_changelog_only_diffs_require_full_mutation(self):
        self.assertEqual(client_only_paths(b""), [])
        self.assertEqual(client_only_paths(entry(b"CHANGELOG.md")), [])

    def test_core_shared_and_filter_edits_require_full_mutation(self):
        for path in (
            b"src/Civitas.Core/World/Grid.cs",
            b"tests/Civitas.Core.Tests/GridTests.cs",
            b"Directory.Build.props",
            b"nuget.config",
            b"stryker-config.json",
            b"tools/ci/mutation_scope.py",
            b"tools/ci/test_mutation_scope.py",
            b".github/workflows/quality.yml",
            b"src/Civitas.Client/Directory.Build.targets",
            b"src/Civitas.Client/Civitas.Client.csproj",
        ):
            with self.subTest(path=path):
                self.assertEqual(client_only_paths(entry(CLIENT) + entry(path)), [])

    def test_move_from_core_into_client_still_requires_full_mutation(self):
        deleted = entry(b"src/Civitas.Core/Grid.cs", b"D", new_mode=b"000000")
        added = entry(CLIENT, b"A", old_mode=b"000000")
        self.assertEqual(client_only_paths(deleted + added), [])
        self.assertEqual(client_only_paths(added), [CLIENT.decode()])

    def test_unknown_changes_require_full_mutation(self):
        for raw_diff in (
            entry(CLIENT, b"T", new_mode=b"120000"),
            entry(CLIENT, b"M", b"100755", b"100755"),
            entry(CLIENT)[:-1],
            entry(b"src/Civitas.Client/../Civitas.Core/Grid.cs"),
            entry(b"src/Civitas.Client/\xff.cs"),
            entry(b"src/Civitas.ClientSibling/Camera.cs"),
        ):
            with self.subTest(raw_diff=raw_diff):
                self.assertEqual(client_only_paths(raw_diff), [])


    def test_github_output_uses_one_real_line_per_record(self):
        with tempfile.TemporaryDirectory() as temporary:
            output = Path(temporary) / "action-output"
            with patch.dict(os.environ, {"GITHUB_OUTPUT": str(output)}):
                append_output("scope=verified-client-only")
                append_output("mode=full")
            self.assertEqual(output.read_bytes(), b"scope=verified-client-only\nmode=full\n")

    def test_preflight_summary_lists_base_head_and_separate_escaped_paths(self):
        with tempfile.TemporaryDirectory() as temporary:
            output = Path(temporary) / "action-output"
            summary = Path(temporary) / "summary"
            env = {"GITHUB_OUTPUT": str(output), "GITHUB_STEP_SUMMARY": str(summary), "GITHUB_SHA": "head"}
            result = ("full", "base", "head", ["src/one&two", "src/other"], "Core change")
            with patch.dict(os.environ, env), patch("mutation_scope.preflight", return_value=result):
                write_preflight()
            self.assertEqual(output.read_bytes(), b"scope=full\n")
            self.assertIn("Base: " + chr(96) + "base" + chr(96), summary.read_text())
            self.assertIn("Head: " + chr(96) + "head" + chr(96), summary.read_text())
            self.assertIn("&quot;src/one&amp;two&quot;\n&quot;src/other&quot;", summary.read_text())

    def test_only_explicit_verified_preflight_can_replace_skipped_matrix(self):
        decision = "verified-client-only"
        self.assertEqual(gate_mode("success", decision, "skipped"), "skip")
        for preflight_result, scope in (
            ("skipped", ""), ("failure", decision), ("success", ""), ("success", "full")
        ):
            with self.subTest(preflight_result=preflight_result, scope=scope):
                self.assertEqual(gate_mode(preflight_result, scope, "success"), "full")
                with self.assertRaisesRegex(ValueError, "matrix did not succeed"):
                    gate_mode(preflight_result, scope, "skipped")
        for matrix_result in ("failure", "cancelled", ""):
            with self.assertRaisesRegex(ValueError, "matrix did not succeed"):
                gate_mode("success", decision, matrix_result)

    def test_stale_base_or_unexpected_head_cannot_skip(self):
        head, base = "a" * 40, "b" * 40
        rejected_ancestry = subprocess.CalledProcessError(1, ["git", "merge-base"])
        with patch("mutation_scope.git_oid", side_effect=[head, base]), patch(
            "mutation_scope.command", side_effect=rejected_ancestry
        ) as git:
            self.assertEqual(preflight(head)[:3], ("full", base, head))
            git.assert_called_once_with("git", "merge-base", "--is-ancestor", base, head)
        with patch("mutation_scope.git_oid", side_effect=[head, base]), patch("mutation_scope.command") as git:
            self.assertEqual(preflight("c" * 40)[:3], ("full", base, head))
            git.assert_not_called()

    def test_client_diff_requires_verified_core_graph(self):
        head, base = "a" * 40, "b" * 40
        for error, expected in ((None, "verified-client-only"), (ValueError("Unknown graph"), "full")):
            with self.subTest(error=error), patch("mutation_scope.git_oid", side_effect=[head, base]), patch(
                "mutation_scope.command", side_effect=[b"", entry(CLIENT)]
            ), patch("mutation_scope.check_core_graph", side_effect=error):
                self.assertEqual(preflight(head)[:4], (expected, base, head, [CLIENT.decode()]))

    def test_mutation_graph_rejects_references_or_links_into_client(self):
        client = str(Path.cwd() / "src/Civitas.Client/Camera.cs")
        core = str(Path.cwd() / "src/Civitas.Core/Civitas.Core.csproj")
        items = {name: [] for name in ("ProjectReference", "Compile", "EmbeddedResource", "Content",
                                       "AdditionalFiles", "Analyzer", "None")}
        for source_item, project in (("ProjectReference", client), ("Compile", core)):
            graph = {**items, "ProjectReference": [{"FullPath": project}]}
            if source_item == "Compile":
                graph[source_item] = [{"FullPath": client}]
            with self.subTest(source_item=source_item), patch(
                "mutation_scope.command", return_value=json.dumps({"Items": graph}).encode()
            ), self.assertRaisesRegex(ValueError, "project references|depends on client"):
                check_core_graph()


if __name__ == "__main__":
    unittest.main()
