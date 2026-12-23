"""Regression cases for deciding whether a raw diff touches Core inputs."""
import unittest

from mutation_scope import client_only_paths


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


if __name__ == "__main__":
    unittest.main()
