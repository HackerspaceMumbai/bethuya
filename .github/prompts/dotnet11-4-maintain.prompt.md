---
mode: agent
description: Design safe longitudinal benchmarking and branch maintenance without enabling automation
---
Read `docs/dotnet11/spec.md`, `docs/dotnet11/benchmark-report.md`, `docs/dotnet11/cutover-readiness.md`, `AGENTS.md`, and `tasks/lessons.md` if present. Confirm Execution 3 review approval; otherwise STOP.

Execute **only Execution 4** on local `eval/dotnet-11`. Draft weekly manual `main` synchronization and migration/security divergence checks. Design four-week repeatable comparisons on a trusted local machine or isolated private environment. Each week needs its own contemporaneous, alternating Config A control (never the Execution 2 baseline or an earlier week's A); keep raw artifacts on `eval/dotnet-11` only, never `main`. A public-repo self-hosted runner is not an acceptable default. If proposing GitHub Actions, draft a `workflow_dispatch` workflow only; note `schedule` requires approved default-branch workflow placement. Do not enable any remote workflow. Update `docs/dotnet11/cutover-readiness.md` with a ten-point summary, actual artifacts/SHAs, pending evidence and maintenance costs.

**HARD STOP:** No pushes, PRs, merges, schedules, production deployments or automatic cutover.
