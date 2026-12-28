#!/usr/bin/env python3
"""Fail-closed parser for `dotnet list package --vulnerable --include-transitive --format json`."""

import json
import sys


def fail(msg):
    print(f"::error::{msg}")
    sys.exit(1)


def check_problems(obj, scope):
    if "problems" not in obj:
        return
    problems = obj["problems"]
    if not isinstance(problems, list):
        fail(f"Malformed 'problems' in {scope}: expected a list.")
    if problems:
        details = []
        for p in problems:
            if isinstance(p, dict):
                level = p.get("level", "unknown")
                text = p.get("text", str(p))
                details.append(f"[{level}] {text}")
            else:
                details.append(str(p))
        fail(f"NuGet audit reported problems in {scope}: " + "; ".join(details))


def main(argv):
    if len(argv) != 2:
        fail("Usage: check_nuget_vulnerabilities.py <report-json-path>")

    try:
        with open(argv[1], encoding="utf-8-sig") as f:
            data = json.load(f)
    except Exception as exc:
        fail(f"Failed to parse vulnerability report JSON: {exc}")

    if not isinstance(data, dict):
        fail("Malformed vulnerability report: root must be a JSON object.")

    check_problems(data, "report root")

    if "projects" not in data:
        fail("Malformed vulnerability report: missing 'projects' key.")

    projects = data["projects"]
    if not isinstance(projects, list) or not projects:
        fail("Malformed vulnerability report: 'projects' must be a non-empty list.")

    findings = []
    for idx, project in enumerate(projects):
        if not isinstance(project, dict):
            fail(f"Malformed project entry at index {idx}: expected an object.")
        path = project.get("path")
        if not isinstance(path, str) or not path.strip():
            fail(f"Malformed project entry at index {idx}: missing or empty 'path'.")

        check_problems(project, path)

        if "frameworks" not in project:
            continue

        frameworks = project["frameworks"]
        if not isinstance(frameworks, list):
            fail(f"Malformed 'frameworks' in {path}: expected a list.")

        for fw_idx, framework in enumerate(frameworks):
            if not isinstance(framework, dict):
                fail(f"Malformed framework entry {fw_idx} in {path}: expected an object.")
            fw_name = framework.get("framework")
            if not isinstance(fw_name, str) or not fw_name.strip():
                fail(f"Malformed framework entry {fw_idx} in {path}: missing or empty 'framework'.")

            for bucket in ("topLevelPackages", "transitivePackages"):
                if bucket not in framework:
                    continue
                pkgs = framework[bucket]
                if not isinstance(pkgs, list):
                    fail(f"Malformed '{bucket}' in {path} [{fw_name}]: expected a list.")
                for pkg_idx, pkg in enumerate(pkgs):
                    if not isinstance(pkg, dict):
                        fail(f"Malformed package entry {pkg_idx} in {path} [{fw_name}] ({bucket}): expected an object.")
                    pkg_id = pkg.get("id", "<unknown>")
                    if "vulnerabilities" not in pkg:
                        continue
                    vulns = pkg["vulnerabilities"]
                    if not isinstance(vulns, list):
                        fail(f"Malformed 'vulnerabilities' for {pkg_id} in {path} [{fw_name}] ({bucket}): expected a list.")
                    for vuln in vulns:
                        if not isinstance(vuln, dict):
                            fail(f"Malformed vulnerability entry for {pkg_id} in {path} [{fw_name}] ({bucket}): expected an object.")
                        findings.append(
                            f"{path} [{fw_name}] ({bucket}): "
                            f"{pkg_id} {pkg.get('resolvedVersion', '')} - "
                            f"{vuln.get('severity', '')} {vuln.get('advisoryurl', '')}"
                        )

    if findings:
        print("::error::Vulnerable packages detected:")
        for line in findings:
            print(f"  - {line}")
        sys.exit(1)

    print(f"Scanned {len(projects)} project(s): no vulnerable direct or transitive packages found.")


if __name__ == "__main__":
    main(sys.argv)
