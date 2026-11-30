---
mode: agent
description: Evaluate net11 runtime, EF Core 11 and approved optimizations separately
---
Read `docs/dotnet11/spec.md`, `docs/dotnet11/assessment.md`, `benchmarks/baseline-net10.md`, `AGENTS.md`, and `tasks/lessons.md` if present. Verify approval, shared harness revision and actual baseline artifacts. If missing, STOP and state the prerequisite. The baseline validates the harness; it is not the comparison control.

Execute **only Execution 3** on local `eval/dotnet-11`. Keep A (.NET 10 SDK + EF 10), B (net11 + pinned EF 10), C (net11 + EF 11), D (approved incremental optimizations), and optional E (experimental) distinct; document inseparable dependencies. Run build, TUnit, integration/E2E and smoke checks where executable. Provide exact alternating >=3x A/B/C/D benchmark command or analyze supplied raw artifacts, never fabricate. **Config A precedence:** contemporaneous, alternating Config A runs are the authoritative control for B/C/D and the final comparison; the Execution 2 baseline is pre-upgrade reference and harness validation only. Report A-versus-baseline drift separately; never use the baseline as the control or in place of a missing A (mark NOT MEASURED). Check SQL/migrations and cross-platform verification status.

Write `docs/dotnet11/benchmark-report.md`, `docs/dotnet11/compatibility-report.md`, and `docs/dotnet11/cutover-readiness.md` with four-config comparison, attribution, variance, SHAs, backports and GO/HOLD/INSUFFICIENT recommendation. Four weekly runs are required before GO.

**HARD STOP:** No main merge, push, PR, production or workflow changes. Present reports for review.
