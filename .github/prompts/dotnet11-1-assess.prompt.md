---
mode: agent
description: Audit Bethuya databases and .NET 11 compatibility; stop for shortlist approval
---
Read `docs/dotnet11/spec.md`, `AGENTS.md`, and `tasks/lessons.md` if present. Follow local Desktop App Git safety rules. Inspect Git status before branch operations; do not disturb unrelated work.

**Precondition:** the spec's Initial Git setup is complete: the current branch is `eval/dotnet-11` (created from clean `main`), the five spec/prompt files are committed, and the working tree is clean. Otherwise STOP and report; do not create the branch or commit the package from this prompt.

Execute **only Execution 1** of the spec. Focus first on actual database engine(s) and three real workflows (registration, curation, Community Passport); then assess stable .NET 11/EF 11 compatibility and shortlist 3–5 measurable opportunities. Verify claims with authoritative links; do not assume file-based Aspire or existing benchmark files. Record A/B/C/D classification and compatibility blockers. Update `tasks/todo.md` and write `docs/dotnet11/assessment.md`, recording the `main` SHA assessed; commit both, plus any `tasks/lessons.md` entry, locally on `eval/dotnet-11` (no push) so Execution 2 can preserve their commit references.

**HARD STOP:** No application edits, target-framework upgrades, benchmark implementation, remote push, PR or merge. Present findings and the assessment commit SHA, and request shortlist approval.
