"""Regression tests for scripts/governance_diff_classifier.py and scripts/governance_gate_mapper.py."""

from __future__ import annotations

import json
import subprocess
import sys
import tempfile
import time
import unittest
from pathlib import Path

SCRIPTS_DIR = Path(__file__).resolve().parent
CLASSIFIER_SCRIPT = SCRIPTS_DIR / "governance_diff_classifier.py"
MAPPER_SCRIPT = SCRIPTS_DIR / "governance_gate_mapper.py"


def _make_modify_diff(path: str, old_lines: list[str], new_lines: list[str]) -> str:
    old_count = len(old_lines)
    new_count = len(new_lines)
    lines = [
        f"diff --git a/{path} b/{path}",
        "index 1111111..2222222 100644",
        f"--- a/{path}",
        f"+++ b/{path}",
        f"@@ -1,{old_count} +1,{new_count} @@",
    ]
    lines.extend(f"-{line}" for line in old_lines)
    lines.extend(f"+{line}" for line in new_lines)
    return "\n".join(lines) + "\n"


def _make_add_diff(path: str, new_lines: list[str]) -> str:
    lines = [
        f"diff --git a/{path} b/{path}",
        "new file mode 100644",
        "index 0000000..2222222",
        "--- /dev/null",
        f"+++ b/{path}",
        f"@@ -0,0 +1,{len(new_lines)} @@",
    ]
    lines.extend(f"+{line}" for line in new_lines)
    return "\n".join(lines) + "\n"


def _make_delete_diff(path: str, old_lines: list[str]) -> str:
    lines = [
        f"diff --git a/{path} b/{path}",
        "deleted file mode 100644",
        "index 1111111..0000000",
        f"--- a/{path}",
        "+++ /dev/null",
        f"@@ -1,{len(old_lines)} +0,0 @@",
    ]
    lines.extend(f"-{line}" for line in old_lines)
    return "\n".join(lines) + "\n"


def _make_rename_diff(old_path: str, new_path: str) -> str:
    return (
        f"diff --git a/{old_path} b/{new_path}\n"
        "similarity index 100%\n"
        f"rename from {old_path}\n"
        f"rename to {new_path}\n"
    )


class GovernanceGatesTestBase(unittest.TestCase):
    def _run_classifier(
        self,
        diff_text: str,
        labels: list[str] | None = None,
    ) -> tuple[subprocess.CompletedProcess[str], dict | None]:
        with tempfile.TemporaryDirectory() as tmp:
            tmp_path = Path(tmp)
            diff_file = tmp_path / "pr.diff"
            out_file = tmp_path / "classification.json"
            diff_file.write_text(diff_text, encoding="utf-8")
            cmd = [
                sys.executable,
                "-I",
                str(CLASSIFIER_SCRIPT),
                "--diff-file",
                str(diff_file),
                "--output-json",
                str(out_file),
            ]
            if labels is not None:
                cmd.extend(["--labels-json", json.dumps(labels)])
            proc = subprocess.run(cmd, capture_output=True, text=True, check=False)
            combined = proc.stdout + proc.stderr
            self.assertNotIn("Traceback (most recent call last):", combined)
            data = json.loads(out_file.read_text(encoding="utf-8")) if out_file.is_file() else None
            return proc, data

    def _run_classifier_git_range(
        self,
        repo_dir: Path,
        base_sha: str,
        head_sha: str,
        cwd: Path | None = None,
    ) -> tuple[subprocess.CompletedProcess[str], dict | None]:
        with tempfile.TemporaryDirectory() as tmp:
            out_file = Path(tmp) / "classification.json"
            cmd = [
                sys.executable,
                "-I",
                str(CLASSIFIER_SCRIPT),
                "--git-range",
                base_sha,
                head_sha,
                "--output-json",
                str(out_file),
            ]
            proc = subprocess.run(
                cmd,
                cwd=str(cwd or repo_dir),
                capture_output=True,
                text=True,
                check=False,
            )
            combined = proc.stdout + proc.stderr
            self.assertNotIn("Traceback (most recent call last):", combined)
            data = json.loads(out_file.read_text(encoding="utf-8")) if out_file.is_file() else None
            return proc, data

    def _init_temp_repo(self, root: Path) -> Path:
        repo = root / "repo"
        repo.mkdir()
        self._git(repo, "init", "-b", "main")
        self._git(repo, "config", "user.email", "test@example.invalid")
        self._git(repo, "config", "user.name", "Test User")
        return repo

    def _git(self, repo: Path, *args: str) -> str:
        proc = subprocess.run(
            ["git", "-C", str(repo), *args],
            capture_output=True,
            check=False,
        )
        if proc.returncode != 0:
            raise AssertionError(
                f"git {' '.join(args)} failed: {(proc.stderr or proc.stdout).decode('utf-8', 'replace')}"
            )
        return proc.stdout.decode("utf-8", "replace").strip()

    def _run_mapper_map(
        self,
        classification_payload: dict | str | None,
        write_summary: bool = False,
    ) -> tuple[subprocess.CompletedProcess[str], dict | None, str]:
        with tempfile.TemporaryDirectory() as tmp:
            tmp_path = Path(tmp)
            cls_file = tmp_path / "classification.json"
            out_file = tmp_path / "mapping.json"
            summary_file = tmp_path / "summary.md"
            if classification_payload is not None:
                if isinstance(classification_payload, str):
                    cls_file.write_text(classification_payload, encoding="utf-8")
                else:
                    cls_file.write_text(json.dumps(classification_payload), encoding="utf-8")
            cmd = [
                sys.executable,
                "-I",
                str(MAPPER_SCRIPT),
                "map",
                "--classification-json",
                str(cls_file),
                "--output-json",
                str(out_file),
            ]
            if write_summary:
                cmd.extend(["--summary-file", str(summary_file)])
            proc = subprocess.run(cmd, capture_output=True, text=True, check=False)
            combined = proc.stdout + proc.stderr
            self.assertNotIn("Traceback (most recent call last):", combined)
            mapping = json.loads(out_file.read_text(encoding="utf-8")) if out_file.is_file() else None
            summary = summary_file.read_text(encoding="utf-8") if summary_file.is_file() else ""
            return proc, mapping, summary

    def _run_mapper_evaluate(
        self,
        classification: dict | str | None,
        mapping: dict | str | None,
        job_results: dict,
        expected_not_required: str = "e2e",
    ) -> tuple[subprocess.CompletedProcess[str], dict | None, str]:
        with tempfile.TemporaryDirectory() as tmp:
            tmp_path = Path(tmp)
            cls_file = tmp_path / "classification.json"
            map_file = tmp_path / "mapping.json"
            jobs_file = tmp_path / "job-results.json"
            out_file = tmp_path / "evaluation.json"
            summary_file = tmp_path / "summary.md"
            if classification is not None:
                cls_file.write_text(
                    classification if isinstance(classification, str) else json.dumps(classification),
                    encoding="utf-8",
                )
            if mapping is not None:
                map_file.write_text(
                    mapping if isinstance(mapping, str) else json.dumps(mapping),
                    encoding="utf-8",
                )
            jobs_file.write_text(json.dumps(job_results), encoding="utf-8")
            cmd = [
                sys.executable,
                "-I",
                str(MAPPER_SCRIPT),
                "evaluate",
                "--classification-json",
                str(cls_file),
                "--mapping-json",
                str(map_file),
                "--job-results-json",
                str(jobs_file),
                "--expected-not-required",
                expected_not_required,
                "--output-json",
                str(out_file),
                "--summary-file",
                str(summary_file),
            ]
            proc = subprocess.run(cmd, capture_output=True, text=True, check=False)
            combined = proc.stdout + proc.stderr
            self.assertNotIn("Traceback (most recent call last):", combined)
            evaluation = json.loads(out_file.read_text(encoding="utf-8")) if out_file.is_file() else None
            summary = summary_file.read_text(encoding="utf-8") if summary_file.is_file() else ""
            return proc, evaluation, summary


class GovernanceClassifierAndMapperTests(GovernanceGatesTestBase):
    def test_01_docs_only_change(self):
        diff = _make_modify_diff("docs/overview.md", ["Old text"], ["New text"])
        proc, data = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertEqual(data["gates"], [])
        self.assertFalse(data["empty_diff"])

    def test_02_css_only_change(self):
        diff = _make_modify_diff("src/Bethuya.Hybrid/Bethuya.Hybrid.Shared/wwwroot/app.css", ["color: red;"], ["color: blue;"])
        proc, data = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertEqual(data["gates"], [])

    def test_03_removed_authorize_attribute(self):
        diff = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/Controllers/Sample.cs",
            ["[Authorize]"],
            ["// removed"],
        )
        proc, data = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertIn("Security", data["gates"])
        self.assertTrue(any(f["kind"] == "removed_authorize" for f in data["findings"]))

    def test_04_removed_require_authorization_call(self):
        diff = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/SampleRoutes.cs",
            ["group.RequireAuthorization();"],
            ["// open"],
        )
        proc, data = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertIn("Security", data["gates"])
        self.assertTrue(any(f["kind"] == "removed_require_authorization" for f in data["findings"]))

    def test_05_added_allow_anonymous_attribute(self):
        diff = _make_modify_diff(
            "src/Bethuya.Hybrid/Bethuya.Hybrid.Shared/Pages/Admin.razor",
            ["@page \"/admin\""],
            ["@page \"/admin\"", "[AllowAnonymous]"],
        )
        proc, data = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertIn("Security", data["gates"])
        self.assertTrue(any(f["kind"] == "added_allow_anonymous" for f in data["findings"]))

    def test_06_added_allow_anonymous_call(self):
        diff = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/SampleRoutes.cs",
            ["app.MapGet(\"/x\", Handler);"],
            ["app.MapGet(\"/x\", Handler).AllowAnonymous();"],
        )
        proc, data = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertIn("Security", data["gates"])
        self.assertTrue(any(f["kind"] == "added_allow_anonymous_call" for f in data["findings"]))

    def test_07_architecture_test_weakening(self):
        diff = _make_modify_diff(
            "tests/Hackmum.Bethuya.Tests/Architecture/ArchitectureConventionsTests.cs",
            ["[Test]", "await Assert.That(ok).IsTrue();"],
            ["[Skip(\"temp\")]"],
        )
        proc, data = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertIn("Governance", data["gates"])
        self.assertTrue(any(f["kind"] == "architecture_test_weakening" for f in data["findings"]))

    def test_08_workflow_modification(self):
        diff = _make_modify_diff(".github/workflows/ci.yml", ["timeout-minutes: 15"], ["timeout-minutes: 30"])
        proc, data = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertIn("Governance", data["gates"])

    def test_09_database_migration_triggers_coverage_gap(self):
        diff = _make_add_diff(
            "src/Hackmum.Bethuya.Infrastructure/Data/Migrations/20261229000000_AddField.cs",
            ["public partial class AddField : Migration {}"],
        )
        proc, cls = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertIn("Data:Migrations", cls["gates"])
        m_proc, mapping, summary = self._run_mapper_map(cls, write_summary=True)
        self.assertEqual(m_proc.returncode, 0, m_proc.stdout + m_proc.stderr)
        self.assertTrue(any(g["gate"] == "Data:Migrations" for g in mapping["coverage_gaps"]))
        self.assertIn("COVERAGE_GAP", summary)

    def test_10_migration_service_change_triggers_coverage_gap(self):
        diff = _make_modify_diff(
            "src/Bethuya.MigrationService/Worker.cs",
            ["var timeout = 30;"],
            ["var timeout = 60;"],
        )
        proc, cls = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertIn("Data:Migrations", cls["gates"])
        e_proc, evaluation, summary = self._run_mapper_evaluate(
            cls,
            self._run_mapper_map(cls)[1],
            {"diff-gate": "success", "build-and-test": "success", "e2e": "skipped"},
        )
        self.assertEqual(e_proc.returncode, 1)
        self.assertEqual(evaluation["overall_status"], "COVERAGE_GAP")
        self.assertIn("COVERAGE_GAP", summary)

    def test_11_other_data_change(self):
        diff = _make_modify_diff(
            "src/Hackmum.Bethuya.Infrastructure/Data/BethuyaDbContext.cs",
            ["// config a"],
            ["// config b"],
        )
        proc, cls = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertIn("Data:Other", cls["gates"])
        self.assertNotIn("Data:Migrations", cls["gates"])
        m_proc, mapping, _ = self._run_mapper_map(cls)
        self.assertEqual(m_proc.returncode, 0)
        self.assertEqual(mapping["coverage_gaps"], [])

    def test_12_api_contract_change_has_advisory_gap_only(self):
        diff = _make_modify_diff(
            "src/Bethuya.Hybrid/Bethuya.Hybrid.Shared/Services/IEventApi.cs",
            ["[Get(\"/api/events\")]"],
            ["[Get(\"/api/v2/events\")]"],
        )
        proc, cls = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertIn("Contract", cls["gates"])
        m_proc, mapping, _ = self._run_mapper_map(cls)
        self.assertEqual(m_proc.returncode, 0)
        self.assertEqual(mapping["coverage_gaps"], [])
        self.assertGreater(len(mapping["advisory_gaps"]), 0)
        e_proc, evaluation, summary = self._run_mapper_evaluate(
            cls,
            mapping,
            {"diff-gate": "success", "build-and-test": "success", "e2e": "skipped"},
        )
        self.assertEqual(e_proc.returncode, 0, e_proc.stdout + e_proc.stderr)
        self.assertEqual(evaluation["overall_status"], "SUCCESS")
        self.assertIn("advisory", summary.lower())

    def test_13_renamed_test_file(self):
        diff = _make_rename_diff(
            "tests/Hackmum.Bethuya.Tests/Domain/EventTests.cs",
            "tests/Hackmum.Bethuya.Tests/Domain/EventMovedTests.cs",
        )
        proc, data = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertIn("Governance", data["gates"])
        self.assertTrue(any(f["kind"] == "test_file_renamed" for f in data["findings"]))

    def test_14_deleted_test_file(self):
        diff = _make_delete_diff(
            "tests/Hackmum.Bethuya.Tests/Domain/EventTests.cs",
            ["public class EventTests {}"],
        )
        proc, data = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertIn("Governance", data["gates"])
        self.assertTrue(any(f["kind"] == "test_file_deleted" for f in data["findings"]))

    def test_15_multiple_gates_in_one_pr(self):
        diff = (
            _make_modify_diff(".github/workflows/ci.yml", ["a"], ["b"])
            + _make_modify_diff(
                "src/Hackmum.Bethuya.Backend/Endpoints/EventEndpoints.cs",
                ["[Authorize]"],
                ["[AllowAnonymous]"],
            )
            + _make_modify_diff("azure.yaml", ["host: containerapp"], ["host: appservice"])
        )
        proc, data = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        for gate in ("Governance", "Security", "Contract", "Production"):
            self.assertIn(gate, data["gates"])

    def test_16_added_versus_removed_lines_distinguished(self):
        # Adding [Authorize] must NOT trigger removed_authorize.
        diff_add = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/Controllers/Safe.cs",
            ["public class Safe {}"],
            ["[Authorize]", "public class Safe {}"],
        )
        proc_a, data_a = self._run_classifier(diff_add)
        self.assertEqual(proc_a.returncode, 0)
        self.assertNotIn("Security", data_a["gates"])
        # Removing [AllowAnonymous] must NOT trigger added_allow_anonymous.
        diff_rem = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/Controllers/Safe.cs",
            ["[AllowAnonymous]", "public class Safe {}"],
            ["public class Safe {}"],
        )
        proc_r, data_r = self._run_classifier(diff_rem)
        self.assertEqual(proc_r.returncode, 0)
        self.assertNotIn("Security", data_r["gates"])

    def test_17_empty_valid_diff(self):
        proc, cls = self._run_classifier("")
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertTrue(cls["empty_diff"])
        self.assertEqual(cls["gates"], [])
        m_proc, mapping, _ = self._run_mapper_map(cls)
        self.assertEqual(m_proc.returncode, 0)
        e_proc, evaluation, _ = self._run_mapper_evaluate(
            cls,
            mapping,
            {"diff-gate": "success", "build-and-test": "success", "e2e": "skipped"},
        )
        self.assertEqual(e_proc.returncode, 0)
        self.assertEqual(evaluation["overall_status"], "SUCCESS")

    def test_18_malformed_diff_fails_closed(self):
        proc, data = self._run_classifier("this is not a unified diff\nrandom garbage\n")
        self.assertEqual(proc.returncode, 1)
        self.assertIsNone(data)
        self.assertIn("failed closed", (proc.stdout + proc.stderr).lower())

    def test_19_missing_classification_output_fails_closed(self):
        proc, evaluation, summary = self._run_mapper_evaluate(
            None,
            None,
            {"diff-gate": "success", "build-and-test": "success", "e2e": "skipped"},
        )
        self.assertEqual(proc.returncode, 1)
        self.assertIsNone(evaluation)
        self.assertIn("missing classification", (proc.stdout + proc.stderr).lower())
        self.assertIn("FAILURE", summary)

    def test_20_unmapped_mandatory_gate_fails_closed(self):
        bad_cls = {
            "schema_version": 1,
            "empty_diff": False,
            "files": [],
            "gates": ["UnknownMandatoryGate"],
            "protected_files": [],
            "findings": [],
            "label_warnings": [],
            "classification_status": "OK",
        }
        proc, mapping, _ = self._run_mapper_map(bad_cls)
        self.assertEqual(proc.returncode, 1)
        self.assertIsNone(mapping)
        self.assertIn("unmapped mandatory gate", (proc.stdout + proc.stderr).lower())

    def test_21_incorrect_light_label_on_risky_change(self):
        diff = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/Controllers/Sample.cs",
            ["[Authorize]"],
            ["[AllowAnonymous]"],
        )
        proc, data = self._run_classifier(diff, labels=["Light"])
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertIn("Security", data["gates"])
        self.assertTrue(any("light" in w.lower() for w in data["label_warnings"]))

    def test_22_mandatory_coverage_gap_cannot_be_suppressed(self):
        diff = _make_add_diff(
            "src/Hackmum.Bethuya.Infrastructure/Data/Migrations/20261229000001_Test.cs",
            ["public partial class Test {}"],
        )
        _, cls = self._run_classifier(diff)
        _, mapping, _ = self._run_mapper_map(cls)
        # Attempt to tamper mapping by clearing coverage_gaps.
        tampered_mapping = dict(mapping)
        tampered_mapping["coverage_gaps"] = []
        proc, evaluation, summary = self._run_mapper_evaluate(
            cls,
            tampered_mapping,
            {"diff-gate": "success", "build-and-test": "success", "e2e": "skipped"},
        )
        self.assertEqual(proc.returncode, 1)
        self.assertIsNone(evaluation)
        self.assertIn("mapping integrity check failed", (proc.stdout + proc.stderr).lower())
        self.assertIn("coverage_gaps", (proc.stdout + proc.stderr).lower())
        self.assertIn("FAILURE", summary)

    def test_23_expected_skipped_job_is_accepted(self):
        _, cls = self._run_classifier(_make_modify_diff("docs/readme.md", ["a"], ["b"]))
        _, mapping, _ = self._run_mapper_map(cls)
        proc, evaluation, summary = self._run_mapper_evaluate(
            cls,
            mapping,
            {"diff-gate": "success", "build-and-test": "success", "e2e": "skipped"},
        )
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertEqual(evaluation["job_outcomes"]["e2e"]["status"], "NOT_REQUIRED")
        self.assertIn("NOT_REQUIRED", summary)

    def test_24_unexpected_skipped_job_fails(self):
        _, cls = self._run_classifier(_make_modify_diff("docs/readme.md", ["a"], ["b"]))
        _, mapping, _ = self._run_mapper_map(cls)
        proc, evaluation, _ = self._run_mapper_evaluate(
            cls,
            mapping,
            {"diff-gate": "success", "build-and-test": "skipped", "e2e": "skipped"},
        )
        self.assertEqual(proc.returncode, 1)
        self.assertEqual(evaluation["overall_status"], "FAILURE")
        self.assertIn("build-and-test", evaluation["unexpected_skips"])

    def test_25_cancelled_required_job_fails(self):
        _, cls = self._run_classifier(_make_modify_diff("docs/readme.md", ["a"], ["b"]))
        _, mapping, _ = self._run_mapper_map(cls)
        proc, evaluation, _ = self._run_mapper_evaluate(
            cls,
            mapping,
            {"diff-gate": "success", "build-and-test": "cancelled", "e2e": "skipped"},
        )
        self.assertEqual(proc.returncode, 1)
        self.assertEqual(evaluation["overall_status"], "FAILURE")
        self.assertIn("cancelled", (proc.stdout + proc.stderr).lower())

    def test_26_failed_required_job_fails(self):
        _, cls = self._run_classifier(_make_modify_diff("docs/readme.md", ["a"], ["b"]))
        _, mapping, _ = self._run_mapper_map(cls)
        proc, evaluation, _ = self._run_mapper_evaluate(
            cls,
            mapping,
            {"diff-gate": "failure", "build-and-test": "success", "e2e": "skipped"},
        )
        self.assertEqual(proc.returncode, 1)
        self.assertEqual(evaluation["overall_status"], "FAILURE")
        self.assertEqual(evaluation["job_outcomes"]["diff-gate"]["status"], "FAILURE")

    def test_27_missing_required_job_result_fails(self):
        _, cls = self._run_classifier(_make_modify_diff("docs/readme.md", ["a"], ["b"]))
        _, mapping, _ = self._run_mapper_map(cls)
        proc, evaluation, _ = self._run_mapper_evaluate(
            cls,
            mapping,
            {"diff-gate": "success", "e2e": "skipped"},
        )
        self.assertEqual(proc.returncode, 1)
        self.assertEqual(evaluation["overall_status"], "FAILURE")
        self.assertIn("build-and-test", evaluation["missing_jobs"])

    def _assert_protected_path_all_ops(self, path: str, moved_to: str):
        # Modify
        proc_m, data_m = self._run_classifier(_make_modify_diff(path, ["old"], ["new"]))
        self.assertEqual(proc_m.returncode, 0, proc_m.stdout + proc_m.stderr)
        self.assertIn("Governance", data_m["gates"], f"Modify failed for {path}")
        self.assertIn(path, data_m["protected_files"])

        # Delete
        proc_d, data_d = self._run_classifier(_make_delete_diff(path, ["old"]))
        self.assertEqual(proc_d.returncode, 0, proc_d.stdout + proc_d.stderr)
        self.assertIn("Governance", data_d["gates"], f"Delete bypassed for {path}")
        self.assertTrue(
            any(f["kind"] == "protected_file_removed_or_renamed" for f in data_d["findings"])
        )

        # Rename
        proc_r, data_r = self._run_classifier(_make_rename_diff(path, moved_to))
        self.assertEqual(proc_r.returncode, 0, proc_r.stdout + proc_r.stderr)
        self.assertIn("Governance", data_r["gates"], f"Rename bypassed for {path}")
        self.assertTrue(
            any(f["kind"] == "protected_file_removed_or_renamed" for f in data_r["findings"])
        )

    def test_28_protected_path_agents_md(self):
        self._assert_protected_path_all_ops("AGENTS.md", "docs/AGENTS-old.md")

    def test_29_protected_path_coderabbit_yaml(self):
        self._assert_protected_path_all_ops(".coderabbit.yaml", "docs/coderabbit-backup.yaml")

    def test_30_protected_path_security_dir(self):
        self._assert_protected_path_all_ops(".security/gitleaks.toml", "docs/gitleaks-backup.toml")

    def test_31_protected_path_gitleaksallowlist(self):
        self._assert_protected_path_all_ops(".gitleaksallowlist", "docs/allowlist-old.txt")

    def test_32_protected_path_githooks_dir(self):
        self._assert_protected_path_all_ops(".githooks/pre-commit", "docs/pre-commit.bak")

    def test_33_protected_path_global_json(self):
        self._assert_protected_path_all_ops("global.json", "docs/global-old.json")

    def test_34_protected_path_nuget_config(self):
        self._assert_protected_path_all_ops("nuget.config", "docs/nuget-old.config")

    def test_35_secret_lines_are_never_leaked_in_output_or_summary(self):
        canary_marker = "DIFF_LINE_CANARY_1234567890"
        diff = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/Controllers/LeakCheck.cs",
            [f"[Authorize] // {canary_marker}"],
            [f"[AllowAnonymous] // {canary_marker}"],
        )
        proc, cls = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0)
        cls_text = json.dumps(cls)
        self.assertNotIn(canary_marker, cls_text)
        m_proc, mapping, diff_summary = self._run_mapper_map(cls, write_summary=True)
        self.assertEqual(m_proc.returncode, 0)
        self.assertNotIn(canary_marker, json.dumps(mapping))
        self.assertNotIn(canary_marker, diff_summary)
        e_proc, _, ci_summary = self._run_mapper_evaluate(
            cls,
            mapping,
            {"diff-gate": "success", "build-and-test": "success", "e2e": "skipped"},
        )
        self.assertEqual(e_proc.returncode, 0)
        self.assertNotIn(canary_marker, ci_summary)

    def test_36_isolated_mode_prevents_shadowing_argparse_and_scripts_triggers_governance(self):
        with tempfile.TemporaryDirectory() as tmp:
            tmp_path = Path(tmp)
            shadow_dir = tmp_path / "shadow"
            shadow_dir.mkdir()
            (shadow_dir / "argparse.py").write_text(
                "raise RuntimeError('SHADOW_ARGPARSE_EXECUTED')\n",
                encoding="utf-8",
            )
            diff_file = tmp_path / "pr.diff"
            out_file = tmp_path / "classification.json"
            diff_file.write_text(
                _make_modify_diff("scripts/argparse.py", ["# old"], ["# new"]),
                encoding="utf-8",
            )
            proc = subprocess.run(
                [
                    sys.executable,
                    "-I",
                    str(CLASSIFIER_SCRIPT),
                    "--diff-file",
                    str(diff_file),
                    "--output-json",
                    str(out_file),
                ],
                cwd=str(shadow_dir),
                capture_output=True,
                text=True,
                check=False,
            )
            combined = proc.stdout + proc.stderr
            self.assertEqual(proc.returncode, 0, combined)
            self.assertNotIn("SHADOW_ARGPARSE_EXECUTED", combined)
            data = json.loads(out_file.read_text(encoding="utf-8"))
            self.assertIn("Governance", data["gates"])

    def test_37_git_range_binary_file_with_cr_crlf_and_invalid_utf8(self):
        with tempfile.TemporaryDirectory() as tmp:
            repo = self._init_temp_repo(Path(tmp))
            (repo / "README.md").write_text("base\n", encoding="utf-8")
            self._git(repo, "add", ".")
            self._git(repo, "commit", "-m", "base")
            base = self._git(repo, "rev-parse", "HEAD")

            self._git(repo, "checkout", "-b", "bin-test")
            (repo / "blob.bin").write_bytes(b"head\x00part1\rpart2\r\npart3\r\xff\xfeend\r")
            self._git(repo, "add", ".")
            self._git(repo, "commit", "-m", "add binary")
            head = self._git(repo, "rev-parse", "HEAD")

            proc, data = self._run_classifier_git_range(repo, base, head)
            self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
            self.assertTrue(any(f["path"] == "blob.bin" for f in data["files"]))

    def test_38_git_range_gitattributes_razor_nodiff_still_classified(self):
        with tempfile.TemporaryDirectory() as tmp:
            repo = self._init_temp_repo(Path(tmp))
            pages = repo / "src" / "Bethuya.Hybrid" / "Pages"
            pages.mkdir(parents=True)
            (repo / ".gitattributes").write_text("*.razor -diff\n", encoding="utf-8")
            (pages / "Admin.razor").write_text("@page \"/admin\"\n", encoding="utf-8")
            self._git(repo, "add", ".")
            self._git(repo, "commit", "-m", "base")
            base = self._git(repo, "rev-parse", "HEAD")

            self._git(repo, "checkout", "-b", "razor-nodiff")
            (pages / "Admin.razor").write_text("@page \"/admin\"\n[AllowAnonymous]\n", encoding="utf-8")
            self._git(repo, "add", ".")
            self._git(repo, "commit", "-m", "bypass")
            head = self._git(repo, "rev-parse", "HEAD")

            proc, data = self._run_classifier_git_range(repo, base, head)
            self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
            self.assertIn("Security", data["gates"])
            self.assertTrue(any(f["kind"] == "added_allow_anonymous" for f in data["findings"]))

    def test_39_expanded_governance_paths(self):
        cases = [
            ("scripts/custom_tool.py", "docs/custom_tool.py"),
            (".gitattributes", "docs/gitattributes.bak"),
            ("src/sub/.gitattributes", "docs/sub.gitattributes"),
            ("Bethuya.slnx", "docs/Bethuya.slnx.bak"),
            ("Bethuya.sln", "docs/Bethuya.sln.bak"),
            ("src/Hackmum.Bethuya.Backend/Hackmum.Bethuya.Backend.csproj", "docs/backend.csproj.bak"),
        ]
        for path, moved_to in cases:
            with self.subTest(path=path):
                self._assert_protected_path_all_ops(path, moved_to)

    def test_40_expanded_security_paths(self):
        paths = [
            "ServiceDefaults/Extensions.cs",
            "src/Hackmum.Bethuya.AI/Routing/AIRouter.cs",
            "src/Hackmum.Bethuya.Agents/Implementations/CuratorAgent.cs",
            "src/Hackmum.Bethuya.Backend/Services/CurationFairnessService.cs",
            "src/Hackmum.Bethuya.Backend/Services/InclusionSignalsNormalizer.cs",
            "src/Hackmum.Bethuya.Backend/Services/CommunityPassportAccessPolicy.cs",
        ]
        for path in paths:
            with self.subTest(path=path):
                proc, data = self._run_classifier(_make_modify_diff(path, ["// old"], ["// new"]))
                self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
                self.assertIn("Security", data["gates"], f"Security gate not triggered for {path}")

    def test_41_removed_auth_middleware_calls_trigger_security(self):
        for call in (
            "app.UseAuthentication();",
            "app.UseAuthorization();",
            "app.UseBethuyaAuthentication();",
            "app.UseSecurityDefaults();",
        ):
            with self.subTest(call=call):
                diff_rem = _make_modify_diff(
                    "src/Hackmum.Bethuya.Backend/Program.cs",
                    [call],
                    ["// removed"],
                )
                proc, data = self._run_classifier(diff_rem)
                self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
                self.assertIn("Security", data["gates"])
                self.assertTrue(any(f["kind"] == "removed_auth_middleware" for f in data["findings"]))

                diff_add = _make_modify_diff(
                    "src/Hackmum.Bethuya.Backend/Program.cs",
                    ["// before"],
                    [call],
                )
                proc_a, data_a = self._run_classifier(diff_add)
                self.assertEqual(proc_a.returncode, 0)
                self.assertNotIn("Security", data_a["gates"])

    def test_42_attribute_list_and_qualified_authorize_allow_anonymous(self):
        removed_authorize_lines = [
            "[HttpGet, Authorize]",
            "[HttpGet(\"/api/[controller]\"), Authorize(Policy = \"Admin\")]",
            "[AuthorizeAttribute]",
            "[Microsoft.AspNetCore.Authorization.Authorize]",
            "[global::Microsoft.AspNetCore.Authorization.AuthorizeAttribute(Roles = \"Admin\")]",
            "[method: Authorize]",
            "Authorize]",
        ]
        for line in removed_authorize_lines:
            with self.subTest(removed=line):
                diff = _make_modify_diff(
                    "src/Hackmum.Bethuya.Backend/Controllers/AttrTest.cs",
                    [line],
                    ["// removed"],
                )
                proc, data = self._run_classifier(diff)
                self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
                self.assertIn("Security", data["gates"], f"Failed on removed: {line}")
                self.assertTrue(any(f["kind"] == "removed_authorize" for f in data["findings"]))

        added_allow_anon_lines = [
            "[HttpGet, AllowAnonymous]",
            "[HttpGet(\"/api/[controller]\"), AllowAnonymous]",
            "[AllowAnonymousAttribute]",
            "[Microsoft.AspNetCore.Authorization.AllowAnonymous]",
            "[global::Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute]",
            "[method: AllowAnonymous]",
            "AllowAnonymous]",
        ]
        for line in added_allow_anon_lines:
            with self.subTest(added=line):
                diff = _make_modify_diff(
                    "src/Hackmum.Bethuya.Backend/Controllers/AttrTest.cs",
                    ["// before"],
                    [line],
                )
                proc, data = self._run_classifier(diff)
                self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
                self.assertIn("Security", data["gates"], f"Failed on added: {line}")
                self.assertTrue(any(f["kind"] == "added_allow_anonymous" for f in data["findings"]))

    def test_48_multiline_authorize_and_allow_anonymous_attributes(self):
        # Removing [Authorize(\n    Roles = "Admin"\n)]
        diff_rem = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/Controllers/MultiLine.cs",
            ["[Authorize(", '    Roles = "Admin"', ")]"],
            ["// removed"],
        )
        proc_r, data_r = self._run_classifier(diff_rem)
        self.assertEqual(proc_r.returncode, 0, proc_r.stdout + proc_r.stderr)
        self.assertIn("Security", data_r["gates"])
        self.assertTrue(any(f["kind"] == "removed_authorize" for f in data_r["findings"]))

        # Adding [\n    AllowAnonymous\n]
        diff_add = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/Controllers/MultiLine.cs",
            ["// before"],
            ["[", "    AllowAnonymous", "]"],
        )
        proc_a, data_a = self._run_classifier(diff_add)
        self.assertEqual(proc_a.returncode, 0, proc_a.stdout + proc_a.stderr)
        self.assertIn("Security", data_a["gates"])
        self.assertTrue(any(f["kind"] == "added_allow_anonymous" for f in data_a["findings"]))

        # Adding standalone AllowAnonymous inside an existing multiline attribute block
        diff_mid = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/Controllers/MultiLine.cs",
            ["// before"],
            ["    AllowAnonymous"],
        )
        proc_m, data_m = self._run_classifier(diff_mid)
        self.assertEqual(proc_m.returncode, 0, proc_m.stdout + proc_m.stderr)
        self.assertIn("Security", data_m["gates"])
        self.assertTrue(any(f["kind"] == "added_allow_anonymous" for f in data_m["findings"]))

        # Removing multiline Authorize with semicolon in trailing comment
        diff_comment = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/Controllers/MultiLine.cs",
            ['    Authorize(Policy = "Admin") // Admin only; keep protected'],
            ["// removed"],
        )
        proc_c, data_c = self._run_classifier(diff_comment)
        self.assertEqual(proc_c.returncode, 0, proc_c.stdout + proc_c.stderr)
        self.assertIn("Security", data_c["gates"])
        self.assertTrue(any(f["kind"] == "removed_authorize" for f in data_c["findings"]))

        # Removing multiline Authorize with form feed (U+000C) before '('
        diff_ff = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/Controllers/MultiLine.cs",
            ['    Authorize\x0c(Policy = "Admin")'],
            ["// removed"],
        )
        proc_ff, data_ff = self._run_classifier(diff_ff)
        self.assertEqual(proc_ff.returncode, 0, proc_ff.stdout + proc_ff.stderr)
        self.assertIn("Security", data_ff["gates"])
        self.assertTrue(any(f["kind"] == "removed_authorize" for f in data_ff["findings"]))

        # False-positive guard: comments / string literals / normal code must NOT trigger
        diff_fp = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/Controllers/MultiLine.cs",
            ["// before"],
            [
                "// AllowAnonymous",
                'var note = "AllowAnonymous";',
                "public bool AllowAnonymous { get; set; }",
            ],
        )
        proc_fp, data_fp = self._run_classifier(diff_fp)
        self.assertEqual(proc_fp.returncode, 0, proc_fp.stdout + proc_fp.stderr)
        self.assertNotIn("Security", data_fp["gates"])

    def test_49_rename_unquoted_source_with_spaces_and_quoted_destination(self):
        diff = (
            'diff --git a/old name.txt "b/m\\303\\251moire.txt"\n'
            "similarity index 100%\n"
            "rename from old name.txt\n"
            'rename to "m\\303\\251moire.txt"\n'
        )
        proc, data = self._run_classifier(diff)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertEqual(len(data["files"]), 1)
        self.assertEqual(data["files"][0]["status"], "R")
        self.assertEqual(data["files"][0]["old_path"], "old name.txt")
        self.assertEqual(data["files"][0]["new_path"], "mémoire.txt")

        # Also verify real git --git-range rename with spaces + non-ASCII destination.
        with tempfile.TemporaryDirectory() as tmp:
            repo = self._init_temp_repo(Path(tmp))
            (repo / "old name.txt").write_text("hello\n", encoding="utf-8")
            self._git(repo, "add", ".")
            self._git(repo, "commit", "-m", "base")
            base = self._git(repo, "rev-parse", "HEAD")

            self._git(repo, "checkout", "-b", "rename-mixed")
            self._git(repo, "mv", "old name.txt", "mémoire.txt")
            self._git(repo, "commit", "-m", "rename")
            head = self._git(repo, "rev-parse", "HEAD")

            g_proc, g_data = self._run_classifier_git_range(repo, base, head)
            self.assertEqual(g_proc.returncode, 0, g_proc.stdout + g_proc.stderr)
            self.assertEqual(g_data["files"][0]["status"], "R")
            self.assertEqual(g_data["files"][0]["old_path"], "old name.txt")
            self.assertEqual(g_data["files"][0]["new_path"], "mémoire.txt")

    def test_50_multiline_attribute_regex_no_backtracking(self):
        long_line = "    Authorize(" + (" " * 5000) + ";"
        diff = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/Controllers/Backtrack.cs",
            [long_line],
            ["// removed"],
        )
        start = time.monotonic()
        proc, data = self._run_classifier(diff)
        elapsed = time.monotonic() - start
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        self.assertLess(elapsed, 2.0, f"Classifier took too long ({elapsed:.2f}s) on long whitespace line")
        self.assertNotIn("Security", data["gates"])

        # Confirm valid multiline Authorize( with long trailing spaces still triggers and stays fast.
        valid_long_line = "[Authorize(" + (" " * 5000)
        diff_valid = _make_modify_diff(
            "src/Hackmum.Bethuya.Backend/Controllers/Backtrack.cs",
            [valid_long_line, '    Policy = "Admin"', ")]"],
            ["// removed"],
        )
        start_v = time.monotonic()
        proc_v, data_v = self._run_classifier(diff_valid)
        elapsed_v = time.monotonic() - start_v
        self.assertEqual(proc_v.returncode, 0, proc_v.stdout + proc_v.stderr)
        self.assertLess(elapsed_v, 2.0, f"Classifier took too long ({elapsed_v:.2f}s) on valid long line")
        self.assertIn("Security", data_v["gates"])
        self.assertTrue(any(f["kind"] == "removed_authorize" for f in data_v["findings"]))

    def test_43_mapping_integrity_rejects_removed_required_job(self):
        diff = _make_modify_diff(".github/workflows/ci.yml", ["a"], ["b"])
        _, cls = self._run_classifier(diff)
        _, mapping, _ = self._run_mapper_map(cls)
        tampered = dict(mapping)
        tampered["required_jobs"] = ["diff-gate"]
        proc, evaluation, summary = self._run_mapper_evaluate(
            cls,
            tampered,
            {"diff-gate": "success", "build-and-test": "success", "e2e": "skipped"},
        )
        self.assertEqual(proc.returncode, 1)
        self.assertIsNone(evaluation)
        self.assertIn("mapping integrity check failed", (proc.stdout + proc.stderr).lower())
        self.assertIn("required_jobs", (proc.stdout + proc.stderr).lower())
        self.assertIn("FAILURE", summary)

    def test_44_mapping_integrity_rejects_removed_triggered_gate(self):
        diff = _make_modify_diff("azure.yaml", ["host: containerapp"], ["host: appservice"])
        _, cls = self._run_classifier(diff)
        _, mapping, _ = self._run_mapper_map(cls)
        tampered = dict(mapping)
        tampered["gates"] = []
        proc, evaluation, summary = self._run_mapper_evaluate(
            cls,
            tampered,
            {"diff-gate": "success", "build-and-test": "success", "e2e": "skipped"},
        )
        self.assertEqual(proc.returncode, 1)
        self.assertIsNone(evaluation)
        self.assertIn("mapping integrity check failed", (proc.stdout + proc.stderr).lower())
        self.assertIn("gates", (proc.stdout + proc.stderr).lower())
        self.assertIn("FAILURE", summary)

    def test_45_mapping_integrity_rejects_altered_gate_policy(self):
        diff = _make_modify_diff("azure.yaml", ["host: containerapp"], ["host: appservice"])
        _, cls = self._run_classifier(diff)
        _, mapping, _ = self._run_mapper_map(cls)

        tampered_policy = json.loads(json.dumps(mapping))
        tampered_policy["gate_results"]["Production"]["deployment_authorization_required"] = False
        proc, evaluation, summary = self._run_mapper_evaluate(
            cls,
            tampered_policy,
            {"diff-gate": "success", "build-and-test": "success", "e2e": "skipped"},
        )
        self.assertEqual(proc.returncode, 1)
        self.assertIsNone(evaluation)
        self.assertIn("mapping integrity check failed", (proc.stdout + proc.stderr).lower())
        self.assertIn("gate_results", (proc.stdout + proc.stderr).lower())
        self.assertIn("FAILURE", summary)

        for flag in ("human_review_required", "deployment_authorization_required"):
            with self.subTest(flag=flag):
                tampered_flag = json.loads(json.dumps(mapping))
                tampered_flag[flag] = False
                p, ev, sm = self._run_mapper_evaluate(
                    cls,
                    tampered_flag,
                    {"diff-gate": "success", "build-and-test": "success", "e2e": "skipped"},
                )
                self.assertEqual(p.returncode, 1)
                self.assertIsNone(ev)
                self.assertIn(flag, (p.stdout + p.stderr).lower())
                self.assertIn("FAILURE", sm)

    def test_46_mapping_integrity_rejects_altered_coverage_gap(self):
        diff = _make_add_diff(
            "src/Hackmum.Bethuya.Infrastructure/Data/Migrations/20261229000002_Alter.cs",
            ["public partial class Alter {}"],
        )
        _, cls = self._run_classifier(diff)
        _, mapping, _ = self._run_mapper_map(cls)
        tampered = json.loads(json.dumps(mapping))
        tampered["coverage_gaps"][0]["reason"] = "suppressed"
        proc, evaluation, summary = self._run_mapper_evaluate(
            cls,
            tampered,
            {"diff-gate": "success", "build-and-test": "success", "e2e": "skipped"},
        )
        self.assertEqual(proc.returncode, 1)
        self.assertIsNone(evaluation)
        self.assertIn("mapping integrity check failed", (proc.stdout + proc.stderr).lower())
        self.assertIn("coverage_gaps", (proc.stdout + proc.stderr).lower())
        self.assertIn("FAILURE", summary)

    def test_47_mapping_integrity_accepts_unmodified_mapping(self):
        diff = _make_modify_diff("azure.yaml", ["host: containerapp"], ["host: appservice"])
        _, cls = self._run_classifier(diff)
        m_proc, mapping, _ = self._run_mapper_map(cls)
        self.assertEqual(m_proc.returncode, 0, m_proc.stdout + m_proc.stderr)
        e_proc, evaluation, _ = self._run_mapper_evaluate(
            cls,
            mapping,
            {"diff-gate": "success", "build-and-test": "success", "e2e": "skipped"},
        )
        self.assertEqual(e_proc.returncode, 0, e_proc.stdout + e_proc.stderr)
        self.assertEqual(evaluation["overall_status"], "SUCCESS")


if __name__ == "__main__":
    unittest.main()
