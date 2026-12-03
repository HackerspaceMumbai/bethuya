# .NET 10 Evaluation Baseline

## Status

**Smoke validation only; the full three-run baseline is NOT MEASURED.** The smoke run verifies harness execution and output shape; it is not the authoritative Config A control and must not be used to claim a .NET 10 vs. .NET 11 performance difference. For the final comparison, use contemporaneous, alternating Config A runs as the authoritative control. This earlier baseline is for pre-upgrade reference and harness validation.

## Preserved references

| Reference | Commit |
|---|---|
| Approved specification and prompt package | `f8f58379ac6abbe40f403a39714bb86c00904d2a` |
| Execution 1 assessment and approved shortlist | `d9f0dd559a25da7bf6fdc8c23c53d7cf76d598cb` |
| Main commit assessed in Execution 1 | `8ad8059b6b2e0c5c2d7c1787513069ee81293ed0` |
| Verified `origin/main` base for `bench/shared-harness` | `7684f101ebb3456c57bbb014bdc80b4bafb88a8a` |
| Shared harness commit | `303a4c62c000d8dc58193a35942a5fecbb82bd6c` |
| Clean-tree smoke commit | `303a4c62c000d8dc58193a35942a5fecbb82bd6c` |

Between the assessed main commit and the verified harness base, main advanced by 31 files (`4,746` insertions and `148` deletions), chiefly for the session-speaker collection and planning workflow. No SDK, package, target-framework, or CI configuration files changed in that drift.

## Smoke run

- Run ID: `smoke-committed`
- Harness commit: `303a4c62c000d8dc58193a35942a5fecbb82bd6c`; clean working tree.
- Environment: Windows 11 build `10.0.26320`, Intel Core Ultra 7 255H (16 logical processors), .NET SDK `10.0.403`, runtime `.NET 10.0.14`, Docker `29.9.2`.
- Database: isolated loopback PostgreSQL `18.6` using Npgsql EF Core; image `postgres:18.6@sha256:e3d24f6906d0760bf4da0dae872415391ededefad23fd471c47dc53b0ddf3c42`.
- Resolved benchmark packages: EF Core `10.0.14`, Npgsql EF Core `10.0.3`, Npgsql `10.0.3`, BenchmarkDotNet `0.15.8`.
- Synthetic data seed: `20261203`; benchmark anchor: `2026-12-03T00:00:00+00:00`.
- All four sidecars were stable; the three PostgreSQL scenarios captured SQL; validation failures: zero. The runner removed the container. The manifest contains 35 artifact hashes (the manifest does not hash itself).

| Scenario | Benchmark P50 | P95 | P99* | Allocated bytes/op | SQL commands / rows per profiled operation |
|---|---:|---:|---:|---:|---:|
| Curation dashboard, 100 registrations | 46.1059 ms | 52.311 ms | 52.311 ms | 2,778,912 | 4 / 421 |
| Impact preview, 25 selected | 0.0134 ms | 0.015856 ms | 0.015856 ms | 4,622 | Not database-backed |
| Journey dashboard, 100 members | 14.2164 ms | 15.8968 ms | 15.8968 ms | 1,095,152 | 3 / 475 |
| Passport organizer view, 100 members | 20.00975 ms | 23.19225 ms | 23.19225 ms | 348,680 | 10 / 54 |

The smoke profile has one run and five measured iterations per benchmark; these numbers are harness-validation observations, not stable baseline estimates. SQL profiling uses five separate request-shaped operations outside the timed benchmark loops. Pooled timed operations use EF context factories without the SQL-counting interceptor. `BuildImpactPreview` measures 16 candidate previews per invocation; the table reports BenchmarkDotNet's normalized per-operation measurements.

`*` BenchmarkDotNet has no P99 column. The runner derives nearest-rank percentiles from measured workload iterations. With five smoke samples, P99 equals the sample maximum; even the full default of 50 iterations per run and 150 pooled samples does not make P99 a robust tail-latency guarantee. Interpret it as an empirical summary alongside P50/P95 and the raw measurements.

## Full baseline command

Run from the repository root with a clean tree, PowerShell 7.5+, Docker, and .NET SDK `10.0.403`:

```powershell
pwsh -NoProfile -File scripts/run-dotnet11-eval.ps1 -Mode full -Runs 3
```

The runner uses database sizes `100`, `500`, and `2000`; selected-attendee counts `25`, `100`, and `400`; ten warmups and 50 measured iterations; deterministic synthetic data; and a digest-pinned PostgreSQL container bound to loopback. It verifies the .NET runtime and EF Core/Npgsql pins, writes run artifacts under the gitignored `artifacts/dotnet11-eval/` directory, and removes its container on completion. The pinned image was pulled successfully for the smoke run. The full command has **not** been executed.

## Separate CI finding (not changed)

The E2E job in `.github/workflows/ci.yml` provisions SQL Server 2022 and supplies SQL Server connection strings, while the application's database path and this evaluation harness use PostgreSQL/Npgsql. This is recorded as a separate CI mismatch finding only; CI configuration was not changed in Execution 2.

## Outstanding prerequisites

- Execute and retain the full three-run .NET 10 baseline before treating this as a performance control.
- PowerShell 7.5+ and Docker are required; other machines need access to the pinned PostgreSQL image.
- No .NET 11 SDK/runtime is installed in this environment, so the later .NET 11 comparison cannot yet run.
- Preserve the approved rule that final comparisons use alternating, contemporaneous Config A control runs. Keep results and raw artifacts on the evaluation branch, not in the shared-harness PR.

Raw smoke outputs and their SHA-256 manifest are committed under [`benchmarks/raw/smoke-committed/`](raw/smoke-committed/).
