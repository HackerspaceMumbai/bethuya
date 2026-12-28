"""Regression tests for scripts/check_nuget_vulnerabilities.py."""

import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPT_PATH = Path(__file__).resolve().parent / "check_nuget_vulnerabilities.py"


class CheckNuGetVulnerabilitiesTests(unittest.TestCase):
    def _run_parser(self, raw_content):
        with tempfile.TemporaryDirectory() as tmp_dir:
            report_path = Path(tmp_dir) / "vuln-report.json"
            report_path.write_text(raw_content, encoding="utf-8")
            result = subprocess.run(
                [sys.executable, str(SCRIPT_PATH), str(report_path)],
                capture_output=True,
                text=True,
                check=False,
            )
            return result

    def _assert_result(self, raw_content, expected_exit, expected_substring):
        result = self._run_parser(raw_content)
        output = result.stdout + result.stderr
        self.assertEqual(result.returncode, expected_exit, f"Unexpected exit code. Output: {output}")
        self.assertNotIn("Traceback (most recent call last):", output)
        self.assertIn(expected_substring, output)

    def test_01_valid_clean_report(self):
        payload = {
            "version": 1,
            "projects": [
                {
                    "path": "a.csproj",
                    "frameworks": [
                        {
                            "framework": "net10.0",
                            "topLevelPackages": [],
                            "transitivePackages": [],
                        }
                    ],
                }
            ],
        }
        self._assert_result(json.dumps(payload), 0, "no vulnerable direct or transitive packages found")

    def test_02_vulnerable_transitive_package(self):
        payload = {
            "version": 1,
            "projects": [
                {
                    "path": "a.csproj",
                    "frameworks": [
                        {
                            "framework": "net10.0",
                            "transitivePackages": [
                                {
                                    "id": "YamlDotNet",
                                    "resolvedVersion": "18.1.0",
                                    "vulnerabilities": [
                                        {
                                            "severity": "High",
                                            "advisoryurl": "https://github.com/advisories/GHSA-r5w3-c3gf-w53h",
                                        }
                                    ],
                                }
                            ],
                        }
                    ],
                }
            ],
        }
        self._assert_result(json.dumps(payload), 1, "transitivePackages")

    def test_03_vulnerable_direct_package(self):
        payload = {
            "version": 1,
            "projects": [
                {
                    "path": "a.csproj",
                    "frameworks": [
                        {
                            "framework": "net10.0",
                            "topLevelPackages": [
                                {
                                    "id": "DirectPkg",
                                    "resolvedVersion": "1.0.0",
                                    "vulnerabilities": [
                                        {
                                            "severity": "Moderate",
                                            "advisoryurl": "https://example.invalid/adv",
                                        }
                                    ],
                                }
                            ],
                        }
                    ],
                }
            ],
        }
        self._assert_result(json.dumps(payload), 1, "topLevelPackages")

    def test_04_empty_projects(self):
        self._assert_result(json.dumps({"version": 1, "projects": []}), 1, "non-empty list")

    def test_05_missing_projects(self):
        self._assert_result(json.dumps({"version": 1}), 1, "missing 'projects'")

    def test_06_non_empty_problems_level_error(self):
        payload = {
            "version": 1,
            "problems": [{"level": "error", "text": "NU1100 unable to resolve"}],
            "projects": [{"path": "a.csproj"}],
        }
        self._assert_result(json.dumps(payload), 1, "[error]")

    def test_07_non_empty_problems_level_warning(self):
        payload = {
            "version": 1,
            "problems": [{"level": "warning", "text": "NU1900 audit source warning"}],
            "projects": [{"path": "a.csproj"}],
        }
        self._assert_result(json.dumps(payload), 1, "[warning]")

    def test_08_invalid_json(self):
        self._assert_result("{not valid json", 1, "Failed to parse vulnerability report JSON")

    def test_09_valid_project_path_without_frameworks(self):
        payload = {"version": 1, "projects": [{"path": "src/Clean.csproj"}]}
        self._assert_result(json.dumps(payload), 0, "no vulnerable direct or transitive packages found")

    def test_10_malformed_frameworks(self):
        payload = {
            "version": 1,
            "projects": [{"path": "a.csproj", "frameworks": "not-a-list"}],
        }
        self._assert_result(json.dumps(payload), 1, "Malformed 'frameworks'")

    def test_11_malformed_problems(self):
        payload = {
            "version": 1,
            "problems": "not-a-list",
            "projects": [{"path": "a.csproj"}],
        }
        self._assert_result(json.dumps(payload), 1, "Malformed 'problems'")

    def test_12_projects_not_a_list(self):
        self._assert_result(json.dumps({"version": 1, "projects": {}}), 1, "non-empty list")

    def test_13_missing_or_empty_project_path(self):
        for project in ({}, {"path": "   "}):
            with self.subTest(project=project):
                payload = {"version": 1, "projects": [project]}
                self._assert_result(json.dumps(payload), 1, "missing or empty 'path'")

    def test_14_project_level_warning_problem(self):
        payload = {
            "version": 1,
            "projects": [
                {
                    "path": "a.csproj",
                    "problems": [{"level": "warning", "text": "project audit warning"}],
                }
            ],
        }
        self._assert_result(json.dumps(payload), 1, "[warning]")


if __name__ == "__main__":
    unittest.main()
