# Specification: Evidence-driven .NET 11 evaluation for Bethuya

- Repository: `HackerspaceMumbai/bethuya`
- Local agent: GitHub Copilot Desktop App (GCA)
- Production and `main`: .NET 10 LTS, unchanged
- Long-lived evaluation branch: `eval/dotnet-11`
- Origin: #nov26MTP .NET Conf 2026 recap

## Mission and decision rights
Evaluate actual Bethuya workloads for reproducible .NET 11 performance, resource, correctness, and developer-experience benefits. The decision is not predetermined: **HOLD ON .NET 10** is a successful outcome. .NET 10 LTS and .NET 11 STS currently share a November 2028 support end date; evaluate early-adopter ecosystem churn, dependency stability, maintenance, and rollback costs rather than assuming STS is lower quality. Confirm support dates when assessment runs.

Production stays on .NET 10. Do not modify production resources, deployment/CD workflows, production databases, or `main` application code. Do not merge or deploy .NET 11. Cutover is a separate human decision. No pushes, PR creation, merges, remote workflow changes, or schedules without explicit approval. An approved, separately scoped .NET 10 benchmark-harness PR to `main` is the sole proposed exception and must not be created or merged without approval.

## Local Git workflow
Read `AGENTS.md`, then `tasks/lessons.md` if present; inspect `git status`, branch topology, repository conventions, and tests. Preserve uncommitted work. Update `tasks/todo.md` without overwriting unrelated content. Use local `eval/dotnet-11` for assessment and upgrade. It is created once, from clean `main`, by **Initial Git setup** before Execution 1; if it is absent when any execution starts, STOP and inspect existing history rather than creating it ad hoc. No history rewrites. The Execution 2 shared harness is developed separately on `bench/shared-harness`, cut from `main`, never by copying the eval branch wholesale. After human-approved harness integration into `main`, bring it into eval via a reviewed local merge. Do not automatically merge anything.

### Initial Git setup
Complete this once, before Execution 1, from the Bethuya repository:

1. Confirm the working tree is clean (`git status --porcelain` prints nothing). Otherwise STOP.
2. Create `eval/dotnet-11` from a clean, up-to-date `main`. Run these commands one at a time and stop at the first non-zero exit, because PowerShell does not abort a multi-line paste when a native command fails:

   ```powershell
   git switch main
   git pull --ff-only
   git switch -c eval/dotnet-11
   ```

   If `git switch main` fails (for example `main` is checked out in another worktree) or `git pull --ff-only` fails (local `main` is stale or has diverged), do not run `git switch -c` from the current HEAD and do not reset, rebase or rewrite `main`: run `git fetch origin main`, record the `origin/main` SHA, and run `git switch -c eval/dotnet-11 --no-track origin/main` instead.

   Post-condition: after `git fetch origin main`, `git rev-parse HEAD` must equal `git rev-parse origin/main`; record that SHA as the assessed `main` base. If they differ, STOP and report before committing anything (the new branch has no commits of its own yet, so it can be recreated from `origin/main`).
3. Extract the package into the repository and commit **only** these five files, staged by explicit path:
   - `docs/dotnet11/spec.md`
   - `.github/prompts/dotnet11-1-assess.prompt.md`
   - `.github/prompts/dotnet11-2-baseline.prompt.md`
   - `.github/prompts/dotnet11-3-upgrade-and-compare.prompt.md`
   - `.github/prompts/dotnet11-4-maintain.prompt.md`

   Confirm with `git diff --cached --name-only` that exactly these five are staged before committing.
4. Confirm the working tree is clean and record the setup commit SHA. Only then run Execution 1.

## Non-negotiable safeguards
- Stable GA runtime, SDK, EF and provider packages for primary comparisons; verify versions and features against official Microsoft documentation and authoritative package metadata. No previews/RCs in primary comparisons.
- Synthetic, deterministic data only; isolated databases; no production access, PII, secrets, destructive production migrations, or unauthorized external service calls.
- Preserve tests, auth/authz, privacy routing, domain invariants, Blazor render modes, and security behavior. Never trade correctness for speed.
- Report measured results only, with raw artifacts and environment metadata. Missing runs are **NOT MEASURED**, never estimated.
- Current host gets actual verification. Windows 11, WSL, Linux container, and MAUI platform-specific targets each get applicable commands and `Pending manual/CI verification` if not executed. Never claim cross-platform success from one host.
- Approval gate after each execution. Respect the prompt file's scope and stop condition.

## Final rules
These four rules take precedence over any conflicting text in this spec or in the phase prompts.

1. **Execution 2 reads first.** Read the specification and assessment from `eval/dotnet-11` before switching to `bench/shared-harness`, and preserve their commit references.
2. **Benchmark ownership.** Keep `benchmarks/baseline-net10.md` and raw evaluation artifacts out of the harness PR targeting `main`.
3. **Config A precedence.** Contemporaneous, alternating Config A runs are the authoritative control for the final comparison. The earlier baseline is for pre-upgrade reference and harness validation.
4. **Initial setup.** Create `eval/dotnet-11` from a clean `main` first, then add and commit the five specification/prompt files before running Execution 1 (see Initial Git setup).

## Execution 1: focused audit and shortlist (no application edits)
Precondition: Initial Git setup is complete (on `eval/dotnet-11`, five files committed, clean tree); otherwise STOP. Inspect actual implementation rather than assuming README accuracy. Determine whether AppHost is file-based. Resolve apparent SQL Server versus PostgreSQL descriptions by checking AppHost, `azure.yaml`, provider packages, DbContext registration, migrations, deployment and test configurations. Inventory contexts, models, indexes, JSON/owned/complex types, transactions, concurrency tokens and relevant versions.

Prioritize three implemented user paths: **registration, attendee curation, Community Passport**. If absent, select the nearest real critical paths and explain substitution. Locate calling code and hot queries/writes. Identify generated SQL and query plans using synthetic isolated DB only if readily feasible; otherwise document how to reproduce later. Examine N+1, overfetching, joins, ordering, pagination, indexes, round trips, concurrency and tracking. Distinguish findings: A .NET 10-fixable, B automatic .NET 11, C .NET 11-only, D framework-independent. No performance claims without measurements.

Audit stable .NET 11/EF Core 11/provider compatibility and breaking changes as `Applies / Does not apply / Requires verification`, with source links. Check EF split-query concurrency, shared owned instances, JSON collection keys, migration naming/discovery and Design/tools; SQL Server compatibility level 160, SqlClient 7 and Entra auth package if relevant; floating-point-to-decimal conversion behavior, minimum hardware, images, Azure hosting; Aspire, MAF/Foundry, Npgsql or SQL provider, Vogen, TUnit, Blazor Blueprint, Cloudinary and MAUI as actually used.

Shortlist 3–5 **code-grounded** candidates from runtime/JIT, EF query changes, ASP.NET/Blazor SSR caching/circuit behavior, C# 15 unions/closed hierarchies, Aspire `#:include` (only if relevant), MAF orchestration and build/startup. For Runtime Async, distinguish library/runtime behavior from application opt-in: treat application opt-in as an optional separate experiment unless official GA docs establish otherwise. C# 15 DX/correctness benefits need not show a performance gain, but require concrete tests/maintainability evidence. No personalized caching without auth isolation. Verify each claimed feature is shipped, stable and applicable.

Write `docs/dotnet11/assessment.md`: evidence and links, DB engine per environment, three paths, compatibility blockers, opportunity matrix (`candidate | actual file/query | classification | hypothesis | metric | stable/experimental | effort | risk | recommendation`), and shortlist; record the `main` SHA assessed. Commit `assessment.md` and the `tasks/todo.md` update (plus any `tasks/lessons.md` entry) locally on `eval/dotnet-11` (no push) so Execution 2 can preserve their commit references; later changes are new commits, never amends. **STOP for approval.**

## Execution 2: .NET 10 benchmark harness and baseline
Only after shortlist approval. **Read before you switch:** with `eval/dotnet-11` checked out and clean, read `docs/dotnet11/spec.md` and `docs/dotnet11/assessment.md` from `eval/dotnet-11` before switching to `bench/shared-harness`, and preserve their commit references: the `eval/dotnet-11` HEAD SHA, the last commit touching each file (`git log -n1 --format=%H -- <path>`), and the `main` SHA the assessment was based on. Carry them verbatim into the Execution 2 report, the proposed harness-PR text, and `benchmarks/baseline-net10.md`. After switching, read eval files only with `git show eval/dotnet-11:<path>`; never check them out or copy them across. Inspect `tests/Bethuya.Benchmarks` and `scripts/load-test.ps1` if present. Develop shared harness on `bench/shared-harness` from `main` (as in Initial Git setup: fetch and branch from `origin/main` when local `main` cannot be checked out or fast-forwarded; right after creation `git rev-parse HEAD` must equal `git rev-parse origin/main`), compatible with .NET 10, without importing eval changes. Use BenchmarkDotNet for microbenchmarks, isolated containerized **real** database for query/integration tests (not EF InMemory), and reproducible HTTP load tests with synthetic seeded data. Verify README registration goal (p95 <80 ms at 2,500 RPS) and use it if applicable/feasible, otherwise document why not; do not treat a stated target as measured reality.

Pin Configuration A to a specific **.NET 10 SDK** (not SDK 11 targeting net10); record `global.json` behavior, compiler, runtime, EF/provider versions. Provide a repeatable PowerShell 7 script `scripts/run-dotnet11-eval.ps1` (and cross-platform instructions) supporting `smoke` and full modes, environment checks, Release builds, DB start/seed/reset, warmup, JSON/CSV export and cleanup. Do not silently install or change global tooling. One-iteration smoke proves harness operation, **not performance**. Full baseline: >=3 independent runs with raw artifacts, commit SHA, OS/CPU/hardware, SDK, package versions, DB engine/version, seed/size, load/concurrency, warmups, latency p50/p95/p99, throughput, error rate, allocations, CPU/memory/GC, SQL count, DB time, startup, build and TUnit durations as applicable. Report variability and distinguish unmeasured metrics. Full runs may be handed to the human if too long.

Prepare **proposal only** for separate `main` harness PR; no PR or merge without approval. After approval/merge, use exact common harness revision on both branches.

**Benchmark ownership.** The harness PR targeting `main` contains the harness only: benchmark/load-test code, `scripts/run-dotnet11-eval.ps1`, run instructions, and the `tasks/todo.md` plan entry that `AGENTS.md` requires for that work. `benchmarks/baseline-net10.md` and all raw evaluation artifacts (BenchmarkDotNet/NBomber output, JSON/CSV exports, logs, binlogs, SHA-256 manifests) belong to `eval/dotnet-11` only; never commit them on `bench/shared-harness`, include them in the harness PR diff, or add them to `main`. The script writes by default to the git-ignored `artifacts/dotnet11-eval/<run-id>/`. On `eval/dotnet-11`, commit the JSON/CSV exports plus a SHA-256 manifest under `benchmarks/raw/<run-id>/` after checking them for local paths, machine names and credentials; logs, binlogs and other bulky output stay in the ignored directory with path and SHA-256 recorded in the manifest. Commit the harness locally on `bench/shared-harness` (no push) and record that commit SHA as the harness revision. Before proposing the PR, `git diff --name-only origin/main...bench/shared-harness` must list only the paths the harness PR may contain (above) and none of `benchmarks/baseline-net10.md`, `benchmarks/raw/**`, `artifacts/**`, `BenchmarkDotNet.Artifacts/**`, `*.binlog`, result files, `docs/dotnet11/**` or `.github/prompts/dotnet11-*`. Switch back to `eval/dotnet-11` only when `git status --porcelain` is empty on `bench/shared-harness`, so no uncommitted harness files carry across.

Save `benchmarks/baseline-net10.md` on `eval/dotnet-11` (after switching back as described above) with raw artifact references, the commit references above, the harness revision SHA and environment metadata, never invented numbers. It is pre-upgrade reference and harness validation only; Execution 3's contemporaneous, alternating Config A runs are the authoritative control. **STOP for approval of harness and baseline.**

## Execution 3: controlled upgrade and comparison
Prerequisites: approved shortlist, approved shared harness revision, valid raw .NET 10 baseline. Work locally on `eval/dotnet-11` only. Keep logically isolated commits/configurations and immutable SHAs:
- **A** .NET 10 SDK + net10 + EF Core 10 control, run contemporaneously and alternating with B/C/D (see **Config A precedence** below).
- **B** .NET 11 SDK + net11 with **EF Core 10 packages pinned** and only strictly required compatible dependencies. If not technically possible, show exact blocker and mark runtime-only attribution unavailable. Note changing SDK, ASP.NET shared framework or base image may confound a pure JIT claim; report precisely.
- **C** B plus EF Core 11 and matching stable provider, no discretionary code optimization; check SQL, plans, migrations, concurrency and behavior.
- **D** C plus approved changes, one logical change per commit, each with hypothesis, correctness checks and incremental benchmark. Try applicable improvements on .NET 10 separately to identify backports.
- **E** optional experimental flags/features (including application Runtime Async opt-in if still preview), isolated and excluded from production-readiness evidence.

For each config run restore/build, TUnit, integration and relevant E2E tests, and a smoke benchmark; capture failures. Full A/B/C/D measurements: same machine, DB version, deterministic seed and reset, load/concurrency and Release settings, >=3 alternating runs, preferably same controlled execution window. **Config A precedence:** contemporaneous, alternating Config A runs from this execution are the authoritative control for every B/C/D comparison and the final report; the Execution 2 baseline is pre-upgrade reference and harness validation only. Report A-versus-baseline drift separately as an environment-stability signal; never use the baseline as the denominator for B/C/D deltas or in place of a missing contemporaneous A (mark that comparison **NOT MEASURED**). Use exact runner command or ingest actual artifacts. Report confidence/variance; if noise makes a <=5% regression indeterminate, label **INCONCLUSIVE** and repeat rather than claiming no regression. Check auth/privacy, migration/rollback and platform-specific verification. No unapproved infrastructure changes.

Write `docs/dotnet11/benchmark-report.md` (including raw result references into `benchmarks/raw/<run-id>/`, no separate orphaned `results-net11.md`), `docs/dotnet11/compatibility-report.md`, and `docs/dotnet11/cutover-readiness.md`. Table must include A, B, C and D, units, % changes relative to the contemporaneous A, variability, correctness, SHAs and limitations. Classify each candidate: `Adopt later with .NET 11`, `Backport to .NET 10`, `Investigate`, `Reject`. Gains equally achievable on .NET 10 do not support .NET 11 cutover. **STOP for review.**

## Cutover screening (not permission)
A potential `GO FOR CUTOVER REVIEW` requires either >=20% p95 latency improvement or throughput gain on at least two critical user paths, or >=30% allocations reduction on two critical workloads with material operational benefit; no critical path >5% worse after noise assessment; no correctness/security regression, elevated error rate, meaningful memory regression, or critical blocker; passing relevant tests, proven migration recovery and tested rollback; four consecutive comparable weekly evaluations, each judged against its own contemporaneous alternating Config A control. Specify predeclared workload thresholds, confidence intervals and practical relevance. If results are noisy, incomplete or not yet four weeks old, use `INSUFFICIENT EVIDENCE`, not GO. Otherwise `HOLD ON .NET 10` where the case fails. Human approval is always required.

## Execution 4: sustainable evaluation, no remote changes
Draft a weekly `main` -> `eval/dotnet-11` local merge runbook with manual conflict resolution, schema/migration, security/privacy and package checks. Never rewrite history or automate merges. Design repeatable four-week comparisons, each week with its own contemporaneous alternating Config A control (never the Execution 2 baseline or an earlier week's A), and raw artifact retention on `eval/dotnet-11` only (JSON/CSV exports plus SHA-256 manifest under `benchmarks/raw/<run-id>/`, per Execution 2). For a **public repository**, do not configure a self-hosted runner exposed to untrusted PR code. Prefer manual trusted local runs or an isolated private benchmark environment. If proposing GitHub `schedule`, explain it runs from the default branch and requires an explicitly approved workflow change there; do not add/enable it. A `workflow_dispatch` proposal is allowed as a draft, not a remotely enabled workflow. Provide maintenance cost and a ten-point executive summary in `docs/dotnet11/cutover-readiness.md`. **STOP; no pushes, PRs, schedules, merges or deployments.**

## Final reporting contract
Each execution ends with changed files, branch, commit SHAs, tests actually run, raw artifacts, pending verification, blockers, and explicit requested approval. Do not execute subsequent phases automatically. Never optimize for a positive upgrade decision.
