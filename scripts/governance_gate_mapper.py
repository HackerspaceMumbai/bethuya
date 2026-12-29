#!/usr/bin/env python3
"""Explicit, fail-closed gate-to-check mapper and final CI gate evaluator.

Uses Python standard library only. Never prints raw diff lines, secrets, or PII.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path
from typing import Any

SCHEMA_VERSION = 1

BASELINE_REQUIRED_JOBS = ("diff-gate", "build-and-test")
DEFAULT_EXPECTED_NOT_REQUIRED_JOBS = ("e2e",)

GATE_POLICIES: dict[str, dict[str, Any]] = {
    "Governance": {
        "required_jobs": ["build-and-test", "diff-gate"],
        "required_checks_display": [
            "Build & Test",
            "Classifier/mapping unit tests",
        ],
        "human_review_required": True,
        "deployment_authorization_required": False,
        "coverage_status": "COVERED",
        "notes": [],
        "independent_checks": [],
        "advisory_gaps": [],
    },
    "Security": {
        "required_jobs": ["build-and-test"],
        "required_checks_display": ["Build & Test"],
        "human_review_required": True,
        "deployment_authorization_required": False,
        "coverage_status": "COVERED",
        "notes": [],
        "independent_checks": [
            "Gitleaks PR Diff Scan (independent workflow)",
            "Vulnerable Package Scan (independent workflow)",
            "Dependency Review (independent workflow)",
            "Default CodeQL (independent GitHub scanning)",
        ],
        "advisory_gaps": [],
    },
    "Contract": {
        "required_jobs": ["build-and-test"],
        "required_checks_display": ["Build & Test"],
        "human_review_required": True,
        "deployment_authorization_required": False,
        "coverage_status": "ADVISORY_GAP",
        "notes": [],
        "independent_checks": [],
        "advisory_gaps": [
            "No dedicated breaking-change verification check exists for API/Refit contracts (advisory only; does not fail ci-gate)."
        ],
    },
    "Data:Migrations": {
        "required_jobs": [],
        "required_checks_display": [],
        "human_review_required": True,
        "deployment_authorization_required": False,
        "coverage_status": "COVERAGE_GAP",
        "notes": [
            "Mandatory database migration / MigrationService integration verification is unavailable (COVERAGE_GAP). Build & Test cannot substitute for database integration verification."
        ],
        "independent_checks": [],
        "advisory_gaps": [],
    },
    "Data:Other": {
        "required_jobs": ["build-and-test"],
        "required_checks_display": ["Build & Test"],
        "human_review_required": True,
        "deployment_authorization_required": False,
        "coverage_status": "COVERED",
        "notes": [],
        "independent_checks": [],
        "advisory_gaps": [],
    },
    "Production": {
        "required_jobs": ["build-and-test"],
        "required_checks_display": ["Build & Test"],
        "human_review_required": True,
        "deployment_authorization_required": True,
        "coverage_status": "COVERED",
        "notes": [
            "Deployment authorization is a separate human action and is never marked passed by CI."
        ],
        "independent_checks": [],
        "advisory_gaps": [],
    },
}

VALID_JOB_RESULTS = frozenset({"success", "failure", "cancelled", "skipped"})


class MappingError(ValueError):
    """Raised when classification, mapping, or job result payloads are invalid."""


def fail(msg: str) -> None:
    print(f"::error::{msg}")
    sys.exit(1)


def sanitize_text(value: Any, max_len: int = 200) -> str:
    cleaned = re.sub(r"[\x00-\x1f\x7f`<>]", "", str(value))
    cleaned = " ".join(cleaned.split())
    if len(cleaned) > max_len:
        return cleaned[: max_len - 3] + "..."
    return cleaned


def load_json_object(path_str: str | None, label: str) -> dict[str, Any]:
    if not path_str:
        raise MappingError(f"Missing {label} JSON path.")
    path = Path(path_str)
    if not path.is_file():
        raise MappingError(f"Missing {label} JSON file: {sanitize_text(path.name)}")
    try:
        data = json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, UnicodeDecodeError, json.JSONDecodeError) as exc:
        raise MappingError(f"Malformed {label} JSON: {sanitize_text(exc)}") from exc
    if not isinstance(data, dict):
        raise MappingError(f"Malformed {label} JSON: root must be an object.")
    return data


def validate_classification(data: dict[str, Any]) -> dict[str, Any]:
    if data.get("schema_version") != SCHEMA_VERSION:
        raise MappingError("Malformed classification output: unsupported schema_version.")
    if data.get("classification_status") != "OK":
        raise MappingError("Malformed classification output: classification_status is not OK.")
    for key in ("gates", "protected_files", "findings", "files"):
        if key not in data or not isinstance(data[key], list):
            raise MappingError(f"Malformed classification output: '{key}' must be a list.")
    gates = data["gates"]
    if not all(isinstance(g, str) and g.strip() for g in gates):
        raise MappingError("Malformed classification output: 'gates' must contain non-empty strings.")
    if not all(isinstance(p, str) for p in data["protected_files"]):
        raise MappingError("Malformed classification output: 'protected_files' must contain strings.")
    if not all(isinstance(f, dict) for f in data["findings"]):
        raise MappingError("Malformed classification output: 'findings' must contain objects.")
    if not isinstance(data.get("empty_diff"), bool):
        raise MappingError("Malformed classification output: 'empty_diff' must be boolean.")
    if "label_warnings" in data and not isinstance(data["label_warnings"], list):
        raise MappingError("Malformed classification output: 'label_warnings' must be a list.")
    return data


def build_mapping(classification: dict[str, Any]) -> dict[str, Any]:
    validate_classification(classification)

    gates: list[str] = classification["gates"]
    required_jobs: set[str] = set(BASELINE_REQUIRED_JOBS)
    required_checks_display: list[str] = []
    gate_results: dict[str, dict[str, Any]] = {}
    coverage_gaps: list[dict[str, str]] = []
    advisory_gaps: list[dict[str, str]] = []
    independent_checks: list[str] = []
    human_review_required = False
    deployment_auth_required = False

    for gate in gates:
        if gate not in GATE_POLICIES:
            raise MappingError(f"Unmapped mandatory gate: {sanitize_text(gate)}")
        policy = GATE_POLICIES[gate]
        required_jobs.update(policy["required_jobs"])
        for chk in policy["required_checks_display"]:
            if chk not in required_checks_display:
                required_checks_display.append(chk)
        if policy["human_review_required"]:
            human_review_required = True
        if policy["deployment_authorization_required"]:
            deployment_auth_required = True
        for indep in policy["independent_checks"]:
            if indep not in independent_checks:
                independent_checks.append(indep)
        for adv in policy["advisory_gaps"]:
            advisory_gaps.append({"gate": gate, "description": adv})
        if policy["coverage_status"] == "COVERAGE_GAP":
            reason = (
                policy["notes"][0]
                if policy["notes"]
                else f"Mandatory verification unavailable for gate {gate}."
            )
            coverage_gaps.append({"gate": gate, "reason": reason})

        gate_results[gate] = {
            "coverage_status": policy["coverage_status"],
            "required_jobs": list(policy["required_jobs"]),
            "required_checks_display": list(policy["required_checks_display"]),
            "human_review_required": policy["human_review_required"],
            "deployment_authorization_required": policy["deployment_authorization_required"],
            "notes": list(policy["notes"]),
            "advisory_gaps": list(policy["advisory_gaps"]),
        }

    # Preserve baseline check display names when no gate explicitly listed them.
    for chk in ("Build & Test", "Classifier/mapping unit tests"):
        if chk not in required_checks_display:
            required_checks_display.append(chk)

    return {
        "schema_version": SCHEMA_VERSION,
        "mapping_status": "OK",
        "gates": list(gates),
        "required_jobs": sorted(required_jobs),
        "expected_not_required_jobs": list(DEFAULT_EXPECTED_NOT_REQUIRED_JOBS),
        "required_checks_display": required_checks_display,
        "gate_results": gate_results,
        "coverage_gaps": coverage_gaps,
        "advisory_gaps": advisory_gaps,
        "independent_checks": independent_checks,
        "human_review_required": human_review_required,
        "deployment_authorization_required": deployment_auth_required,
    }


def validate_mapping(data: dict[str, Any], expected_gates: list[str]) -> dict[str, Any]:
    if data.get("schema_version") != SCHEMA_VERSION:
        raise MappingError("Malformed mapping output: unsupported schema_version.")
    if data.get("mapping_status") != "OK":
        raise MappingError("Malformed mapping output: mapping_status is not OK.")
    gate_results = data.get("gate_results")
    if not isinstance(gate_results, dict):
        raise MappingError("Malformed mapping output: 'gate_results' must be an object.")
    required_jobs = data.get("required_jobs")
    if not isinstance(required_jobs, list) or not all(isinstance(j, str) for j in required_jobs):
        raise MappingError("Malformed mapping output: 'required_jobs' must be a list of strings.")
    coverage_gaps = data.get("coverage_gaps")
    if not isinstance(coverage_gaps, list):
        raise MappingError("Malformed mapping output: 'coverage_gaps' must be a list.")

    for gate in expected_gates:
        if gate not in GATE_POLICIES:
            raise MappingError(f"Unmapped mandatory gate: {sanitize_text(gate)}")
        if gate not in gate_results or not isinstance(gate_results[gate], dict):
            raise MappingError(f"Missing mandatory gate mapping for: {sanitize_text(gate)}")
    return data


_ENFORCEMENT_MAPPING_FIELDS = (
    "gates",
    "required_jobs",
    "expected_not_required_jobs",
    "gate_results",
    "coverage_gaps",
    "human_review_required",
    "deployment_authorization_required",
)


def _verify_mapping_integrity(actual: dict[str, Any], expected: dict[str, Any]) -> None:
    mismatches: list[str] = []
    for field in _ENFORCEMENT_MAPPING_FIELDS:
        if field not in actual:
            mismatches.append(f"missing '{field}'")
        elif json.dumps(actual[field], sort_keys=True) != json.dumps(
            expected[field], sort_keys=True
        ):
            mismatches.append(f"mismatch in '{field}'")
    if mismatches:
        raise MappingError(
            "Mapping integrity check failed: " + ", ".join(mismatches) + "."
        )


def evaluate_gate(
    classification: dict[str, Any],
    mapping: dict[str, Any],
    job_results: dict[str, Any],
    expected_not_required: list[str],
) -> dict[str, Any]:
    validate_classification(classification)
    validate_mapping(mapping, classification["gates"])
    expected_mapping = build_mapping(classification)
    _verify_mapping_integrity(mapping, expected_mapping)

    required_jobs = sorted(set(BASELINE_REQUIRED_JOBS) | set(mapping["required_jobs"]))
    not_required_set = set(expected_not_required)
    # Never treat a required job as not-required.
    not_required_set -= set(required_jobs)

    job_outcomes: dict[str, dict[str, str]] = {}
    mandatory_failures: list[str] = []
    unexpected_skips: list[str] = []
    missing_jobs: list[str] = []
    coverage_gap_failures: list[str] = []

    for job in required_jobs:
        raw_val = job_results.get(job)
        if raw_val is None or (isinstance(raw_val, str) and raw_val.strip() == ""):
            job_outcomes[job] = {"status": "MISSING", "raw_result": ""}
            missing_jobs.append(job)
            mandatory_failures.append(f"Required job '{job}' result is MISSING.")
            continue
        if not isinstance(raw_val, str):
            job_outcomes[job] = {"status": "FAILURE", "raw_result": "invalid"}
            mandatory_failures.append(f"Required job '{job}' returned a non-string result.")
            continue
        val = raw_val.strip().lower()
        if val == "success":
            job_outcomes[job] = {"status": "SUCCESS", "raw_result": val}
        elif val == "skipped":
            job_outcomes[job] = {"status": "FAILURE", "raw_result": val}
            unexpected_skips.append(job)
            mandatory_failures.append(f"Required job '{job}' was unexpectedly skipped.")
        elif val == "cancelled":
            job_outcomes[job] = {"status": "FAILURE", "raw_result": val}
            mandatory_failures.append(f"Required job '{job}' was cancelled.")
        elif val == "failure":
            job_outcomes[job] = {"status": "FAILURE", "raw_result": val}
            mandatory_failures.append(f"Required job '{job}' failed.")
        else:
            job_outcomes[job] = {"status": "FAILURE", "raw_result": sanitize_text(val, 40)}
            mandatory_failures.append(
                f"Required job '{job}' reported unrecognized result '{sanitize_text(val, 40)}'."
            )

    # Check any extra jobs provided in job_results
    for job, raw_val in sorted(job_results.items()):
        if job in job_outcomes:
            continue
        val = raw_val.strip().lower() if isinstance(raw_val, str) else "invalid"
        if job in not_required_set:
            if val in ("skipped", ""):
                job_outcomes[job] = {"status": "NOT_REQUIRED", "raw_result": val}
            elif val == "success":
                job_outcomes[job] = {"status": "SUCCESS", "raw_result": val}
            else:
                job_outcomes[job] = {"status": "FAILURE", "raw_result": sanitize_text(val, 40)}
                mandatory_failures.append(
                    f"Optional job '{job}' executed and did not succeed ({sanitize_text(val, 40)})."
                )
        else:
            if val == "skipped":
                job_outcomes[job] = {"status": "FAILURE", "raw_result": val}
                unexpected_skips.append(job)
                mandatory_failures.append(
                    f"Unclassified job '{job}' was unexpectedly skipped (not explicitly NOT_REQUIRED)."
                )
            elif val == "success":
                job_outcomes[job] = {"status": "SUCCESS", "raw_result": val}
            elif val in ("failure", "cancelled") or val not in VALID_JOB_RESULTS:
                job_outcomes[job] = {"status": "FAILURE", "raw_result": sanitize_text(val, 40)}
                mandatory_failures.append(
                    f"Job '{job}' reported non-success result '{sanitize_text(val, 40)}'."
                )

    for gap in mapping.get("coverage_gaps", []):
        gate = sanitize_text(gap.get("gate", "unknown"), 60)
        reason = sanitize_text(gap.get("reason", "Verification unavailable."), 240)
        coverage_gap_failures.append(f"{gate}: COVERAGE_GAP - {reason}")

    # Re-check policy directly so tampered mapping JSON cannot suppress COVERAGE_GAP.
    for gate in classification["gates"]:
        policy = GATE_POLICIES[gate]
        if policy["coverage_status"] == "COVERAGE_GAP":
            entry = f"{gate}: COVERAGE_GAP - {policy['notes'][0]}"
            if not any(item.startswith(f"{gate}: COVERAGE_GAP") for item in coverage_gap_failures):
                coverage_gap_failures.append(entry)

    if coverage_gap_failures:
        overall_status = "COVERAGE_GAP"
    elif mandatory_failures:
        overall_status = "FAILURE"
    else:
        overall_status = "SUCCESS"

    return {
        "schema_version": SCHEMA_VERSION,
        "overall_status": overall_status,
        "gates": list(classification["gates"]),
        "job_outcomes": job_outcomes,
        "mandatory_failures": mandatory_failures,
        "unexpected_skips": unexpected_skips,
        "missing_jobs": missing_jobs,
        "coverage_gap_failures": coverage_gap_failures,
        "advisory_gaps": list(mapping.get("advisory_gaps", [])),
        "independent_checks": list(mapping.get("independent_checks", [])),
        "human_review_required": bool(
            mapping.get("human_review_required") or classification["gates"]
        ),
        "deployment_authorization_required": bool(
            mapping.get("deployment_authorization_required")
            or "Production" in classification["gates"]
        ),
    }


def render_diff_gate_summary(
    classification: dict[str, Any], mapping: dict[str, Any]
) -> str:
    lines: list[str] = [
        "## Governance Diff Classification (`diff-gate`)",
        "",
        "> This summary reports classification and expected verification only. It does **not** claim downstream checks have passed.",
        "",
    ]

    gates = classification.get("gates", [])
    lines.append("### Triggered Governance Gates")
    if gates:
        for g in gates:
            status = mapping["gate_results"][g]["coverage_status"]
            lines.append(f"- `{sanitize_text(g)}` (coverage: `{status}`)")
    elif classification.get("empty_diff"):
        lines.append("- None (valid empty diff)")
    else:
        lines.append("- None (no protected governance, security, contract, data, or production triggers)")
    lines.append("")

    if classification.get("label_warnings"):
        lines.append("### Label Warnings")
        for w in classification["label_warnings"]:
            lines.append(f"- {sanitize_text(w)}")
        lines.append("")

    protected = classification.get("protected_files", [])
    lines.append("### Protected Files Modified")
    if protected:
        for p in protected:
            lines.append(f"- `{sanitize_text(p, 260)}`")
    else:
        lines.append("- None")
    lines.append("")

    findings = classification.get("findings", [])
    removed_safeguards = [
        f
        for f in findings
        if f.get("kind")
        in (
            "removed_authorize",
            "removed_require_authorization",
            "removed_auth_middleware",
            "architecture_test_weakening",
            "test_file_deleted",
            "test_file_renamed",
            "protected_file_removed_or_renamed",
        )
    ]
    added_bypasses = [
        f
        for f in findings
        if f.get("kind")
        in (
            "added_allow_anonymous",
            "added_allow_anonymous_call",
            "added_antiforgery_bypass",
            "test_skip_added",
        )
    ]
    other_findings = [
        f for f in findings if f not in removed_safeguards and f not in added_bypasses
    ]

    lines.append("### Removed-Safeguard References")
    if removed_safeguards:
        for f in removed_safeguards:
            loc = f"{sanitize_text(f.get('path', ''), 260)}"
            if f.get("line") is not None:
                loc += f":{f['line']}"
            lines.append(f"- `{loc}` — {sanitize_text(f.get('description', ''))}")
    else:
        lines.append("- None detected")
    lines.append("")

    lines.append("### Added Security-Bypass References")
    if added_bypasses:
        for f in added_bypasses:
            loc = f"{sanitize_text(f.get('path', ''), 260)}"
            if f.get("line") is not None:
                loc += f":{f['line']}"
            lines.append(f"- `{loc}` — {sanitize_text(f.get('description', ''))}")
    else:
        lines.append("- None detected")
    lines.append("")

    if other_findings:
        lines.append("### Other Protected Construct Changes")
        for f in other_findings:
            loc = f"{sanitize_text(f.get('path', ''), 260)}"
            if f.get("line") is not None:
                loc += f":{f['line']}"
            lines.append(f"- `{loc}` — {sanitize_text(f.get('description', ''))}")
        lines.append("")

    lines.append("### Expected Verification (Not Yet Evaluated)")
    for chk in mapping.get("required_checks_display", []):
        lines.append(f"- Expected required: {sanitize_text(chk)}")
    for job in mapping.get("required_jobs", []):
        lines.append(f"- Expected required CI job: `{sanitize_text(job)}`")
    for job in mapping.get("expected_not_required_jobs", []):
        lines.append(f"- Expected not required on PR: `{sanitize_text(job)}` (main-only)")
    for indep in mapping.get("independent_checks", []):
        lines.append(f"- Independent check: {sanitize_text(indep)}")
    lines.append("")

    lines.append("### Coverage Gaps")
    if mapping.get("coverage_gaps"):
        for gap in mapping["coverage_gaps"]:
            lines.append(
                f"- **COVERAGE_GAP** (`{sanitize_text(gap['gate'])}`): {sanitize_text(gap['reason'], 240)}"
            )
    if mapping.get("advisory_gaps"):
        for gap in mapping["advisory_gaps"]:
            lines.append(
                f"- **Verification unavailable (advisory)** (`{sanitize_text(gap['gate'])}`): {sanitize_text(gap['description'], 240)}"
            )
    if not mapping.get("coverage_gaps") and not mapping.get("advisory_gaps"):
        lines.append("- None")
    lines.append("")

    lines.append("### Human Review & Authorization Requirements")
    if mapping.get("human_review_required"):
        lines.append("- Human review: **REQUIRED** (pending; never satisfied by CI)")
    else:
        lines.append("- Human review: Standard Code Owner review pending (never satisfied by CI)")
    if mapping.get("deployment_authorization_required"):
        lines.append(
            "- Deployment authorization: **REQUIRED SEPARATE HUMAN ACTION** (pending; never satisfied by CI)"
        )
    lines.append("")
    return "\n".join(lines)


def render_ci_gate_summary(evaluation: dict[str, Any]) -> str:
    lines: list[str] = [
        "## Governance Final Gate (`ci-gate`)",
        "",
        f"**Overall Result:** `{evaluation['overall_status']}`",
        "",
        "### Actual Automated Check Outcomes",
        "| Job | Outcome | Raw Result |",
        "| --- | --- | --- |",
    ]
    for job, outcome in sorted(evaluation.get("job_outcomes", {}).items()):
        lines.append(
            f"| `{sanitize_text(job)}` | `{outcome['status']}` | `{sanitize_text(outcome['raw_result'] or 'missing')}` |"
        )
    lines.append("")

    lines.append("### Mandatory Failures & Unexpected Skips")
    all_failures = list(evaluation.get("mandatory_failures", [])) + list(
        evaluation.get("coverage_gap_failures", [])
    )
    if all_failures:
        for msg in all_failures:
            lines.append(f"- **Verification failed:** {sanitize_text(msg, 260)}")
    else:
        lines.append("- None (all required automated CI checks passed)")
    lines.append("")

    if evaluation.get("advisory_gaps"):
        lines.append("### Advisory Coverage Limitations (Non-Blocking)")
        for gap in evaluation["advisory_gaps"]:
            lines.append(
                f"- **Verification unavailable (advisory)** (`{sanitize_text(gap['gate'])}`): {sanitize_text(gap['description'], 240)}"
            )
        lines.append("")

    if evaluation.get("independent_checks"):
        lines.append("### Independent Checks (Not Aggregated Here)")
        for indep in evaluation["independent_checks"]:
            lines.append(f"- {sanitize_text(indep)}")
        lines.append("")

    lines.append("### Outstanding Human Decisions")
    if evaluation.get("human_review_required"):
        lines.append("- Human review: **PENDING** (never marked SUCCESS by automated CI)")
    else:
        lines.append("- Human review: **PENDING** (Code Owner review is not satisfied by CI)")
    if evaluation.get("deployment_authorization_required"):
        lines.append(
            "- Deployment authorization: **PENDING SEPARATE HUMAN ACTION** (never marked SUCCESS by automated CI)"
        )
    lines.append("")
    return "\n".join(lines)


def render_fail_closed_summary(reason: str) -> str:
    return "\n".join(
        [
            "## Governance Final Gate (`ci-gate`)",
            "",
            "**Overall Result:** `FAILURE`",
            "",
            "### Mandatory Failures",
            f"- **Verification failed:** {sanitize_text(reason, 260)}",
            "",
            "### Outstanding Human Decisions",
            "- Human review: **PENDING** (never marked SUCCESS by automated CI)",
            "",
        ]
    )


def _append_summary(path_str: str | None, content: str) -> None:
    if not path_str:
        return
    summary_path = Path(path_str)
    summary_path.parent.mkdir(parents=True, exist_ok=True)
    with summary_path.open("a", encoding="utf-8") as handle:
        handle.write(content)
        if not content.endswith("\n"):
            handle.write("\n")


def _parse_job_results_arg(path_str: str | None) -> dict[str, Any]:
    if not path_str:
        raise MappingError("Missing job-results JSON path.")
    return load_json_object(path_str, "job-results")


def main(argv: list[str] | None = None) -> None:
    parser = argparse.ArgumentParser(
        description="Explicit Bethuya governance gate-to-check mapper and evaluator."
    )
    sub = parser.add_subparsers(dest="command", required=True)

    p_map = sub.add_parser("map", help="Map classifier output to required verification.")
    p_map.add_argument("--classification-json", required=True)
    p_map.add_argument("--output-json", default=None)
    p_map.add_argument("--summary-file", default=None)

    p_eval = sub.add_parser("evaluate", help="Evaluate ci-gate from actual job results.")
    p_eval.add_argument("--classification-json", required=True)
    p_eval.add_argument("--mapping-json", required=True)
    p_eval.add_argument("--job-results-json", required=True)
    p_eval.add_argument(
        "--expected-not-required",
        default=",".join(DEFAULT_EXPECTED_NOT_REQUIRED_JOBS),
        help="Comma-separated list of jobs explicitly NOT_REQUIRED on PRs.",
    )
    p_eval.add_argument("--output-json", default=None)
    p_eval.add_argument("--summary-file", default=None)

    args = parser.parse_args(argv)

    if args.command == "map":
        try:
            classification = load_json_object(args.classification_json, "classification")
            mapping = build_mapping(classification)
            serialized = json.dumps(mapping, indent=2) + "\n"
            if args.output_json:
                out_path = Path(args.output_json)
                out_path.parent.mkdir(parents=True, exist_ok=True)
                out_path.write_text(serialized, encoding="utf-8")
            else:
                sys.stdout.write(serialized)
            _append_summary(args.summary_file, render_diff_gate_summary(classification, mapping))
        except MappingError as exc:
            fail(f"Governance gate mapping failed closed: {exc}")
        except Exception as exc:  # pragma: no cover - defensive fail-closed guard
            fail(f"Governance gate mapping unexpected error: {sanitize_text(exc)}")
        return

    if args.command == "evaluate":
        try:
            classification = load_json_object(args.classification_json, "classification")
            mapping = load_json_object(args.mapping_json, "mapping")
            job_results = _parse_job_results_arg(args.job_results_json)
            expected_not_required = [
                item.strip()
                for item in (args.expected_not_required or "").split(",")
                if item.strip()
            ]
            evaluation = evaluate_gate(classification, mapping, job_results, expected_not_required)
            serialized = json.dumps(evaluation, indent=2) + "\n"
            if args.output_json:
                out_path = Path(args.output_json)
                out_path.parent.mkdir(parents=True, exist_ok=True)
                out_path.write_text(serialized, encoding="utf-8")
            else:
                sys.stdout.write(serialized)
            _append_summary(args.summary_file, render_ci_gate_summary(evaluation))
            if evaluation["overall_status"] != "SUCCESS":
                reasons = evaluation["mandatory_failures"] + evaluation["coverage_gap_failures"]
                fail(
                    f"ci-gate failed with status {evaluation['overall_status']}: "
                    + "; ".join(sanitize_text(r, 160) for r in reasons)
                )
        except MappingError as exc:
            _append_summary(args.summary_file, render_fail_closed_summary(str(exc)))
            fail(f"ci-gate failed closed: {exc}")
        except Exception as exc:  # pragma: no cover - defensive fail-closed guard
            _append_summary(args.summary_file, render_fail_closed_summary(str(exc)))
            fail(f"ci-gate unexpected error: {sanitize_text(exc)}")


if __name__ == "__main__":
    main()
