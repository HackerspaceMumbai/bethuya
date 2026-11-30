# .NET 11 evaluation: Execution 1 assessment

## Decision summary

**Recommendation: approve a focused .NET 10 harness investigation, not a .NET 11 upgrade.** The audit found code-grounded opportunities, but no performance measurements, SQL plans, .NET 11 build, or workload results. Every performance hypothesis below is **NOT MEASURED**. No application or benchmark code was changed.

The strongest candidates are:

1. Curation dashboard CPU and allocation scaling (`CurationFairnessService`), measured separately from any code optimization.
2. Community Passport split-query and sequential-query shape (`CommunityPassportReadModelService`), including the EF Core 11 split-query concurrency change.
3. Community Journey dashboard loading and in-memory aggregation (`CommunityJourneyReadModelService`).
4. Curation's event/registration overfetch and repeated full-dashboard rebuild.

Approval requested: select or revise the shortlist before Execution 2. Execution 1 stops here.

## Revisions and scope

| Reference | SHA / value |
|---|---|
| Assessed `main` base | `8ad8059b6b2e0c5c2d7c1787513069ee81293ed0` |
| `eval/dotnet-11` setup commit | `f8f58379ac6abbe40f403a39714bb86c00904d2a` |
| Host | Windows worktree; .NET 10 SDKs are installed; .NET 11 SDK is not installed |

This is a source and compatibility audit, not a benchmark run. No SQL capture, query plan, database load, E2E run, build, or test run was performed. There are no raw measurement artifacts.

## Database and orchestration facts

- **AppHost:** `AppHost/AppHost/AppHost.csproj` is a conventional C# Aspire AppHost using `DistributedApplication.CreateBuilder`; no file-based `#:` directives were found in its C# sources.
- **Local development:** Aspire provisions PostgreSQL using `AddPostgres("postgres")` and `AddDatabase("BethuyaDb")` (`AppHost/AppHost/Extensions/DatabaseExtension.cs`). Infrastructure and MigrationService register the context through `AddNpgsqlDbContext<BethuyaDbContext>("BethuyaDb")`.
- **Azure Container Apps:** the same PostgreSQL resource is composed as a container in the Container Apps environment; this is not Azure SQL or Azure Database for PostgreSQL Flexible Server. `azure.yaml` starts the migration Container Apps job post-deploy. Its header comment saying "Azure SQL" and an AppHost migration TODO are stale.
- **Tests:** unit tests use EF InMemory and SQLite; integration tests have a real PostgreSQL fixture. InMemory/SQLite do not validate Npgsql SQL translation, PostgreSQL plans, or concurrent split-query behavior.
- **CI mismatch:** `.github/workflows/ci.yml`'s E2E job provisions SQL Server 2022, while the application uses Npgsql/PostgreSQL. Treat that job as a pre-existing, high-priority verification gap; do not use it as evidence of PostgreSQL correctness.
- **Migrations:** approximately 20 migrations are in Infrastructure. The design-time factory selects the Infrastructure migrations assembly. Backend startup migration is Development-only; the migration worker applies migrations for the orchestrated deployment. The model snapshot records EF product version `10.0.12`, while central EF packages are `10.0.14`.

## Critical paths inspected

### Registration

[`RegistrationEndpoints`](../../src/Hackmum.Bethuya.Backend/Endpoints/RegistrationEndpoints.cs) resolves an inclusion source, provisions/loads the community member, creates a registration and persists it. The registration list endpoint returns the entire event's registration entities, unpaged and tracked ([`RegistrationRepository.GetByEventIdAsync`](../../src/Hackmum.Bethuya.Infrastructure/Repositories/RegistrationRepository.cs)); loading full entities also materializes the protected government-ID fields in the application process. Those fields have `[JsonIgnore]` and are omitted from the serialized response, so this is not a wire-level disclosure finding. Government-ID upload buffers up to 10 MB and updates the tracked entity through `Update`, resulting in a full-row update.

Historical registration lookup materializes every prior registration for the supplied emails and groups in memory. Its case-sensitive `Contains(r.Email)` comparison does not match the case-insensitive normalization or the existing `lower("Email")` index strategy. Verify query plans and intended email semantics before changing it.

### Attendee curation

The availability endpoint is a single projection with a correlated count. The dashboard path in [`CurationEndpoints`](../../src/Hackmum.Bethuya.Backend/Endpoints/CurationEndpoints.cs) loads the event and all registrations, then calls `BuildDashboardAsync`. [`EventRepository.GetByIdAsync`](../../src/Hackmum.Bethuya.Infrastructure/Repositories/EventRepository.cs) includes both Registrations and Agenda/Sessions without `AsSplitQuery`; the event query can multiply rows across both collections and tracks/loads registration payloads before `GetByEventIdAsync` loads registrations again.

Proposal generation rebuilds the dashboard after the AI proposal. Each attendee decision separately updates a registration and creates its audit Decision with separate `SaveChanges` calls, so the state change and audit record are not atomic. It then reloads registrations and rebuilds the dashboard. These correctness and efficiency findings are independent of .NET 11.

[`CurationFairnessService.BuildDashboardAsync`](../../src/Hackmum.Bethuya.Backend/Services/CurationFairnessService.cs) computes a per-registration impact preview. For each registration, it filters selected attendees and materializes a new list; the preview repeatedly computes current and proposed fairness progress through multiple grouping passes. Current progress is invariant across candidates but is recomputed for each one. The work therefore scales superlinearly with registrant and selected counts; establish measured scaling before claiming a specific complexity or improvement.

### Community Passport and Journey

[`CommunityPassportReadModelService.BuildAsync`](../../src/Hackmum.Bethuya.Backend/Services/CommunityPassportReadModelService.cs) loads CommunityMember plus three collection navigations with `AsSplitQuery`, then separately loads registrations, participation ledger entries, events, relationship counts, and connections. The split query is a direct EF Core 11 compatibility test case. EF Core 11 can throw when a split query observes concurrent modification; it previously could return incomplete collection data. The remainder is a series of sequential database operations and includes full registration entities where projections may suffice.

[`CommunityJourneyReadModelService.GetDashboardReadModelAsync`](../../src/Hackmum.Bethuya.Backend/Services/CommunityJourneyReadModelService.cs) materializes all registrations, ledger entries, and community members for the window and aggregates in memory. The user-facing timeline projection also applies its limit after loading rows. This is a data-volume growth risk; measure realistic synthetic volumes and compare SQL-side aggregation/pagination before proposing a change. Any organizer dashboard cache requires authorization/role isolation.

## Compatibility assessment

Status labels describe the current audit evidence, not a guarantee of build or runtime compatibility.

| Area / change | Status | Bethuya evidence and required action |
|---|---|---|
| .NET release/support | Applies | Microsoft release index reports .NET 11 GA on 2026-11-10, STS active through 2028-11-14; .NET 10 LTS has the same listed end date. Confirm at each execution. [Release index](https://raw.githubusercontent.com/dotnet/core/main/release-notes/releases-index.json) |
| EF Core/Npgsql package line | Requires verification | EF 11 requires the .NET 11 SDK/runtime. Npgsql EF provider 11.0.0 is GA. The repository currently pins EF Core 10.0.14, `Npgsql` 10.0.3, and Aspire Npgsql integration 13.6.5; the resolved EF provider version and compatibility of that Aspire integration with EF/Npgsql 11 were not established. Pin and restore a stable, matching provider set before any comparison. [EF 11 breaking changes](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/breaking-changes) · [EF 11 what's new](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/whatsnew) · [Npgsql EF 11 release notes](https://www.npgsql.org/efcore/release-notes/11.0.html) |
| EF split-query concurrent modification | Applies | `CommunityPassportReadModelService.BuildAsync` uses `AsSplitQuery` on three collection Includes. EF 11 now throws `DbQueryConcurrencyException` if concurrent modification is detected. Test concurrent writes and compare a consistent transaction/retry versus a single query; do not assume provider retry handles it. |
| EF GroupBy enhancements | Requires verification | `AttendeeProfileRepository.GetPublicSummariesByEmailAsync` uses GroupBy with latest-row selection; Passport connection fallback also groups and orders. Capture generated SQL and verify translation and plans under Npgsql EF 11. |
| EF primitive collection configuration | Requires verification | `RegistrationConfiguration` serializes `List<string>` properties with explicit conversions and comparers. Check pending model changes and migrations after upgrade; no `Owns*`, `ToJson`, or complex-type mappings were found. |
| EF migration discovery/naming/snapshot | Requires verification | EF 11 changes no-migrations-found behavior, scaffolded migration class naming, and snapshot metadata. Existing handwritten migrations carry explicit attributes; verify discovery, generated names, migration diff, and fresh/existing-database update. `CA1707` is not configured; generated-code analyzer behavior needs a build check. |
| EF Design/tools packaging | Does not apply (as currently referenced) | No `Microsoft.EntityFrameworkCore.Tools` or `.Tasks` package is referenced; Design is directly referenced by application projects. Re-check the dependency graph if tooling changes. |
| EF owned JSON/shared owned entities | Does not apply | No `OwnsOne`, `OwnsMany`, `ToJson`, or complex property mapping was found. |
| SQL Server/SqlClient/Cosmos changes | Does not apply to production provider | Production code uses PostgreSQL/Npgsql, not SqlClient or Cosmos. The separate SQL Server CI E2E mismatch remains a repo issue, not evidence that these provider-specific EF changes apply. |
| Microsoft.Extensions.Hosting.Abstractions in shared framework | Applies to net11-only projects | `Microsoft.Extensions.Hosting.Abstractions` is explicitly referenced by Infrastructure, AI, and Agents with central version 10.0.15. .NET 11 reports NU1510 for explicit references when targeting net11-only. Remove it only for net11-only projects or condition it for net10 multi-targeting; warnings are errors. [Change](https://learn.microsoft.com/dotnet/core/compatibility/extensions/11/extensions-in-shared-framework) |
| Other shared-framework package references | Requires verification | No explicit references were found for the other eight newly shared Microsoft.Extensions packages in the scanned project/props files. Repeat a complete package-reference check during the upgrade. |
| BackgroundService failure exit code | Applies | `MigrationWorker.ExecuteAsync` runs migrations and always calls `StopApplication` in `finally`; `MigrationService/Program.cs` uses `host.Run()`. In .NET 11 a failed BackgroundService causes host run/stop tasks to throw by default, generally producing a non-zero job exit instead of the prior success-shaped exit. This is desirable failure visibility but changes deployment/job reporting. [Change](https://learn.microsoft.com/dotnet/core/compatibility/extensions/11/ihost-runasync-stopasync-throw-backgroundservice-failure) |
| ASP.NET Core OpenTelemetry semantics | Applies | ServiceDefaults includes `OpenTelemetry.Instrumentation.AspNetCore` and Aspire telemetry. ASP.NET Core 11 emits HTTP semantic tags by default, changes conventional `http.route` values, stops setting `Activity.StatusDescription` for unhandled exceptions, and adds `error.type` to the 5xx duration metric. Check for duplicate tags, dashboard route assumptions and metric-cardinality budgets. [Change](https://learn.microsoft.com/aspnet/core/breaking-changes/11/http-activity-otel-semconv?view=aspnetcore-11.0) |
| `DateOnly`/`TimeOnly.TryParse` | Does not apply to current call shapes; verify future changes | The .NET 11 change throws only for invalid `DateTimeStyles` or format specifiers, not for unparseable input. Current call sites use normal styles or valid exact formats. [Change](https://learn.microsoft.com/dotnet/core/compatibility/core-libraries/11/dateonly-timeonly-tryparse-argumentexception) |
| Blazor/ASP.NET Core behavioral changes | Requires verification | The app uses Blazor WebAssembly and server rendering. The client uses `WebAssemblyHostBuilder`; `App.razor` loads upload scripts. Enhanced-navigation resource preloading and client configuration behavior need focused checks. No hits were found for the reviewed removed MVC/OpenAPI/QuickGrid/concurrency-limiter APIs. The web pipeline already calls `UseAntiforgery`, so the deferred-SSR antiforgery change is not expected to apply. [ASP.NET Core 11 changes](https://learn.microsoft.com/aspnet/core/breaking-changes/11/overview?view=aspnetcore-11.0) |
| Aspire 17 / .NET 11 AppHost | Requires verification | The repository pins Aspire Hosting packages at 17.0.0; Foundry/Keycloak integrations are 13.6.4 previews. Current Aspire prerequisites state .NET 10 SDK for C# AppHosts and Aspire can run apps targeting .NET 8 or later. This does not verify the full Bethuya AppHost, integration packages, or publish path with net11. Keep previews out of primary comparisons and test the actual graph. [Prerequisites](https://aspire.dev/get-started/prerequisites/) |
| MAUI | Requires verification; out of initial web-path scope | `Bethuya.Hybrid.csproj` targets net10 Android/iOS/MacCatalyst and Windows, with `Microsoft.Maui.Controls` 10.0.50. MAUI 11 workload, platform-specific migrations and supported device behavior were not tested. No desktop/mobile .NET 11 claim is made. |
| Runtime Async | Optional/experimental comparison only | .NET 11 runtime documentation describes opt-in per project with `<Features>runtime-async=on</Features>` and `<UseRuntimeAsync>false</UseRuntimeAsync>` opt-out. The runtime libraries themselves opt in. Keep an application opt-in as an isolated experiment unless GA guidance and actual compatibility establish it as a stable baseline. |
| Minimum CPU / ReadyToRun | Requires environment check | .NET 11 raises x86/x64 baseline to x86-64-v2 and changes ReadyToRun targets. Azure/GitHub hosted hardware is expected to meet the baseline, but record runner and local CPU architecture; do not infer Windows/ARM validation. [Runtime what's new](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/runtime) |
| Third-party packages | Requires verification | Current stable NuGet listings were checked for the principal packages, but listing a stable version is not proof of net11 asset/dependency compatibility. Validate restore/build and package assets for Aspire.Npgsql integration, MAUI, TUnit, Vogen, Blazor Blueprint, Refit, Microsoft.Extensions.AI, Cloudinary, BenchmarkDotNet, and Playwright before selecting the comparison package set. |
| Container image and Azure hosting | Requires verification | No successful registry tag check or .NET 11 Container Apps deployment was performed. Verify `mcr.microsoft.com/dotnet/aspnet:11.0`, AppHost publish, hard-coded `net10.0` static-assets manifest path, and migration job semantics in an isolated environment. |

### Dependency snapshot

Versions pinned in `Directory.Packages.props` include EF Core 10.0.14, Npgsql 10.0.3, Aspire Npgsql EF integration 13.6.5, Aspire Hosting AppHost/Dotnet/PostgreSQL/Container Apps 17.0.0, TUnit 1.51.0, Vogen 8.0.7, BlazorBlueprint Components 3.10.2, Refit 11.0.1, BenchmarkDotNet 0.15.8, Microsoft.Extensions.AI 10.6.0, CloudinaryDotNet 1.29.1, and Microsoft.Playwright 1.60.0. Aspire Foundry and Keycloak integrations are preview packages. The current `.NET 11` compatibility of those pinned versions is not asserted.

## Opportunity matrix

| Candidate | Actual file/query | Classification | Hypothesis | Metric | Stability | Effort | Risk | Recommendation |
|---|---|---|---|---|---|---|---|---|
| Curation fairness dashboard scaling | `CurationFairnessService.BuildDashboardAsync` / `BuildImpactPreview` | B for unchanged-code runtime comparison; A for hoisting invariant work | The repeated filtering/grouping and allocation-heavy preview may show runtime/JIT/GC differences at increasing attendee counts; code hoisting is a separate .NET 10-fixable treatment | Build duration, allocations, CPU, by fixed N and selected-count | Runtime/JIT changes are stable; code change is a separate arm | Medium | Fairness outputs must remain byte/semantically equivalent; avoid attributing code optimization to runtime | **Shortlist**, first priority; separate baseline runtime arm from optimization |
| Community Passport split query and sequential reads | `CommunityPassportReadModelService.BuildAsync` | B (EF query translation); C (new split-query concurrency behavior); A/D for projection/round-trip work | EF changes may affect SQL/latency; removing overfetch or reducing sequential round trips may help independently | p50/p95, allocations, SQL command count, DB time; concurrent-write correctness | EF 11 behavior is shipped; workload effects unmeasured | Medium | Split-query consistency, personalized data, response equality | **Shortlist**, second priority; use real PostgreSQL |
| Community Journey dashboard data volume | `CommunityJourneyReadModelService.GetDashboardReadModelAsync` | A/D | Loading all rows and aggregating in memory may dominate CPU/memory as data grows; SQL aggregation/pagination is an independent treatment | p95, allocated bytes, peak memory, rows read, DB time at multiple seeded sizes | Framework-independent optimization | Medium/high | Organizer authorization, aggregation semantics, pagination completeness | **Shortlist**, third priority; synthetic data only |
| Curation event/registration overfetch and rebuild | `EventRepository.GetByIdAsync`; `CurationEndpoints`; `RegistrationRepository.GetByEventIdAsync` | A/D | Collection Include cartesian multiplication, duplicate registration load, materializing full entities, and full dashboard rebuild may inflate latency and allocation | Query count, rows/bytes returned, endpoint p95, allocations | Framework-independent | Medium | Changing entity tracking/relationship state can alter decisions; preserve audit semantics | **Shortlist**, fourth priority |
| GroupBy/latest-row and email lookup shapes | `AttendeeProfileRepository.GetPublicSummariesByEmailAsync`; registration history lookup | B hypothesis plus A/D | EF 11 GroupBy translation may change SQL; normalized/case-insensitive matching and indexes may be mismatched | Generated SQL, `EXPLAIN (ANALYZE, BUFFERS)`, DB time, allocations | Stable EF 11; translation and plan unverified | Medium | Email equality semantics and privacy; tests currently don't prove Npgsql behavior | Keep in compatibility/query investigation; promote only after SQL evidence |
| Optional Runtime Async application flag | Selected async request paths | C | May alter async continuation costs; likely not the first candidate for CPU-heavy fairness calculations | End-to-end p95, CPU, allocations, correctness | Isolated optional arm; not the primary control | Low/medium | Feature and dependency compatibility, confounding | Do not include in primary 3-5; isolate as optional experiment |

## Shortlist measurement design

1. Build the shared .NET 10 harness from `main` on `bench/shared-harness` only after approval. Keep the harness PR limited to harness files; baseline report and raw artifacts remain on `eval/dotnet-11`.
2. Seed a disposable real PostgreSQL database deterministically. Use multiple sizes for curation and Journey; do not use EF InMemory for SQL/translation conclusions. Reset and warm each run consistently.
3. Capture generated SQL and command counts via EF logging; capture PostgreSQL plans with `EXPLAIN (ANALYZE, BUFFERS)` on read-only synthetic workload statements. Preserve SQL and plans only after scanning for credentials, local paths and machine-specific data.
4. Record p50/p95/p99, throughput/error rate where relevant, allocations, CPU/memory/GC, SQL command count and DB time. Include workload size, seed, SDK/runtime/provider, database version, hardware, commit SHA, warmup and run count. No metric is measured in this execution.
5. In Execution 3, use contemporaneous alternating Config A runs as the comparison control. The earlier baseline is pre-upgrade reference and harness validation only; it is never a substitute denominator for a missing Config A.

## Approval gate

Please approve or revise the four-candidate shortlist above before Execution 2. Current blockers for a reliable .NET 11 comparison are: no installed .NET 11 SDK in this worktree, unverified Aspire/Npgsql EF provider pairing, package/workload compatibility, the CI SQL Server/PostgreSQL mismatch, and no benchmark harness or baseline measurements. This assessment does not authorize an upgrade, deployment, push, PR, merge, or remote workflow change.
