"""Regression tests for Diff-Stryker scope classification, config generation, and PowerShell helper."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest
from unittest.mock import patch

try:
    import yaml
except ModuleNotFoundError:
    yaml = None

import mutation_diff


class MutationDiffTests(unittest.TestCase):
    def test_resolve_diff_range_for_pull_request_prefers_base_sha(self):
        calls = []

        def fake_runner(*args, **_kwargs):
            calls.append(args)
            if args[:3] == ("git", "rev-parse", "--verify"):
                return b"a" * 40 + b"\n"
            if args[:2] == ("git", "merge-base"):
                return b"a" * 40 + b"\n"
            raise AssertionError(f"Unexpected call: {args}")

        diff_range = mutation_diff.resolve_diff_range(
            event_name="pull_request",
            pr_base_sha="b" * 40,
            pr_base_ref="main",
            runner=fake_runner,
        )
        self.assertEqual(diff_range, ("b" * 40) + "...HEAD")
        self.assertTrue(any(c[:2] == ("git", "merge-base") for c in calls))

    def test_resolve_diff_range_for_push_handles_zero_before_with_origin_main_or_head_parent(self):
        def fake_runner(*args, **_kwargs):
            if args[:3] == ("git", "rev-parse", "--verify"):
                ref = args[4]
                if ref == "origin/main^{commit}":
                    return b"a" * 40 + b"\n"
                if ref == "HEAD^{commit}":
                    return b"b" * 40 + b"\n"
            raise subprocess.CalledProcessError(1, args)

        self.assertEqual(
            mutation_diff.resolve_diff_range(
                event_name="push",
                push_before="0" * 40,
                runner=fake_runner,
            ),
            "origin/main...HEAD",
        )

        def push_on_main_runner(*args, **_kwargs):
            if args[:3] == ("git", "rev-parse", "--verify"):
                ref = args[4]
                if ref in ("origin/main^{commit}", "HEAD^{commit}", "HEAD~1^{commit}"):
                    return b"a" * 40 + b"\n"
            raise subprocess.CalledProcessError(1, args)

        self.assertEqual(
            mutation_diff.resolve_diff_range(
                event_name="push",
                push_before="0" * 40,
                runner=push_on_main_runner,
            ),
            "HEAD~1..HEAD",
        )

    def test_resolve_diff_range_for_push_rejects_non_ancestor_before(self):
        def fake_runner(*args, **_kwargs):
            if args[:3] == ("git", "rev-parse", "--verify"):
                ref = args[4]
                if ref == ("c" * 40) + "^{commit}":
                    return b"c" * 40 + b"\n"
                if ref in ("origin/main^{commit}", "HEAD^{commit}", "HEAD~1^{commit}"):
                    return b"a" * 40 + b"\n"
            if args[:3] == ("git", "merge-base", "--is-ancestor"):
                raise subprocess.CalledProcessError(1, args)
            raise AssertionError(f"Unexpected call: {args}")

        self.assertEqual(
            mutation_diff.resolve_diff_range(
                event_name="push",
                push_before="c" * 40,
                runner=fake_runner,
            ),
            "HEAD~1..HEAD",
        )

    def test_classify_changed_cs_files_filters_non_targets_deleted_and_obj_paths(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            for rel in (
                "src/Civitas.Core/AI/AiTurnDecision.cs",
                "src/Civitas.Core/obj/Release/Generated.cs",
                "src/Civitas.Core/Data/Readme.md",
                "src/Civitas.Application/Audio/AudioCueDispatcher.cs",
                "src/Civitas.Client/Camera.cs",
                "tests/Civitas.Core.Tests/AiTests.cs",
            ):
                target = root / rel
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_text("// test", encoding="utf-8")

            grouped = mutation_diff.classify_changed_cs_files(
                [
                    "src\\Civitas.Core\\AI\\AiTurnDecision.cs",
                    "./src/Civitas.Core/AI/AiTurnDecision.cs",
                    "src/Civitas.Core/DeletedFile.cs",
                    "src/Civitas.Core/obj/Release/Generated.cs",
                    "src/Civitas.Core/Data/Readme.md",
                    "src/Civitas.Application/Audio/AudioCueDispatcher.cs",
                    "src/Civitas.Client/Camera.cs",
                    "tests/Civitas.Core.Tests/AiTests.cs",
                ],
                repo_root=root,
            )
            self.assertEqual(grouped, {
                "core": ["AI/AiTurnDecision.cs"],
                "application": ["Audio/AudioCueDispatcher.cs"],
            })

    def test_build_diff_stryker_config_preserves_break_threshold_and_targets_only_changed_files(self):
        base_config = json.loads(Path("stryker-config.json").read_text(encoding="utf-8"))
        cfg = mutation_diff.build_diff_stryker_config(
            base_config=base_config,
            project_csproj="Civitas.Application.csproj",
            relative_files=["Audio/AudioCueDispatcher.cs", "Audio/IAudioService.cs"],
        )
        settings = cfg["stryker-config"]
        self.assertEqual(settings["project"], "Civitas.Application.csproj")
        self.assertEqual(settings["coverage-analysis"], "off")
        self.assertEqual(settings["thresholds"]["break"], base_config["stryker-config"]["thresholds"]["break"])
        self.assertEqual(settings["mutate"], [
            "**/Audio/AudioCueDispatcher.cs",
            "**/Audio/IAudioService.cs",
        ])

    def test_inspect_diff_writes_skip_output_when_zero_core_or_app_files_changed(self):
        with tempfile.TemporaryDirectory() as tmp:
            output = Path(tmp) / "gh_output"
            summary = Path(tmp) / "gh_summary"
            env = {
                "GITHUB_EVENT_NAME": "pull_request",
                "GITHUB_OUTPUT": str(output),
                "GITHUB_STEP_SUMMARY": str(summary),
            }
            with (
                patch.dict(os.environ, env),
                patch("mutation_diff.resolve_diff_range", return_value="origin/main...HEAD"),
                patch("mutation_diff.list_changed_paths", return_value=["src/Civitas.Client/Main.cs", "AGENTS.md"]),
            ):
                grouped = mutation_diff.inspect_diff(repo_root=Path.cwd())

            self.assertEqual(grouped, {"core": [], "application": []})
            out_text = output.read_text(encoding="utf-8")
            self.assertIn("has_changes=false\n", out_text)
            self.assertIn("core_count=0\n", out_text)
            self.assertIn("app_count=0\n", out_text)
            self.assertIn("Stryker skipped (0s)", summary.read_text(encoding="utf-8"))

    def test_run_diff_stryker_skips_dotnet_commands_when_zero_cs_files_changed(self):
        with (
            patch("mutation_diff.resolve_grouped_changes", return_value=("origin/main...HEAD", {"core": [], "application": []})),
            patch("mutation_diff.subprocess.run") as run_mock,
        ):
            rc = mutation_diff.run_diff_stryker()
        self.assertEqual(rc, 0)
        run_mock.assert_not_called()

    def test_run_diff_stryker_invokes_stryker_only_for_changed_project_with_break_threshold(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            stryker_cfg = Path("stryker-config.json").read_text(encoding="utf-8")
            (root / "stryker-config.json").write_text(stryker_cfg, encoding="utf-8")
            (root / "tests" / "Civitas.Application.Tests").mkdir(parents=True)

            with (
                patch(
                    "mutation_diff.resolve_grouped_changes",
                    return_value=("origin/main...HEAD", {"core": [], "application": ["Audio/AudioCueDispatcher.cs"]}),
                ),
                patch("mutation_diff.subprocess.run") as run_mock,
            ):
                rc = mutation_diff.run_diff_stryker(repo_root=root)

            self.assertEqual(rc, 0)
            commands = [call.args[0] for call in run_mock.call_args_list]
            self.assertEqual(commands[0], ["dotnet", "tool", "restore"])
            self.assertEqual(commands[1], ["dotnet", "restore", str(Path("tests/Civitas.Application.Tests/Civitas.Application.Tests.csproj"))])
            stryker_cmd = commands[2]
            self.assertEqual(stryker_cmd[:2], ["dotnet", "stryker"])
            self.assertIn("--break-at", stryker_cmd)
            self.assertEqual(stryker_cmd[stryker_cmd.index("--break-at") + 1], "70")

            generated = json.loads((root / "artifacts" / "diff-stryker-application.json").read_text(encoding="utf-8"))
            self.assertEqual(generated["stryker-config"]["project"], "Civitas.Application.csproj")
            self.assertEqual(generated["stryker-config"]["mutate"], ["**/Audio/AudioCueDispatcher.cs"])
            self.assertFalse((root / "artifacts" / "diff-stryker-core.json").exists())

    def test_resolve_diff_range_for_workflow_dispatch_on_branch_and_main(self):
        def branch_runner(*args, **_kwargs):
            if args[:3] == ("git", "rev-parse", "--verify"):
                return (b"a" * 40 + b"\n") if args[4] == "origin/main^{commit}" else (b"b" * 40 + b"\n")
            raise subprocess.CalledProcessError(1, args)

        self.assertEqual(
            mutation_diff.resolve_diff_range(event_name="workflow_dispatch", runner=branch_runner),
            "origin/main...HEAD",
        )

        def main_runner(*args, **_kwargs):
            if args[:3] == ("git", "rev-parse", "--verify"):
                return b"a" * 40 + b"\n"
            raise subprocess.CalledProcessError(1, args)

        self.assertEqual(
            mutation_diff.resolve_diff_range(event_name="workflow_dispatch", runner=main_runner),
            "HEAD~1..HEAD",
        )

    def test_workflow_yaml_routes_diff_stryker_to_push_pr_and_full_matrix_to_dispatch(self):
        workflow_text = Path(".github/workflows/quality.yml").read_text(encoding="utf-8")
        if yaml is not None:
            workflow = yaml.safe_load(workflow_text)
            on_section = workflow.get("on") or workflow.get(True)
            dispatch_inputs = on_section["workflow_dispatch"]["inputs"]
            self.assertFalse(dispatch_inputs["run_full_mutation"]["default"])
            self.assertEqual(dispatch_inputs["run_full_mutation"]["type"], "boolean")

            jobs = workflow["jobs"]
            self.assertIn("mutation-diff", jobs)
            self.assertIn("inputs.run_full_mutation", jobs["mutation-diff"]["if"])
            for job_name in ("mutation-preflight", "mutation-shard", "mutation-core"):
                self.assertIn("github.event_name == 'workflow_dispatch'", jobs[job_name]["if"])
                self.assertIn("inputs.run_full_mutation", jobs[job_name]["if"])
        else:
            self.assertIn("run_full_mutation:", workflow_text)
            self.assertIn("mutation-diff:", workflow_text)
            self.assertIn("github.event_name == 'workflow_dispatch' && inputs.run_full_mutation", workflow_text)

    def test_powershell_helper_handles_skip_and_dry_run_paths(self):
        pwsh = shutil.which("pwsh")
        if not pwsh:
            self.skipTest("pwsh not available")

        script = Path("scripts/test-mutation-diff.ps1").resolve()
        stryker_cfg = Path("stryker-config.json").resolve()
        with tempfile.TemporaryDirectory() as tmp:
            repo = Path(tmp)
            shutil.copy(stryker_cfg, repo / "stryker-config.json")
            (repo / "src" / "Civitas.Client").mkdir(parents=True)
            (repo / "src" / "Civitas.Core" / "AI").mkdir(parents=True)
            (repo / "src" / "Civitas.Application" / "Audio").mkdir(parents=True)

            def git(*args):
                subprocess.run(["git", *args], cwd=repo, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)

            git("init", "-b", "main")
            git("config", "user.name", "Test")
            git("config", "user.email", "test@example.com")
            (repo / "README.md").write_text("init\n", encoding="utf-8")
            git("add", ".")
            git("commit", "-m", "init")

            # Client-only change -> must skip cleanly with exit 0.
            (repo / "src" / "Civitas.Client" / "Hud.cs").write_text("// hud\n", encoding="utf-8")
            git("add", ".")
            git("commit", "-m", "client change")

            skip_run = subprocess.run(
                [pwsh, "-NoProfile", "-File", str(script), "-BaseRef", "HEAD~1", "-RepositoryRoot", str(repo)],
                capture_output=True,
                text=True,
                check=True,
            )
            self.assertIn("Skipping Stryker", skip_run.stdout)

            # Core + Application uncommitted change -> CommittedOnly skips, while default DryRun classifies both.
            (repo / "src" / "Civitas.Core" / "AI" / "Sample.cs").write_text("// core\n", encoding="utf-8")
            (repo / "src" / "Civitas.Application" / "Audio" / "SampleApp.cs").write_text("// app\n", encoding="utf-8")

            committed_only = subprocess.run(
                [pwsh, "-NoProfile", "-File", str(script), "-BaseRef", "HEAD~1", "-RepositoryRoot", str(repo), "-CommittedOnly"],
                capture_output=True,
                text=True,
                check=True,
            )
            self.assertIn("Skipping Stryker", committed_only.stdout)

            dry_run = subprocess.run(
                [pwsh, "-NoProfile", "-File", str(script), "-BaseRef", "HEAD~1", "-RepositoryRoot", str(repo), "-BreakAt", "80", "-DryRun"],
                capture_output=True,
                text=True,
                check=True,
            )
            self.assertIn("Civitas.Core.csproj", dry_run.stdout)
            self.assertIn("**/AI/Sample.cs", dry_run.stdout)
            self.assertIn("Civitas.Application.csproj", dry_run.stdout)
            self.assertIn("**/Audio/SampleApp.cs", dry_run.stdout)
            self.assertIn("break-at=80", dry_run.stdout)

            bad_ref = subprocess.run(
                [pwsh, "-NoProfile", "-File", str(script), "-BaseRef", "refs/heads/nonexistent", "-RepositoryRoot", str(repo)],
                capture_output=True,
                text=True,
            )
            self.assertNotEqual(bad_ref.returncode, 0)


if __name__ == "__main__":
    unittest.main()
