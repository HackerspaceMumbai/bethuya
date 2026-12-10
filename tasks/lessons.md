# Lessons Learned

Every mistake, unexpected discovery, or incorrect assumption is recorded here to prevent recurrence.

## Format

```
## [YYYY-MM-DD] Short Title
- **What happened:** Description of the issue
- **Root cause:** Why it happened
- **Fix:** What was done to resolve it
- **Prevention:** How to avoid it in future
```

---

## Log

## [2026-11-30] Protect approval from concurrent edits
- **What happened:** An approval response could replace newer timeline edits, or race with publication of the same draft.
- **Prevention:** Lock schedule controls during approval, preserve any already-queued edits, and test delayed responses and publication together.
- Native time inputs can submit seconds even when the API contract requires `HH:mm`; normalize their valid values before building approval blocks and exercise the real browser-to-DTO seam.

## [2026-11-30] Verify co-speaker persistence and actual component APIs
- **What happened:** The old session model and Sessionize import kept only the first presenter. EF scaffolding initially dropped legacy speaker columns without conversion; component documentation also advertised focus APIs absent from the installed Blueprint version.
- **Fix:** Persist the full owned speaker collection, explicitly backfill legacy metadata before dropping columns, refuse lossy downgrades, and validate against the installed components with bUnit and Playwright. Compose Blueprint input fields with external ARIA errors and reuse the preloaded focus-selector helper rather than calling an unavailable component method. Clear unmounted editor references when cancelling edits so discarded invalid values cannot block approval.
- **Prevention:** Inspect migration SQL and execute data-preservation cases on the actual provider. Wait for Blazor hydration markers before browser interactions. Isolated Aspire still uses the backend's explicit 8080 endpoint; use conflict-free, session-owned verification hosts without stopping other checkouts.
- **Import regression:** SQLite exposed that adding pre-keyed agendas/sessions only through tracked navigation properties could be treated as updates to nonexistent rows. Explicitly register newly imported entities as Added; exercise imports against a relational provider, not only an in-memory store.

## [2026-11-29] Verify isolated container prerequisites
- **What happened:** A later isolated Aspire run could not pull PostgreSQL or the container-network image because registry connections from the container runtime were refused. An earlier parallel Release build also failed during Copilot CLI extraction, then passed on retry.
- **Prevention:** Check the active container runtime and registry connectivity before relying on a fresh browser run; retry transient build failures without changing shared tooling.

## [2026-11-29] Avoid concurrent Aspire and test builds
- **What happened:** Starting Aspire while the test suite was running caused its coordinated MSBuild child processes to exit prematurely.
- **Prevention:** Finish build and test commands before starting or restarting an isolated AppHost.

## [2026-11-29] Optional AI failures must not poison shared clients
- **What happened:** Intentional AI-unavailable responses could open a shared circuit breaker, and the backend retried the bundled planner's permanent 503. Retained backend settings could also redirect the bundled planner.
- **Fix:** Exclude marked responses from both retry and breaker predicates, explicitly select the bundled service URL, and test that ordinary 503 responses still retry.
- **Prevention:** Exercise inherited and explicitly registered resilience pipelines together, and test stale consumer settings independently from AppHost configuration.

## [2026-11-29] Separate cloud-off and sample-planner E2E runs
- **What happened:** The cloud-off E2E scenario requires a disabled planner, while the planner-insights scenario requires a working planner. The insights test also raced Blazor hydration and matched multiple constraint labels.
- **Fix:** Run both categories against separate service configurations, reuse the hydrated form setup, and select the specific insight headings.
- **Prevention:** Verify both modes when adding tests with incompatible service settings, and inspect test discovery counts for each filter.

## [2026-11-29] Optional integrations need authoritative disabled configuration
- **What happened:** Skipping optional credential injection still allowed backend/web user secrets to enable Cloudinary or social connections. The hosted planner also produced deterministic agendas under a Foundry label.
- **Fix:** Disabled integrations explicitly clear runtime credentials. Deterministic output requires the separate development sample opt-in; non-sample mode reports unimplemented inference as 503. Graph regressions cover residual credentials.
- **Prevention:** Test both resource composition and runtime availability. Provisioned model references are not proof that the adapter actually invokes inference.

## [2026-11-29] Validate cloud-off failures through actual web clients
- **What happened:** Inherited resilience retried intentional AI-unavailable responses for several seconds even when the typed client disabled unsafe-method retries. A proposed handler-removal API was experimental under this package version.
- **Fix:** Mark typed AI-unavailable responses and post-configure existing retry predicates to leave these responses unhandled. Use stable APIs without warning suppressions; the browser flow verifies prompt actionable feedback and unchanged manual operations.
- **Prevention:** Read backend and web logs together. Wait for Blazor hydration before typing in E2E, collapse the dev-persona overlay before mouse interactions, and use Blueprint value callbacks in bUnit. Check actual selected-test counts rather than assuming pipe-separated TUnit patterns select multiple classes. Use isolated build outputs/single-node builds when running resources lock DLLs; disable stale build-worker reuse for restart verification rather than killing shared processes.

## [2026-11-22] Archive retry provenance after a retired merged branch
- **What happened:** A retained-merged guard based only on branch existence also rejected a newly created branch when its subsequent PR creation failed.
- **Fix:** Record the confirmed preview and exact whole-tree SHA on generated commits; only that matching candidate can retry after older merged history.
- **Prevention:** Cover post-merge PR-creation failure and intervening README or unrelated-file edits; human-edited trees must remain read-only failures.

## [2026-11-22] Preserve launch-profile semantics during Aspire 17 migration
- **What happened:** Aspire 17 marks AddProject obsolete, so the existing warnings-as-errors build failed. Its replacement uses an options callback rather than the old nullable profile argument.
- **Fix:** With explicit user approval, use Microsoft.NET.Sdk plus Aspire.Hosting.AppHost/Dotnet and path-based AddDotnetProject. Translate launchProfileName:null to ExcludeLaunchProfile=true; leave the migration worker's default selection intact.
- **Prevention:** Consult the version-specific migration guide, preserve resource configuration and verify a fresh full build after dependency changes. Do not suppress the obsolete API diagnostics.

## [2026-11-22] Upgrade sanitizer and component-test dependencies together
- **What happened:** HtmlSanitizer 11 required AngleSharp 1.10, which caused bUnit 1.40 wrappers to fail with TypeLoadException. bUnit 2 then exposed synchronous disposal of asynchronous Blueprint services.
- **Fix:** With explicit user approval, migrate to bUnit 2.15.2's documented context, rendering and authorization APIs and asynchronously dispose component-test contexts. Remove the obsolete NU1608 suppression; preserve all test assertions and TUnit.
- **Prevention:** Validate required transitive minimums and the full component suite after security-package upgrades, not just restore or a vulnerability scan.

## [2026-11-22] Preserve archive structure and proposal decisions
- **What happened:** Line-based YAML updates missed quoted keys and alternate provenance indentation, removed community paragraph breaks, and publication reads ignored closed proposals or concurrent reconfirmation.
- **Fix:** Share conservative provenance parsing between merge and adoption, preserve all existing blank lines, inspect closed PR history, and atomically compare the publication identity when saving refresh results.
- **Prevention:** Cover actual archive structures and human decision races with fake-GitHub/SQLite regressions. An initially misplaced helper caused a compiler error during this batch; check method boundaries when inserting extracted helpers.

## [2026-11-22] Preserve archive PR heads instead of forcing target-parented commits
- **What happened:** Regenerating an archive commit from the target tree and force-updating an existing Draft PR head could discard community edits or an intervening concurrent commit.
- **Root cause:** The deterministic branch was treated as disposable machine output, even though humans review and edit it.
- **Fix:** Record generated whole-tree provenance, refuse human-edited or legacy heads, parent updates to the observed PR head and use non-forced ref updates. Check Draft state before preparation and again before ref mutation.
- **Prevention:** Never force-replace human-review branches; preserve their ancestry and let GitHub reject concurrent non-fast-forward updates.

## [2026-11-22] Bind archive retries to the confirmed target snapshot
- **What happened:** A durable archive publication could be retried after target-branch content changed, which would regenerate a different candidate than the organizer approved.
- **Root cause:** The outbox retained the event projection but not the preview token derived from the archive files and their GitHub SHAs; preview reads also addressed the moving branch name.
- **Fix:** Persist the confirmed preview token, read both files from one resolved commit SHA, and fail stale work before writes so organizers can preview and confirm again.
- **Prevention:** Treat a confirmed archive snapshot as part of the durable command; only retry GitHub operations automatically while the target snapshot remains unchanged.

## [2026-10-23] Chapter recommendation CTAs must match inbox contents
- **What happened:** After Track Lead replaced Mentor nominations in Immediate Decisions, "Expand mentorship capacity" still linked to that inbox — organizers had no matching action for adding mentors.
- **Root cause:** Decision-card copy was updated without retargeting chapter recommendation actions that depended on the old decision.
- **Fix:** Point mentorship-capacity CTA at `/programs` (Mentorship Circle), not `#immediate-decisions`.
- **Prevention:** When changing an inbox decision's meaning, grep chapter recommendations/health CTAs that deep-link into that section.

## [2026-10-23] MAUI shell must preload the same critical JS as Web App.razor
- **What happened:** Evidence drawer / guided review worked on Blazor Web but would throw on MAUI Hybrid because `bethuyaEvidenceDrawer` was never defined.
- **Root cause:** `evidenceDrawer.js` was added only to Web `App.razor`; MAUI `wwwroot/index.html` already preloaded other Shared RCL scripts but missed this one.
- **Fix:** Load `_content/Bethuya.Hybrid.Shared/js/evidenceDrawer.js` in MAUI `index.html` alongside the other global scripts.
- **Prevention:** When adding a preloaded InteractiveServer script to Web `App.razor`, mirror it in MAUI `wwwroot/index.html` in the same change.

## [2026-10-23] Leadership decision copy must match journey/signal stages
- **What happened:** Rina’s signal/journey said Mentor → Track Lead while the Immediate Decision still claimed Mentor nominations with Volunteer → Mentor evidence.
- **Root cause:** Signal/journey consistency was fixed without updating the related aggregate decision card.
- **Fix:** Align mentor-pipeline decision title/summary/evidence to Track Lead and assert decision↔journey agreement in tests.
- **Prevention:** When changing a member’s recommended stage, update every Command Center surface that names that transition (signals, journeys, decisions, CTAs).

## [2026-10-21] Community Graph view query must react to LocationChanged
- **What happened:** Insights links with `?view=ledger|topology` only applied on first load; subsequent query-only navigations kept the old tab.
- **Root cause:** `ApplyViewQuery` ran only in `OnInitializedAsync`, which does not re-run when Blazor reuses the page.
- **Fix:** Subscribe to `Navigation.LocationChanged`, re-parse `view`, and restore the default Relationships tab when the query is cleared.
- **Prevention:** For query-driven tabs on a shared `@page`, always handle `LocationChanged` (or `SupplyParameterFromQuery` via the router), never init-only.

## [2026-10-21] Keep leave animations inside the queue, not on Home
- **What happened:** Decision resolve on Home did `StateHasChanged` + `Task.Delay(220)` then rebuilt the list, forcing two full InteractiveServer renders of every V9 section.
- **Root cause:** Leave-transition state lived on the page that also owns Strategic Insight and Growth Journeys.
- **Fix:** ImmediateDecisionsQueue owns leaving IDs and the 220ms delay; Home only removes the decision once. Static sections skip re-render via `ShouldRender` when their parameter references are unchanged.
- **Prevention:** Animate list removals in the list component; never delay on a page that hosts unrelated heavy sections.

## [2026-10-21] Command Center refinement keeps Path Finder and Ledger as peer destinations
- **What happened:** An earlier nav pass nested Participation Ledger under Community Graph framing and let Path Finder disappear into Command Center narrative.
- **Root cause:** Graph route query params (`view=ledger|topology`) were treated as nav hierarchy instead of alternate views of one page; Path Finder was assumed redundant with Growth Journeys on Home.
- **Fix:** Restored separate Insights links (Ledger → Topology → Graph) and a first-class Organizer → Path Finder link to `/opportunities`, without adding new Command Center sections.
- **Prevention:** Treat route query modes as page state, not information architecture; keep Path Finder as its own organizer destination whenever Growth Journeys appear on Home.

## [2026-10-20] Command Center V9 deletes unused V8 modules with the model rewrite
- **What happened:** After replacing `CommunityCommandCenter` fields, leftover Snapshot/Rail/Review/Attention components failed the build with missing type errors.
- **Root cause:** Those modules still referenced removed records (`SnapshotMetric`, `ReviewItem`, etc.) and were no longer composed by `Home.razor`.
- **Fix:** Deleted the unused V8 Command Center components in the same change as the model rewrite.
- **Prevention:** When shrinking a projection contract, grep for the removed type names and remove or rewrite every consumer before building.

## [2026-10-13] Real page routes must displace WorkspacePreview placeholders on merge
- **What happened:** Home crashed every Blazor circuit with `InvalidOperationException: The following routes are ambiguous: 'community-graph'`.
- **Root cause:** Community Graph PR #64 registered `@page "/community-graph"` on `CommunityGraph.razor` while the older Homepage placeholder `WorkspacePreview.razor` still claimed the same route.
- **Fix:** Removed `/community-graph` from `WorkspacePreview` so only `CommunityGraph` owns that path; pointed command-center unit/E2E expectations at the real graph page.
- **Prevention:** When shipping a real page that replaces a `WorkspacePreview` destination, delete that `@page` directive (and its definition case) in the same change, and grep for remaining duplicate `@page` values before merge.

## [2026-10-07] Synchronize hosted-service tests on persisted outcomes
- **What happened:** A hosted-service test used a fixed seven-second delay, which failed under CI scheduling load; waiting only for the external publish call then exposed that persistence was still in progress.
- **Root cause:** The test synchronized on elapsed time and then on an intermediate side effect rather than the complete durable outcome it asserted.
- **Fix:** The test now waits with a bounded cancellation token until both the outbox message is processed and the event archive URL is persisted.
- **Prevention:** For background-service tests, await an observable final state or completion signal; never assume a polling interval plus arbitrary buffer guarantees durable completion.

## [2026-10-07] Guard asynchronous mutations across route changes
- **What happened:** Clearing a stale Passport during navigation hid the old member's actions, but an already-running Champion mutation could still complete later and update or reload the newly selected member's UI.
- **Root cause:** The mutation validated its member before the API await but did not associate the continuation with the member and action generation that initiated it.
- **Fix:** Added member-and-generation checks after mutation awaits, invalidated actions on route loads, cleared member-specific state on member changes, and cancelled superseded Passport reads.
- **Prevention:** For parameter-driven components, bind both reads and writes to a captured identity/generation and reject every post-await state mutation when that context is stale.

## [2026-10-07] Normalize identity inputs before comparison and persistence
- **What happened:** A registration email with surrounding whitespace was accepted but failed the immutable member-link comparison, leaving valid attendance absent from the member's Passport.
- **Root cause:** The endpoint compared the raw submitted email with the normalized provisioned-member email and persisted the raw value.
- **Fix:** Normalize the submitted email once before profile lookup, ownership comparison, and registration persistence, with endpoint regression coverage.
- **Prevention:** Normalize identity-bearing input at the request boundary and reuse that canonical value for every lookup, authorization decision, and stored representation.

## [2026-10-06] TUnit filters belong to Microsoft.Testing.Platform
- **What happened:** A targeted `dotnet test` invocation passed `--filter` after the test-application separator and ran zero tests.
- **Root cause:** This repository uses TUnit on Microsoft.Testing.Platform, whose executable accepts `--treenode-filter` or `--filter-uid`, not the VSTest `--filter` option.
- **Fix:** Ran the small 444-test project suite directly, then completed the full solution build.
- **Prevention:** Use `--treenode-filter`/`--filter-uid` for targeted TUnit runs, or run the bounded project suite when it completes quickly.

## [2026-10-05] Do not remove Blazor-owned DOM nodes in Playwright
- **What happened:** Removing the dev persona toolbar from the DOM before an Opportunity Engine Approve click caused a Blazor circuit `removeChild` failure and left the workflow unchanged.
- **Root cause:** Playwright deleted nodes Blazor still tracked; the next InteractiveServer render tried to detach already-missing children.
- **Fix:** Keep toolbar nodes mounted and neutralize interception with an injected stylesheet (`pointer-events: none`) plus a forced click when needed.
- **Prevention:** Never `remove()` Blazor-rendered elements in E2E setup; prefer CSS overrides or collapsing UI that Blazor itself owns.

## [2026-10-05] Compact card headers need an explicit narrow-width composition
- **What happened:** Readiness status pills overflowed cards when a long title and fixed-width pill shared a 191px card header row.
- **Root cause:** The flex header kept both elements on one line, and the title's intrinsic width left insufficient inline space for the status pill.
- **Fix:** Stacked the status pill beneath the title block, constrained it to the card width, and added a Playwright bounding-box assertion.
- **Prevention:** For dense cards below 240px, design header metadata as a vertical composition or verify every inline badge against the narrowest supported width.

## [2026-10-05] Treat an absent authentication cascade as an explicit state
- **What happened:** The homepage's initial null authentication task matched its null processed-task sentinel, so hosts without an authentication cascade remained on the loading state forever.
- **Root cause:** Reference equality alone could not distinguish “never processed” from “processed an absent cascade.”
- **Fix:** Added an explicit processed-state flag and a bUnit regression test that renders Home without an authentication cascade.
- **Prevention:** When null is a valid input, pair cached-value comparisons with a separate initialization marker rather than using null as both value and sentinel.

## [2026-10-05] Upcoming labels must filter relative activities independently
- **What happened:** A welcome call derived as two days before an upcoming event appeared in the past when the event was only one day away.
- **Root cause:** Selecting a future anchor event did not guarantee every relative activity derived from that event was also future-dated.
- **Fix:** Excluded the welcome call after its date passes and added boundary tests for the final two days before the event.
- **Prevention:** Validate every derived item against the current clock before placing it in an “upcoming” collection.

## [2026-10-05] Invalidate both identity resolution and projection loads
- **What happened:** The homepage cleared data while a replacement authentication state was pending, but an older asynchronous provider call could still complete afterward and commit the previous persona's projection.
- **Root cause:** Authentication-task freshness and projection-load freshness were treated as one lifecycle boundary even though each has its own await and race window.
- **Fix:** Added cancellation and generation checks around projection loads, captured the audience locally, and added overlapping authentication/provider regression coverage.
- **Prevention:** Any claims-driven UI that awaits downstream data must invalidate both the authentication await and every data await before allowing results to mutate rendered state.

## [2026-10-02] Explicit auth cascades still need authorization services in bUnit
- **What happened:** A bUnit test supplied a custom cascading `Task<AuthenticationState>` but rendering `AuthorizeView` failed because authorization policy services were absent.
- **Root cause:** The cascading authentication state replaces only the state value; `AuthorizeView` still resolves `IAuthorizationPolicyProvider` and related services from dependency injection.
- **Fix:** Registered bUnit's test authorization services before supplying the custom pending authentication-state cascade.
- **Prevention:** Call `AddTestAuthorization()` whenever a rendered component tree contains `AuthorizeView`, even when the test controls `AuthenticationState` through an explicit cascade.

## [2026-10-01] Use one callback for mixed asynchronous substitute responses
- **What happened:** A NSubstitute setup mixed a concrete task with callback delegates in the sequential `Returns` overload and failed to compile.
- **Root cause:** That overload inferred concrete `Task<T>` values and could not accept delegate-shaped entries.
- **Fix:** Used one callback with an invocation counter to choose each asynchronous response.
- **Prevention:** When sequential substitute responses need different asynchronous behavior, use a single callback that returns the appropriate `Task<T>` per invocation.

## [2026-10-01] Use Microsoft Testing Platform filters for TUnit projects
- **What happened:** A focused `dotnet test` invocation used the VSTest `--filter` option, which the repository's Microsoft Testing Platform/TUnit runner rejected.
- **Root cause:** The test project runs as a Microsoft Testing Platform executable and supports `--filter-uid` or `--treenode-filter`, not the legacy VSTest filter syntax.
- **Fix:** Ran the complete TUnit project, which passed all 439 tests.
- **Prevention:** Use the test application's advertised Microsoft Testing Platform options for focused TUnit runs; do not assume VSTest `--filter` is available.

## [2026-10-01] Prefer provider migration APIs over executing generated SQL directly
- **What happened:** The history-table bootstrap executed `GetCreateIfNotExistsScript()` through `ExecuteSqlRawAsync`, which was idempotent sequentially but bypassed provider handling for concurrent creation races.
- **Root cause:** Generated SQL captures database syntax but not all provider-specific exception handling around that operation.
- **Fix:** Call `IHistoryRepository.CreateIfNotExistsAsync` so the active provider owns both the SQL and its concurrency behavior.
- **Prevention:** When EF exposes an operation method alongside a generated-script method, prefer the operation method unless the script must be composed into a larger transaction.

## [2026-10-01] Full solution builds require all Aspire project resources to release assemblies
- **What happened:** A full solution build still encountered a locked `ServiceDefaults.dll` after the `backend` and `web` resources were stopped.
- **Root cause:** The independently hosted `planner-hosted` project also references `ServiceDefaults` and remained alive while the broader solution build tried to replace its output.
- **Fix:** Allowed the orphaned hosted-agent process to exit, then reran the clean solution build and full TUnit suite before restarting Aspire.
- **Prevention:** Prefer resource-specific rebuilds during development; before a full solution build, stop every running Aspire project resource that consumes shared assemblies, not only the projects directly changed.

## [2026-09-29] Compositional select values may display enum keys instead of item labels
- **What happened:** The import-kind combobox rendered the bound internal value (`Registration`) instead of its longer organizer-facing option text.
- **Root cause:** The compositional `BbSelectItem` children register their display text when the popover opens, so a closed, already-selected field cannot always resolve the option label on initial render.
- **Fix:** Provide an explicit `DisplayTextSelector` for import kinds, matching the existing event selector's lookup pattern, and assert the friendly label in the bUnit render test.
- **Prevention:** For preselected `BbFormFieldSelect` values, verify the closed field's accessible/display text in bUnit and provide a `DisplayTextSelector` when child options do not resolve before the popover opens.

## [2026-09-21] Persisting an archive path requires a data backfill
- **What happened:** The initial stable archive-path migration added a nullable column but did not preserve locations already published to GitHub.
- **Root cause:** Runtime initialization only protects future projections; it cannot recover the prior canonical location once mutable event metadata changes.
- **Fix:** The migration derives existing paths from `GitHubFolderUrl` when available, then backfills deterministic legacy-style paths for remaining events.
- **Prevention:** Whenever a mutable, derived value becomes persisted identity, add a data backfill for existing rows and review its compatibility with the previous derivation.

## [2026-09-21] Validate review state against current code
- **What happened:** A prior CodeRabbit review retained a `CHANGES_REQUESTED` verdict even after its inline threads were resolved, and several low-risk maintainability findings were still valid in the current branch.
- **Root cause:** Review verdicts and inline-thread state are separate GitHub records, while the original implementation still used raw outbox identifiers and undocumented public members.
- **Fix:** Added Vogen identifiers and EF conversions, documented the outbox model and DbSet, and converted the archive migration to a file-scoped namespace; verified the solution build and all 334 unit tests.
- **Prevention:** Re-check both live review threads and review records, and validate the current checkout before treating a stale review verdict as code-complete.

## [2026-09-13] Outbox leases must be claimed and released durably
- **What happened:** The first archive outbox worker draft selected a row and saved its lease in a separate step, and failures left the lease and retry schedule unchanged.
- **Root cause:** A read-then-update lease is not safe when multiple worker instances run, and logging an exception without persisting retry state loses operational recovery information.
- **Fix:** The worker now claims rows inside a serializable transaction, persists attempt counts, and records exponential backoff, cleared leases, and bounded error text after failures.
- **Prevention:** Treat outbox claiming and failure state as durable state transitions; review scale-out and crash recovery explicitly before relying on a background worker.

## [2026-08-04] Blazor Server persona-switch links must force a real navigation, not an in-app `<a href>` intercepted by enhanced navigation
- **What happened:** `DevPersonaToolbar`'s persona links were originally plain `<a href="/dev/persona/{key}?returnUrl=...">` elements. In the real running app (Blazor Web App with `@rendermode InteractiveServer`), clicking them was intercepted by Blazor's client-side "enhanced navigation" instead of causing a genuine full-page HTTP request. The `GET /dev/persona/{key}` endpoint (and its `Set-Cookie` + redirect) never actually executed on the server for that click, so the persona never switched, and the existing SignalR circuit's cached `AuthenticationState` was never re-evaluated.
- **Root cause:** Blazor Web Apps intercept same-origin anchor clicks by default to route them through the existing circuit for a faster perceived navigation, unless the request targets a genuinely different origin/scheme or `forceLoad` is explicitly requested. A plain `<a href>` gives Blazor no signal that this particular navigation must bypass the circuit and hit the server fresh — which is required here because the Layer 2 cookie-setting endpoint's response can only take effect via a full page load (the SSR-rendered identity is derived once per circuit).
- **Fix:** Replaced the `<a href>` elements with native `<button type="button">` elements wired to a `SelectPersona(DevelopmentPersona persona)` handler that calls `Navigation.NavigateTo(url, forceLoad: true)`. This matches the repo's own established pattern in `SocialProfileConnections.razor`. Verified end-to-end via Playwright: the browser console log shows exactly one additional `_blazor` WebSocket circuit connection per persona switch (a genuine new page load), and the SSR-rendered `active-persona`/`active-persona-role` correctly reflect the new persona both immediately after the switch and after an explicit hard reload.
- **Prevention:** Any interactive element in a Blazor Server/Web-App component that must trigger a server-side side effect requiring a fresh circuit (auth cookie changes, session resets, anything the current circuit's cached state must not silently absorb) should use `NavigationManager.NavigateTo(url, forceLoad: true)` from a button/handler, never a bare `<a href>`. Confirm the fix isn't a stale-build artifact by rebuilding the target project **and** restarting the Aspire resource together before re-testing — a stale build or a not-yet-restarted resource produced misleading "still broken" results twice during this investigation.

## [2026-08-04] bUnit's `FakeNavigationManager` does not throw `NavigationException` for `forceLoad: true`; assert on `.Uri` instead
- **What happened:** A bUnit test asserting the persona-switch button triggers a forced navigation initially expected `Assert.Throws<NavigationException>(...)`, following the documented behavior of the real `NavigationManager.NavigateTo(url, forceLoad: true)` (which throws `NavigationException` when there is no host to actually perform the browser navigation, e.g., outside a real browser). In bUnit 1.40.0, this exception was never thrown; the test failed because no exception occurred.
- **Root cause:** bUnit's `FakeNavigationManager` — used automatically for any component under test via `TestContext` — does not replicate the real `NavigationManager`'s `NavigationException`-throwing behavior for `forceLoad: true`. Instead, it silently accepts the navigation and updates its own `.Uri` property in-memory, identical to a non-forceLoad navigation. This is a divergence between the fake test double and the real ASP.NET Core Blazor `NavigationManager`, not a bug in the component under test. (Confirmed the real property is `Location`, not `Uri`, via reflection against the shared-framework `Microsoft.AspNetCore.Components.dll` — but this became moot once it was clear bUnit never throws it here.)
- **Fix:** Rewrote the test to resolve `ctx.Services.GetRequiredService<FakeNavigationManager>()`, click the persona button, and assert the expected target URL appears in `navigationManager.Uri` — verifying intent (the component requested the right forceLoad navigation) without depending on bUnit's incomplete fidelity to the exception-throwing real implementation.
- **Prevention:** When testing `NavigateTo(..., forceLoad: true)` calls in bUnit, do not assume `NavigationException` will be thrown — check `FakeNavigationManager`'s actual behavior for the bUnit version in use first, and prefer asserting on the resulting `.Uri`/`.History` state, which is stable across bUnit versions.

## [2026-08-04] Top-level `[Authorize]`-decorated Blazor Server pages return a bare HTTP 403 on denial, not a client-rendered "not authorized" page
- **What happened:** The Layer 3 E2E test initially assumed that navigating to an organizer/curator-gated page (`/curation/{eventId}`, `@attribute [Authorize(Policy = RequireOrganizerOrCurator)]`) as an unauthorized persona (Farah, Attendee-only) would return an HTTP 200 page containing Blazor's client-rendered `<AuthorizeRouteView><NotAuthorized>` fallback text ("You are not authorized to view this page.", as defined in `Routes.razor`). Direct HTTP probing (`Invoke-WebRequest` with a manually attached persona cookie) and the Playwright E2E run both showed the server instead returns a genuine, empty-bodied **HTTP 403 Forbidden**.
- **Root cause:** `CurationView.razor` is mapped as a top-level routable component via `app.MapRazorComponents<App>().AddInteractiveServerRenderMode()` (no `.RequireAuthorization()` chained). Because the page component itself carries `@attribute [Authorize(Policy = ...)]`, Blazor's endpoint-to-component mapping surfaces that attribute as ASP.NET Core endpoint metadata. On a genuine full-page navigation (not Blazor's in-circuit enhanced navigation), `UseAuthorization()` middleware evaluates that metadata *before* the Razor Components pipeline ever runs, and on policy failure invokes the current authentication scheme's `ForbidAsync`. The repo's custom `DevelopmentAuthenticationHandler` doesn't override forbid behavior, so the default `AuthenticationHandler<TOptions>.HandleForbiddenAsync` just sets a bare 403 status with no body — this happens at the ASP.NET Core middleware tier, entirely bypassing Blazor's own `AuthorizeRouteView`/`<NotAuthorized>` client-rendered fallback, which only ever gets a chance to run for in-circuit (non-full-reload) navigations.
- **Fix:** This is the app's genuine, pre-existing, by-design behavior for `[Authorize]`-decorated top-level Blazor Server pages (not a regression introduced by Layer 3, and not something Layer 3 should "fix" — changing it would require chaining `.RequireAuthorization()` differently or adding a custom `IAuthorizationMiddlewareResultHandler`, both out of Layer 3's scope). The E2E test (`DevPersonaAuthorizationFlowTests.cs`) was corrected to assert `GotoWithBudgetAsync(...)`'s returned `IResponse.Status == 403` for Farah and `== 200` for Vikram, rather than asserting on rendered page text — this still fully proves the "organizer-gated UI/API outcome is denied" requirement, just via the mechanism the app actually uses.
- **Prevention:** When writing E2E assertions against Blazor Server pages decorated with a top-level `[Authorize(Policy = ...)]` attribute, verify the actual HTTP-level denial behavior (via a direct `Invoke-WebRequest`/curl probe with the relevant auth cookie/header) before writing text-based UI assertions — a full-page navigation to such a route can be denied entirely at the ASP.NET Core middleware tier, never reaching Blazor's client-rendered `<NotAuthorized>` fallback, even though that fallback exists and is correctly wired for in-circuit navigation denials.

## [2026-08-04] DI-composition gating verified in bUnit; AuthorizeView cascades correctly from a sibling root island
- **What happened:** Layer 3 (`DevPersonaToolbar`) gates visibility via a DI marker
  (`IDevPersonaToolbarFeature`, registered only when `Provider == None && IsDevelopment()`)
  rather than relying solely on cosmetic `@if`. There were two open risks going into bUnit
  testing: (1) whether `<AuthorizeView>` would correctly resolve `AuthenticationState` when the
  component is mounted as its own top-level root in `App.razor` (a sibling to `<Routes>`, not
  nested inside it), and (2) whether the Blazor Blueprint components used (`BbCard`,
  `BbCardHeader`, `BbCardTitle`, `BbCardDescription`, `BbCardContent`, `BbSeparator`, `BbButton`)
  would accept the parameters used, since BB components throw at runtime (not compile time) on
  unknown parameters.
- **Root cause / verification:** Both were empirically resolved by `DevPersonaToolbarRenderTests.cs`
  (TUnit + bUnit): `ctx.AddTestAuthorization().SetAuthorized(name).SetRoles([...]).SetClaims(new
  Claim("name", ...), new Claim("email", ...), new Claim("sub", ...))` correctly flows into
  `<AuthorizeView><Authorized>` even for a component rendered standalone via
  `ctx.RenderComponent<DevPersonaToolbar>()` (not nested under `<Routes>`) — bUnit's
  `TestAuthorizationContext` cascades `AuthenticationState` globally through the DI-registered
  `AuthenticationStateProvider`, not through component nesting. All 5 tests rendered the full BB
  card markup (default `_isExpanded = true`) without exception, confirming the parameter names
  inferred from DLL string-search + existing `.razor` usage patterns were correct.
- **Fix:** No code changes were needed — the original design (plain `<AuthorizeView>`, no
  `IBethuyaAuthStateProvider` indirection) was correct. This also matches the existing
  `LoginDisplay.razor` precedent, which lives in the *shared* RCL and also uses `<AuthorizeView>`
  directly, despite Trinity's charter listing `IBethuyaAuthStateProvider` as a "Hybrid safety"
  constraint — that constraint applies to Hybrid-specific storage/offline concerns, not to reading
  the ambient `AuthenticationState`, which is standard Blazor and host-agnostic.
- **Prevention:** For any future Web-only or shared-RCL component that needs to display the
  authenticated identity, prefer plain `<AuthorizeView>` (matches established precedent) and
  verify DI-composition gates + BB component parameter safety together in one bUnit test file: a
  "feature registered" happy-path test (exercises the full BB markup) and a "feature not
  registered" negative test (asserts empty markup), using `ctx.Services.AddSingleton<TMarker,
  TImpl>()` presence/absence as the switch.

## [2026-08-04] Development auth handlers should consume typed options, not raw configuration on every request
- **What happened:** The Layer 2 developer persona handler originally called `IConfiguration.GetValue<string>("Authentication:Provider")` inside `HandleAuthenticateAsync()` for every authenticated request, then did a case-insensitive `"None"` comparison to decide whether persona switching was active.
- **Root cause:** The auth extension methods already bound `BethuyaAuthOptions` into a throwaway local instance for startup branching, but they did not also register the same section with `Services.Configure<BethuyaAuthOptions>(...)`, so the handler fell back to raw configuration reads instead of DI-provided typed options.
- **Fix:** Registered `BethuyaAuthOptions` in both `AddBethuyaWebAuthentication` and `AddBethuyaApiAuthentication`, then switched `DevelopmentAuthenticationHandler` to `IOptionsMonitor<BethuyaAuthOptions>` and a direct enum comparison against `AuthProviderType.None`.
- **Prevention:** Any ASP.NET Core handler, middleware, or other per-request component that depends on app configuration should consume typed options via `IOptionsMonitor<T>` (or `IOptions<T>` where reload is irrelevant) and avoid reparsing configuration strings on the request path when the same section is already bound at startup.

## [2026-08-04] Bethuya.IntegrationTests requires Docker and is not wired into CI today
- **What happened:** While adding `DevelopmentAuthenticationFlowTests.cs` (Developer Testing
  Harness Layer 1), the new integration test built successfully but could not be executed in
  this sandboxed session because `docker info` failed (`dockerDesktopLinuxEngine` pipe not
  found) — Aspire's `DistributedApplicationTestingBuilder` needs a container runtime for the
  Postgres resource referenced by `BethuyaAppFixture`.
- **Root cause:** `Bethuya.IntegrationTests` depends on real containers (Postgres via Aspire)
  and is not currently invoked anywhere in `.github/workflows/ci.yml` — only
  `Hackmum.Bethuya.Tests` (unit) and `Hackmum.Bethuya.E2E` (Playwright) are run in CI today.
  This is a pre-existing gap, not something introduced by this layer.
- **Fix:** None required for this layer — documented the limitation in the PR evidence instead
  of silently claiming the integration test was verified. The new test file was validated by
  `dotnet build` only in this environment; a reviewer with Docker/Aspire available (or CI, once
  wired up) should execute it before relying on it as a merge gate.
- **Prevention:** When adding to `tests/Bethuya.IntegrationTests`, explicitly note in the PR
  whether the test was actually executed (requires Docker) or only built, so reviewers don't
  assume container-backed integration coverage ran when it didn't.

## [2026-08-04] Mandatory code-review agent caught two documentation/test accuracy defects
- **What happened:** The mandatory `code-review` agent run against the staged Layer 1 diff
  found two real issues before the PR was opened: (1) `docs/development-authentication.md`
  originally claimed `Decision.DecidedBy` is "not derived from ICurrentUserService or the
  authenticated ClaimsPrincipal" at all live call sites — false for 3 of 4 named call sites
  (`CurationEndpoints`, `MentorshipEndpoints`/`MentorshipService`,
  `CommunityPassportEndpoints`/`CommunityRecommendationService` all derive it from claims via
  `user.FindFirst(...)` / `GetSubject()`); only the unused `ApprovalWorkflow.CreateDecision`
  method takes an arbitrary string, and it has no callers in `src/` today. (2) The original
  `Backend_ProfileCompletionStatus_ResolvesSameIdentity_...` integration test asserted
  byte-identical responses for a bogus-token vs. no-credentials client, but
  `/api/profile/completion-status` returns the identical "no profile" default for *any*
  profile-less userId — so the assertion would have passed even if the Backend read identity
  from the client-supplied token, as long as that different identity also lacked a profile row.
- **Root cause:** (1) Was written from a partial memory of the audit-trail code without
  re-verifying every named call site against current source. (2) Relied on response-shape
  equality as a proxy for identity-resolution equality without checking whether the endpoint's
  "not found" default response is identity-independent.
- **Fix:** Corrected the doc's "Audit / Decision record path" section to state precisely which
  call sites derive `DecidedBy` from claims and narrowed the real gap to
  `ApprovalWorkflow.CreateDecision` (dead code) and `ApprovalEndpoints` lacking
  `RequireAuthorization()`. Rewrote the integration test as
  `Backend_ProfileWrite_ResolvesSameIdentity_RegardlessOfClientSuppliedCredentials`: one client
  (bogus token) writes a uniquely-marked `AttendeeProfile` via `POST /api/profile`, and a second
  client (no credentials) reads it back via `GET /api/profile` — this is only possible if both
  requests resolved to the identical backend-authenticated principal, making the test
  genuinely falsifiable.
- **Prevention:** For characterization docs, re-grep every named call site at doc-review time
  rather than trusting an earlier investigation pass. For "same identity" integration tests,
  prefer a write-then-cross-read assertion over a "responses look the same" assertion whenever
  the endpoint has an identity-independent default/empty state.

## [2026-08-01] data-test must go on a wrapping HTML element, never directly on a BB component
- **What happened:** `CommunityPassport.razor` passed `data-test="passport-visibility-select"` directly on `<BbFormFieldSelect>`, causing an `InvalidOperationException` at runtime: *"does not have a property matching the name 'data-test'"*.
- **Root cause:** Blazor Blueprint form-field wrappers (`BbFormFieldSelect`, `BbFormFieldInput`, `BbFormSection`) are Blazor components that do **not** declare `[Parameter(CaptureUnmatchedValues = true)]`. They reject any attribute not declared as a `[Parameter]`, including HTML attributes like `data-test`. Native HTML elements and some BB leaf components (e.g. `BbBadge`) do forward unknown attributes, but BB form-field wrappers never do.
- **Fix:** Moved `data-test` to a wrapping `<div>` around each affected BB component; added a bUnit render test (`CommunityPassportRenderTests`) that exercises the page and finds each `[data-test='...']` selector — this catches the error at test time, not runtime.
- **Prevention:**
  - **Rule:** `data-test` on native HTML elements (`<div>`, `<input>`, `<button>`) — always OK. On BB components — always wrap in a `<div data-test="...">` and place the BB component inside.
  - **Test gate:** Every new Blazor page that contains BB form-field components must have a bUnit render test. Simply calling `ctx.RenderComponent<MyPage>()` will throw if any unknown parameter is passed to a BB component, catching the bug before it reaches the running app.
  - **Quick check before committing:** `grep -rn '<Bb[A-Za-z]\+[^>]*data-test' src/ --include="*.razor"` — any match is a bug.

## [2026-07-31] Scope/permissions claims are often tokenized, not exact-match strings
- **What happened:** The first connector-ingestion policy check used exact-value claim matching (`scope == "connector.ingest"`), which would reject common OAuth tokens where scope values are space-delimited.
- **Root cause:** We reused a simple `HasClaim(type, value)` pattern without accounting for tokenized claim semantics.
- **Fix:** Switched to token-aware scope/permissions parsing and added endpoint authorization coverage for multi-scope claims.
- **Prevention:** For OAuth-style claims (`scope`, `permissions`), always parse token lists instead of relying on exact claim-value equality.

## [2026-07-31] TUnit CLI filtering differs from VSTest conventions
- **What happened:** A targeted test run failed before execution because `dotnet test --filter ...` was passed to the TUnit runner.
- **Root cause:** This repository uses TUnit on Microsoft.Testing.Platform, where `--filter` is not a supported option.
- **Fix:** Switched to a normal `dotnet test` invocation for the suite and fixed failures found there.
- **Prevention:** For TUnit projects, use supported filters such as `--treenode-filter` (or run the suite directly) instead of VSTest-style `--filter`.

## [2026-07-25] Redirect-only OAuth error handling hides operational root cause
- **What happened:** Social OAuth failures on `/registration/social` showed a user-visible error state, but Aspire logs/traces often lacked actionable server-side context for why the callback failed.
- **Root cause:** The auth flow mapped failures to query-string error codes and redirected immediately without emitting structured telemetry at each failure seam; the UI also had broad catches with no logging.
- **Fix:** Added structured server telemetry (log fields + trace tags/events) in social auth start/remote-failure/complete paths and added exception logging in the social onboarding page while keeping end-user messages generic.
- **Prevention:** Any redirect-based auth/error path must log a sanitized failure envelope before redirecting, and UI exception catches in critical onboarding flows must log context instead of swallowing faults.

## [2026-07-23] Aspire-generated Postgres password must be pinned across azd provision and deploy
- **What happened:** Azure deployment hit `password authentication failed for user "postgres"` even though the AppHost passed the same generated `postgres-password` parameter to the Postgres container, backend, and migration job.
- **Root cause:** The GitHub Actions workflow ran `azd provision --no-prompt` and `azd deploy --no-prompt` without explicitly supplying `Parameters__postgres_password`, so Aspire/azd could resolve different generated secret values between the two steps and across later runs. Once the Postgres image initializes its data directory, changing `POSTGRES_PASSWORD` in later deployments does not update the stored database role password.
- **Fix:** Thread a stable `Parameters__postgres_password` value through every provision/deploy invocation and document the one-time requirement to either reset the existing database volume or manually align the database user's password with the configured secret.
- **Prevention:** Any Aspire parameter that backs stateful container initialization must be pinned explicitly in azd environments and CI env vars; never rely on generated defaults across separate hosted deployment steps.

## [2026-07-22] Aspire model resource names cannot contain consecutive hyphens (Key Vault secret names can)
- **What happened:** The first bridge helper derived internal Aspire resource names directly from canonical Key Vault secret names (for example, `kv-cloudinary--cloudname`) and `aspire deploy --publisher manifest` failed before deployment.
- **Root cause:** Aspire model resource names reject consecutive hyphens; Key Vault secret names do allow them. These are distinct naming systems with different constraints.
- **Fix:** Switched to `AddSecret(name, secretName, parameter)` with sanitized internal resource names (`kv-cloudinary-cloudname` style) while keeping canonical external secret names (`Cloudinary--CloudName`) for Key Vault and startup validation.
- **Prevention:** For canonical `--` Key Vault secret names, always separate **resource identity** from **secretName** and normalize internal resource names to Aspire model constraints.

## [2026-07-20] Aspire parameter secret metadata can conflict with this ACA publish path
- **What happened:** The pre-commit review flagged the restored Cloudinary AppHost secret parameters as a likely Azure Container Apps publish risk and noted that explicit empty defaults were missing for optional local startup.
- **Root cause:** We overgeneralized the repo's ACA boolean-environment-value issue to AppHost parameter metadata. The actual risk was different: hosted `Cloudinary__*` environment variables would bypass Key Vault by placing credentials directly in the container app definition.
- **Fix:** Restored `secret: true` on the Cloudinary credential parameters, kept explicit empty local defaults in `AppHost/AppHost/appsettings.json`, and scoped the `Cloudinary__*` environment variables to local development only so hosted deployments rely on Key Vault.
- **Prevention:** Keep `secret: true` on credential parameters, distinguish parameter metadata from literal environment values when reasoning about ACA serialization bugs, and avoid publishing plaintext secret env vars when the hosted app already reads the same values from Key Vault.

## [2026-07-20] AppHost source drift can hide missing parameter wiring
- **What happened:** Cover upload failed with `Cloudinary image uploads are not configured.` even though the repo still contained a committed Aspire manifest and prior task history showing Cloudinary parameters.
- **Root cause:** The live `AppHost/AppHost/AppHost.cs` source had lost the Cloudinary `AddParameter(...)` and `.WithEnvironment(...)` wiring, while generated artifacts and notes still reflected the older configuration.
- **Fix:** Restored the AppHost parameter declarations, reattached the values to the consuming resources, and aligned publish-mode Key Vault seeding with the existing Cloudinary secret contract.
- **Prevention:** When debugging AppHost regressions, trust the current AppHost source over committed generated artifacts, and compare source, manifest, and runtime secret contract together before assuming configuration still exists.

## [2026-07-19] Refit unsafe POSTs need explicit resilience policy review
- **What happened:** Cover image upload stayed in `Uploading...` because the shared Refit event API client retried `POST /api/images/direct-upload/session` multiple times on a known `503` Cloudinary-unavailable response before surfacing the error to the UI.
- **Root cause:** Image upload endpoints shared the broad `IEventApi` Refit client and its standard resilience handler. The upload-session request is an unsafe, user-visible POST where retrying configuration errors adds latency and noisy logs instead of improving reliability.
- **Fix:** Split image upload endpoints into a dedicated `IImageUploadApi` client without the standard retry pipeline, preserving prompt ProblemDetails handling for upload failures.
- **Prevention:** Audit every Refit typed client and endpoint method by HTTP method/idempotency. Keep safe idempotent reads on retrying clients, and move unsafe or user-interactive POSTs to non-retrying clients or method-aware resilience policies.

## [2026-06-30] Central Azure SDK pins must match highest transitive floor
- **What happened:** Adding explicit central versions for `Azure.Identity` and `Azure.Security.KeyVault.Secrets` initially broke restore with NU1109 downgrades across AppHost, backend, and tests.
- **Root cause:** Existing transitive dependencies (for example, Aspire hosting packages and Microsoft.Identity.Web) required newer minimum versions than the manually pinned values.
- **Fix:** Raised central versions to satisfy the highest transitive requirement (`Azure.Identity` 1.21.0 and `Azure.Security.KeyVault.Secrets` 4.11.0) before rebuilding.
- **Prevention:** When adding centrally pinned Azure SDK packages, inspect restore output for the maximum required transitive floor and pin at or above that floor in one change.

## [2026-06-28] ACA Postgres missing "Events" table — EnsureCreated is a no-op on existing DBs
- **What happened:** After deploying to ACA, `GET /events` returned 500. Backend logs showed `42P01: relation "Events" does not exist`. Migration-service had run but used `EnsureCreatedAsync` — which is a no-op if the database already exists (even if tables are missing). The Postgres DB existed from a prior environment but had no tables.
- **Root cause:** The project never had formal EF Core migrations. Schema was always bootstrapped ad-hoc via `aspire exec`. `EnsureCreated` cannot repair a partially-initialized DB.
- **Fix:** (1) Added `IDesignTimeDbContextFactory<BethuyaDbContext>` in Infrastructure. (2) Ran `dotnet ef migrations add InitialCreate` to create the first migration covering all 15 entities. (3) Switched `MigrationWorker` to `MigrateAsync()` — idempotent, works on both new and existing DBs. (4) Switched backend startup to also call `MigrateAsync()` inside `CreateExecutionStrategy` for resilience.
- **Prevention:** Always use `MigrateAsync()` in production, not `EnsureCreated`. When adding new entities, run `dotnet ef migrations add <name> --project src/Hackmum.Bethuya.Infrastructure --startup-project src/Bethuya.MigrationService`. The `MigrationsAssembly` is pinned to the Infrastructure assembly so migrations live there, separate from the host.


<!-- Lessons are appended here as they are discovered -->

## [2026-08-04] TUnit does NOT accept a message parameter on IsTrue/IsFalse

- **What happened:** `await Assert.That(condition).IsTrue("message string")` compiled fine with xUnit-style mental model but caused a build error (`CS1503: Argument type string is not assignable to...`) at CI time because TUnit's fluent assertion chain does not support a message parameter on `.IsTrue()`.
- **Root cause:** TUnit's `AssertionBuilder` uses a fluent chain (`Assert.That(value).IsTrue()`) that does not have an overload accepting a failure message — unlike NUnit's `Assert.That(condition, Is.True, "message")` or xUnit's `Assert.True(condition, "message")`.
- **Fix:** Removed the string argument from the `.IsTrue()` call. If context is needed for a failing assertion, restructure the loop to track failing values and assert on the collected list, or add a comment above the assertion explaining the expected invariant.
- **Prevention:** For TUnit, never pass a message to `.IsTrue()`, `.IsFalse()`, `.IsEqualTo()`, etc. — the fluent chain has no message overload. Context belongs in the test method name or a leading comment, not in the assertion call itself.

## [2026-08-04] [Description] attribute unavailable in TUnit test projects by default

- **What happened:** Added `[Description("...")]` attributes to TUnit test methods, expecting xUnit-style annotation support. Build failed with `CS0246: The type or namespace name 'Description' could not be found`.
- **Root cause:** TUnit test projects do not automatically include `System.ComponentModel`. `[Description]` is not a TUnit test attribute; it is `System.ComponentModel.DescriptionAttribute` and is not referenced in the TUnit NuGet package's implicit usings.
- **Fix:** Removed all `[Description]` attributes via PowerShell batch replacement. For documenting test intent, use the method name (descriptive, gerund form) or XML summary comments.
- **Prevention:** TUnit test methods support `[Test]`, `[TestCase]`, `[Arguments]`, `[Category]`, `[Skip]` etc. Do not use `[Description]` — it requires a separate `using` and adds no runtime value over a well-named method.

## [2026-08-04] CA1848/CA1873 require LoggerMessage.Define when TreatWarningsAsErrors is on

- **What happened:** `DevelopmentAuthenticationHandler.cs` initially used `Logger.LogInformation("template {Arg1}", value)` interpolation-style calls. With `TreatWarningsAsErrors=true`, these triggered CA1848 (`LoggerMessage.Define` recommended) and CA1873 (logger message delegate) as errors.
- **Root cause:** `AnalysisLevel=latest-Recommended` activates CA1848 and CA1873 which treat interpolated/`params`-based logging as warnings (treated as errors here) because they allocate for every log call even when the log level is disabled.
- **Fix:** Replaced with `static readonly` `LoggerMessage.Define<T1, T2>` delegates (two delegates: `s_personaResolved` EventId 3100 and `s_personaUnknown` EventId 3101). Called via `s_personaResolved(Logger, personaKey, sub, null)`.
- **Prevention:** For any `AuthenticationHandler` or hot-path service, always use `LoggerMessage.Define` delegates. The compiler/analyzer will enforce this via CA1848 under `AnalysisLevel=latest-Recommended`. Check for CA1848/CA1873 warnings as a pre-commit step on any new logging code.

## [2026-08-04] TUnit treenode-filter syntax requires exact namespace-qualified class path

- **What happened:** `dotnet test -- --treenode-filter "*/DevelopmentPersonaSwitchingTests/*"` returned zero tests, even though `--list-tests` showed 19 tests from that class. Several variations all returned zero.
- **Root cause:** TUnit's treenode-filter format expects the assembly-specific path. The assembly name and namespace must be included. The working form appears to be `--list-tests` to discover names then run the full suite rather than a targeted treenode filter.
- **Fix:** For verifying new tests, use `dotnet test --list-tests 2>&1 | Select-String "TestName"` to confirm discovery, then run the full suite `dotnet test` to validate all tests pass. Targeted by-class filtering is not reliably supported by the simple `--treenode-filter` pattern documented for TUnit 0.x.
- **Prevention:** For TUnit test projects, prefer full-suite runs for pre-commit verification rather than targeted treenode filters. If you need to isolate a subset, use `--treenode-filter "/AssemblyName/Namespace.ClassName/*"` (exact path) or just run the full suite and check the summary.



## [2026-06-09] EF filtered index SQL is provider-specific

- **What happened:** Postgres schema creation failed with `42601: syntax error at or near "["` during `EnsureCreatedAsync`.
- **Root cause:** `EventConfiguration` kept a SQL Server filtered-index predicate, `[Hashtag] IS NOT NULL`; EF stores filter SQL as raw provider SQL and Npgsql emitted the bracketed predicate unchanged.
- **Fix:** Changed the filter to Postgres-compatible quoted identifier SQL: `"Hashtag" IS NOT NULL`.
- **Prevention:** When switching EF providers, search model configuration for raw SQL APIs such as `HasFilter`, `HasDefaultValueSql`, `HasComputedColumnSql`, and `HasColumnType`; build can pass even when provider-specific DDL fails at runtime.

## [2026-06-09] Isolated output does not avoid obj file locks

- **What happened:** A direct AppHost build with an isolated `BaseOutputPath` still failed because the Blazor shared project could not write its normal `obj/Debug/net10.0` assembly while another process held it.
- **Root cause:** `BaseOutputPath` moves final build outputs, but intermediate compiler outputs still use the project's `obj` directory unless `BaseIntermediateOutputPath` is also isolated or the running app/IDE lock is cleared.
- **Fix:** Verified the affected backend, migration service, and integration-test build through isolated outputs; treated the direct AppHost build as blocked by an existing local process lock.
- **Prevention:** When validating while Aspire or Visual Studio is running, either stop the active app resources first or set both `BaseOutputPath` and `BaseIntermediateOutputPath` to isolated workspace folders.

## [2026-05-28] Standout is an organizer contribution mark, not attendance inference

- **What happened:** The first curation standout rule treated high reliability or attendance history as enough to call a registrant a standout.
- **Root cause:** The model conflated "attended before" with the organizer's separate post-meetup judgment that an attendee made a stellar contribution.
- **Fix:** Added an explicit organizer-marked standout signal on privacy-safe inclusion history and wired curation recommendations/UI labels to that signal instead of attendance count or reliability score.
- **Prevention:** When a curation label represents human judgment, model it as an explicit persisted signal and avoid inferring it from adjacent metrics like RSVP follow-through.

## [2026-05-23] Mapping a minimal API route still needs its service registered in DI

- **What happened:** After wiring the planning-cycle endpoints into the backend host, the backend still failed to start and the planner flow remained broken.
- **Root cause:** `PlanningCycleEndpoints` depends on `PlanningCycleService`, but the backend host never registered that service. Once the route was mapped, ASP.NET inferred the unregistered service parameter as a body parameter and threw a startup-time `InvalidOperationException`.
- **Fix:** Registered `PlanningCycleService` in backend DI and added an endpoint-level regression test that proves the `/api/planning-cycles/events/{eventId}/start` route reaches domain handling rather than falling through to a framework 404.
- **Prevention:** When adding or re-enabling minimal API endpoints, verify both halves of the seam in the same change: map the route group and register every endpoint-injected service so startup failures do not mask as route bugs.

## [2026-05-23] Shared page injections still need host-level Refit wiring

- **What happened:** Navigating to `View Schedule` threw `InvalidOperationException: Cannot provide a value for property 'PlanningCycleApi'` before the event detail page could render.
- **Root cause:** `EventDetail.razor` in `Bethuya.Hybrid.Shared` injects `IPlanningCycleApi`, but `Bethuya.Hybrid.Web` only registered the other shared Refit clients and never added the planning-cycle client to DI.
- **Fix:** Added the missing `AddRefitClient<IPlanningCycleApi>` registration in the web host so shared event-detail pages can resolve their planning-cycle dependency.
- **Prevention:** Whenever a shared Razor page gains a new injected service, update each host's startup registration in the same change and verify the navigation seam that instantiates that page.

## [2026-05-23] Shared Refit contracts can outlive removed backend routes

- **What happened:** `dotnet build Bethuya.slnx` failed in `Bethuya.Hybrid.Shared` because `IEventApi` still declared `UploadImageAsync` returning an `ImageUploadResponse` type that no longer existed anywhere in the repo.
- **Root cause:** The image flow had already moved to signed direct-upload session endpoints, but the older multipart `/api/images/upload` Refit contract was left behind in shared code after the backend route disappeared.
- **Fix:** Removed the dead multipart upload method from `IEventApi`, kept the direct-upload session/delete contracts that still match `ImageEndpoints`, and fixed the separate duplicate `MapDelete` line in `EventEndpoints`.
- **Prevention:** When retiring or replacing a backend endpoint, update the shared Refit surface in the same change and run a full solution build so contract drift is caught before it lands.

## [2026-05-18] Event publish failure came from EF transaction strategy mismatch

- **What happened:** Publishing/saving an event surfaced a generic UI error (`An unexpected error occurred. Please try again.`).
- **Root cause:** Backend event endpoints opened explicit transactions under `SqlServerRetryingExecutionStrategy`, which throws for user-initiated transactions not wrapped in execution strategy.
- **Fix:** Wrapped create/update transaction blocks inside `dbContext.Database.CreateExecutionStrategy().ExecuteAsync(...)` and rebuilt backend resource.
- **Prevention:** Any endpoint combining retries + explicit transactions must use execution strategy wrapper from day one and keep one focused regression check on that transaction seam.

## [2026-05-18] Runtime JS module import was brittle for upload flow in InteractiveServer

- **What happened:** Cover upload intermittently failed with `Failed to fetch dynamically imported module` during event planning.
- **Root cause:** Runtime JS `import()` path in a critical server-interactive flow introduced a fragile asset-loading seam.
- **Fix:** Switched upload interop to preloaded global script in app shell and validated availability with Playwright.
- **Prevention:** For critical upload/auth-like UI paths in `InteractiveServer`, prefer app-shell loaded global scripts and add a seam-level E2E check that script APIs are available.

## [2026-04-27] Patched transitive package pins can require companion central bumps

- **What happened:** Raising the central transitive pin for `Microsoft.AspNetCore.DataProtection` from the vulnerable `10.0.0` path to the patched `10.0.7` release immediately flipped restore from NU1904 to NU1109 downgrade failures.
- **Root cause:** Bethuya also centrally pins `System.Security.Cryptography.Xml` and `Microsoft.Extensions.Hosting.Abstractions`; the patched DataProtection package requires those dependencies at `10.0.7`, so keeping them at `10.0.6` created a downgrade against the new secure graph.
- **Fix:** Updated all three central package versions together in `Directory.Packages.props`, then re-ran restore/build validation to confirm the dependency graph settled on the patched versions without suppressing vulnerability checks.
- **Prevention:** When central transitive pinning fixes a .NET security advisory, inspect the patched package's immediate dependency floor and bump any centrally pinned companion packages in the same servicing band to avoid NU1109 churn.

## [2026-04-16] TUnit projects in this workspace do not honor the usual dotnet --filter flow

- **What happened:** A targeted `dotnet test --filter "FullyQualifiedName~OnboardingNavigationRenderTests"` run built successfully but executed zero tests and exited with the TUnit runner's "Unknown option '--filter'" message.
- **Root cause:** `Hackmum.Bethuya.Tests` runs through the Microsoft Testing Platform/TUnit app host, so the familiar VSTest `--filter` switch is not supported by this repo's current test entrypoint.
- **Fix:** Fell back to a full `dotnet test` run once the web lock was cleared, then used the remaining failure list to confirm only the pre-existing LinkedIn input-event regressions were still failing.
- **Prevention:** When you need focused TUnit validation here, use the runner's supported tree/UID filtering options or plan on a full-suite fallback instead of assuming VSTest `--filter` will work.

## [2026-04-15] Profile edit entry should resolve step state before dumping users into onboarding pages

- **What happened:** After users finished onboarding, the main Profile nav still linked straight to `/registration/mandatory`, so completed users landed on the first step without any route-level context and could see apparently blank edit forms before hydration.
- **Root cause:** The app had first-login completion gating on Home, but no dedicated profile-entry route to choose between "resume onboarding" and "edit saved profile" once users returned from the dashboard.
- **Fix:** Added a `/profile` entry route that resolves completion status first, kept incomplete users on the correct required step, and added saved-data hydration plus explicit loading states on the mandatory and AIDE edit pages.
- **Prevention:** For multi-step onboarding flows that later double as edit screens, use a single resolver route for nav entry and make each step surface its own truthful loading state before editable profile fields are shown.

## [2026-04-15] Onboarding regression runs can be blocked by both unrelated compile debt and a running web lock

- **What happened:** Targeted validation for onboarding/profile regression tests could not complete cleanly because the shared test project still picks up unrelated compile errors in other auth tests, and the live `Bethuya.Hybrid.Web` process held copied web assemblies open during rebuild.
- **Root cause:** `Hackmum.Bethuya.Tests` is compiled as a single assembly, so unrelated broken test files still stop filtered runs, and the running web host locks `Bethuya.Hybrid.Shared.dll` / `Bethuya.Hybrid.Web.Client.dll` in the web output folder.
- **Fix:** Kept the regression work scoped to durable UI/auth tests, documented the blockers explicitly, and avoided folding unrelated compile or process-management fixes into this test task.
- **Prevention:** Before relying on targeted `dotnet test` in this workspace, clear unrelated compile debt in sibling test files and stop the running web resource so copied web assemblies are not locked during the build.

## [2026-04-15] Social OAuth CTAs must be gated by the provider-owned input state

- **What happened:** The LinkedIn onboarding card let users press “Connect LinkedIn” before entering any public profile URL, which made it possible to return from verification with the field locked but blank.
- **Root cause:** The CTA only respected loading/saving/error guards; it did not also require the LinkedIn card’s own supporting URL input to contain a meaningful trimmed value before launch.
- **Fix:** Added explicit LinkedIn CTA gating based on the normalized URL, kept reconnect available after verified connect, and updated the helper copy/tests so the blank-path state is no longer reachable through normal use.
- **Prevention:** When an OAuth card depends on a user-supplied supporting field, gate the launch action on the normalized value instead of relying on post-return validation or placeholder copy.

## [2026-04-15] Asymmetric verification cards need structural rhythm, not forced alignment

- **What happened:** The LinkedIn card on `/registration/social` grew taller than GitHub once it carried the verified-member status plus the editable/lockable LinkedIn URL field, so the side-by-side layout started to look accidental and visually strained.
- **Root cause:** The earlier equal-height card treatment was optimized for button alignment, but the two providers no longer have symmetric content or behavior after LinkedIn gained the extra URL workflow.
- **Fix:** Restacked the provider cards vertically, kept the truthful loading/error state contract inside each card, and gave the lighter GitHub card supportive copy so the stack still reads as balanced.
- **Prevention:** When onboarding providers diverge in required fields or security behavior, prefer a deliberate vertical stack over forcing horizontal symmetry that makes one card look empty and the other cramped.

## [2026-04-15] Shared auth packages can trip vulnerability gates in worker projects

- **What happened:** `Bethuya.MigrationService` failed restore on NU1901 for `System.Security.Cryptography.Xml` even though the worker did not reference that package directly.
- **Root cause:** The worker references `ServiceDefaults`, which carries `Microsoft.Identity.Web`; that shared auth package graph pulled `Microsoft.Identity.Web.TokenCache` / `Microsoft.AspNetCore.DataProtection`, which in turn restored the vulnerable `System.Security.Cryptography.Xml` version transitively.
- **Fix:** Traced the path from `project.assets.json` and the resolved package graph, then used central transitive pinning in `Directory.Packages.props` to move `System.Security.Cryptography.Xml` to `10.0.6` without suppressing NU1901.
- **Prevention:** When a shared infrastructure project brings auth packages into non-auth apps, inspect the transitive graph before suppressing package warnings; prefer a central patched pin over weakening the vulnerability gate.

## [2026-04-14] New LinkedIn self-serve apps expect OIDC scopes by default

- **What happened:** Local LinkedIn onboarding failed with `unauthorized_scope_error` because the app rejected `r_liteprofile` during the OAuth callback.
- **Root cause:** Bethuya's runtime config still defaulted LinkedIn to the legacy `r_liteprofile` scope, but newer self-serve LinkedIn apps are commonly provisioned with the “Sign in with LinkedIn using OpenID Connect” product that authorizes `openid` and `profile` instead.
- **Fix:** Defaulted AppHost-managed LinkedIn scopes to `openid` + `profile`, kept the web auth flow compatible with explicit legacy scope overrides, and preserved actionable redirect messaging for scope-authorization failures.
- **Prevention:** For local LinkedIn setup, enable the OpenID Connect product first and treat `r_liteprofile` as an explicit legacy override rather than the default.

## [2026-04-12] External OAuth must live on its own saved onboarding step

- **What happened:** The first version put mandatory profile fields and GitHub/LinkedIn connect on the same Blazor page. After the OAuth redirect returned, the Blazor circuit restarted and all unsaved required form data was gone.
- **Root cause:** External OAuth is a full-page roundtrip, not an in-circuit UI action. Keeping required unsaved form state on the same page made the flow inherently fragile.
- **Fix:** Split onboarding into three steps: save mandatory details first, perform verified social connect on `/registration/social`, then continue to optional AIDE. The backend/shared contracts were split so mandatory save and social save are independent.
- **Prevention:** Never couple external OAuth callbacks to unsaved mandatory Blazor form state. Either persist the draft explicitly before redirect or, preferably for onboarding, move the OAuth interaction onto its own saved step.

## [2026-04-12] Custom onboarding layouts must include Blazor Blueprint portal hosts

- **What happened:** The AIDE page rendered its select fields, but clicking them did not show any options.
- **Root cause:** `AideProfile.razor` was moved onto `OnboardingLayout.razor`, but that custom layout did not render `BbPortalHost` and `BbDialogProvider`. Blazor Blueprint select/popover content depends on those layout-level hosts.
- **Fix:** Added `BbPortalHost` and `BbDialogProvider` back to `OnboardingLayout.razor`.
- **Prevention:** Any custom layout that hosts Blazor Blueprint interactive overlays (selects, dialogs, popovers) must include the same portal/dialog host components as `MainLayout`, or the trigger will render while the popup content silently fails to appear.

## [2026-04-11] Focused onboarding works best as its own layout, not a hidden sidebar variant

- **What happened:** The first pass mixed onboarding-specific chrome into `MainLayout` while also creating a dedicated `OnboardingLayout`, which left dead route-check logic behind and muddied the intended shell for sensitive setup pages.
- **Root cause:** It is tempting to toggle dashboard chrome with route checks inside the shared layout, but explicit `@layout` usage on onboarding routes already provides a cleaner and more durable boundary.
- **Fix:** Kept onboarding pages on a dedicated `OnboardingLayout`, removed the unreachable onboarding branch from `MainLayout`, and deleted the orphaned onboarding nav partial so the code matches the UX intent.
- **Prevention:** When a flow truly needs different chrome, prefer a dedicated layout over conditionals inside the default layout. It keeps auth-sensitive UX easier to reason about, test, and review.

## [2026-04-11] Onboarding Nav Visibility Security Hardening — Layout Suppression is the Right Pattern

- **What happened:** New users during onboarding could see navigation links to organizer-only features (`/agents`, `/curation`) even though the pages themselves were authorization-protected. This created trust boundary confusion and poor UX during sensitive profile-completion flow.
- **Root cause:** `NavMenu.razor` rendered all nav sections unconditionally. Initial attempt used `<AuthorizeView Roles="...">` but this **fails in dev mode because the dev principal carries all roles**. AuthorizeView is role-dependent; the dev principal (`DevelopmentAuthenticationDefaults.CreatePrincipal()`) includes Admin, Organizer, Curator, AND Attendee roles by design, making all role checks pass uniformly.
- **Fix:** Created `OnboardingLayout.razor` as a focused shell for onboarding routes and kept `NewUserProfile.razor` / `AideProfile.razor` on that explicit layout. This is a **structural code choice, not role-dependent** — the layout applies uniformly regardless of user identity and cannot be bypassed. Secondary hardening: `NavMenu.razor` still scopes organizer and curator links with separate `<AuthorizeView>` role checks for non-onboarding routes. Added `@rendermode InteractiveServer` to `Home.razor` for server-only dashboard logic.
- **Prevention:** When securing onboarding flows: layout suppression (structural choice) is more secure than role-gating (role-dependent). In dev mode, role-gating is ineffective because the dev principal has all roles. Use layouts to structurally separate onboarding navigation from main navigation; use role-gating as a secondary layer for defense-in-depth. Always verify security patterns work in dev mode before shipping — dev principal role blocker is a common gotcha.
- **Why this pattern:** Layout suppression works uniformly in dev and prod; it's not role-dependent and cannot be bypassed by user claims. Defense-in-depth: main nav still has AuthorizeView for additional protection. Dev testing now accurately represents prod UX (no organizer nav visible on onboarding routes regardless of dev principal roles).


- **What happened:** Running `Hackmum.Bethuya.E2E` without the Bethuya web app listening on `https://localhost:7112` caused nearly the whole suite to fail with `net::ERR_CONNECTION_REFUSED`.
- **Root cause:** `BethuyaE2ETest` hardcodes `BETHUYA_BASE_URL`/`https://localhost:7112` and navigates directly with Playwright; it does not boot AppHost or the web app for the test run.
- **Fix:** Kept the onboarding regression coverage at the bUnit/TUnit layer for this change and recorded the missing live-host requirement as the blocker for broader E2E verification.
- **Prevention:** Before relying on Playwright coverage, start the target web app (or wire the suite to provision it automatically) and set `BETHUYA_BASE_URL` explicitly for the running instance.

## [2026-04-11] Dev-mode Blazor auth needs a real authentication scheme, not only an AuthenticationStateProvider
- **What happened:** Navigating to `/registration/mandatory` in local mode threw `InvalidOperationException: Unable to find the required 'IAuthenticationService' service`.
- **Root cause:** The web app used `DevelopmentAuthenticationStateProvider` to make Blazor components think the user was authenticated, but `Authentication:Provider=None` skipped `AddAuthentication(...)` entirely. `[Authorize]` pages and authorization middleware still require a real `IAuthenticationService` in DI. The backend had the same gap for profile endpoints.
- **Fix:** Added a shared development authentication scheme and handler in `ServiceDefaults/Auth`, enabled it for both web and backend when `Authentication:Provider=None`, switched the web app to `ClaimsCurrentUserService` in dev mode, and added regression tests for protected routes and profile endpoints.
- **Prevention:** If local dev mode must exercise `[Authorize]` pages or authenticated APIs, always register a concrete authentication scheme and middleware on every participating app, even when the identity provider is disabled.

## [2026-04-11] BbFormFieldInput rejects InputType and crashes Razor page rendering
- **What happened:** After the auth DI fix, `/registration/mandatory` still failed to render and threw a component parameter exception for `BbFormFieldInput`.
- **Root cause:** `BbFormFieldInput<TValue>` in the current Blazor Blueprint package does not expose an `InputType` parameter, so adding `InputType="InputType.Email"` / `InputType="InputType.Tel"` causes runtime rendering failure instead of a compile-time error.
- **Fix:** Removed the unsupported `InputType` attributes from `src/Bethuya.Hybrid/Bethuya.Hybrid.Shared/Pages/NewUserProfile.razor` and re-verified the page over HTTP.
- **Prevention:** When using Blazor Blueprint wrappers, only pass parameters already proven in repo usage or package docs; unsupported attributes fail at runtime for Razor components.

## [2026-03-26] ALL fixes were committed to main; worktree branch never received them
- **What happened:** Every bug fix was committed and verified on `main`. The running application was in a worktree on branch `copilot/worktree-2026-03-24T09-26-45`. Fixes had zero effect on the user's running app for the entire session.
- **Root cause:** Git worktrees share a `.git` but each is on an independent branch. Commits to `main` are invisible to any other worktree branch until explicitly merged.
- **Fix:** `git merge main --no-ff` in the worktree.
- **Prevention:** **Always check the current working directory and active branch before making changes.** If the session CWD is a worktree, that is the branch the user's app runs from. Commit and build-verify there, or merge main into it before declaring work done.


- **What happened:** After adding `<BbCategoryPortalHost />` to fix `BbDialog`, ALL buttons on the page became unclickable — even after replacing `BbDialog` with a plain HTML modal.
- **Root cause:** `BbCategoryPortalHost` renders a transparent full-screen overlay div (position:fixed, z-index > content) used to position portaled dialogs. This overlay intercepts all mouse events on the page even when no dialog is open.
- **Fix:** Remove `BbCategoryPortalHost` from `MainLayout.razor`. Use native CSS modals (`position:fixed` backdrop with `@if`) instead of any BlazorBlueprint dialog/portal components.
- **Prevention:** Never add portal host components from UI libraries unless you understand what DOM elements they inject. Check the rendered HTML in browser DevTools for transparent overlay divs when buttons become mysteriously unclickable.

## [2025-03-24] E2E tests must cover Home page buttons specifically, with ToBeEnabledAsync before clicking
- **What happened:** The E2E tests only covered the `/events` page button, not the `/` (Home) dashboard button. The Home button was broken for weeks without automated detection.
- **Root cause:** `HomeCreateButton_ShouldOpenDialog` test was never written. Even the events test lacked `ToBeEnabledAsync()` — a click on a disabled/covered element succeeds silently in Playwright.
- **Fix:** Added `HomeCreateButton_ShouldOpenDialog` test targeting `/` + `[data-test='create-event-btn']`. Added `ToBeEnabledAsync()` before every `ClickAsync()`. Added short `Timeout` on dialog-visible assertion to fail fast.
- **Prevention:** Every interactive feature needs an E2E test on EVERY page it appears on. Always assert `ToBeEnabledAsync()` before clicking and assert visible state AFTER clicking with a tight timeout.


- **What happened:** `@onclick` handlers never bound despite WebSocket connected. Page was visible but completely non-interactive.
- **Root cause:** With `prerender: true` (default), Blazor renders static HTML on the server, sends it to the browser, then "activates" the DOM via WebSocket. If the server-side pre-render pass calls an async API (`EventApi.GetAllAsync()`) and the interactive render produces different output, Blazor's DOM reconciliation silently fails — handlers aren't registered.
- **Fix:** `new InteractiveServerRenderMode(prerender: false)` on `<Routes>` and `<HeadOutlet>` in App.razor. Eliminates the two-pass render; components render once, fully interactively.
- **Prevention:** When using `InteractiveServer` with async data-fetching on page load, either disable prerendering or use `OnAfterRenderAsync(firstRender)` for the API call (static pre-render won't call it, preventing mismatch).

- **What happened:** `BbButton OnClick="@(() => ...)"` rendered the button visually but click events never fired, even with Blazor WebSocket confirmed connected.
- **Root cause:** Unknown — `BbButton`'s `OnClick` parameter appears to not wire to the underlying `<button>`'s click event in this usage pattern. The WebSocket being active ruled out render mode issues.
- **Fix:** Replace `BbButton` with native `<button @onclick="...">` elements. Style directly with CSS classes; no `::deep` needed.
- **Prevention:** When a UI component's event callback silently does nothing despite Blazor being connected, replace with native HTML elements to isolate whether the issue is the component library or Blazor itself. Native elements should always be the first diagnostic step.

- **What happened:** `BbDialog` with `Open`/`OpenChanged` parameters was set up for programmatic control, but clicking the button had no effect — the dialog never opened.
- **Root cause:** `BbDialog` v3.5.2 only works via its `BbDialogTrigger` (uncontrolled pattern). Without a `BbDialogTrigger` nested inside the dialog, external `Open` state changes are ignored. The README only documents the trigger pattern; `Open`/`OpenChanged`/`Controlled` params exist in the binary but are undocumented and non-functional for cross-component scenarios.
- **Fix:** Replace `BbDialog` with a plain CSS `position:fixed` modal overlay (`@if (IsOpen)` + backdrop div). No portal host needed, complete control, no external state.
- **Prevention:** When using a UI library's overlay/dialog component, verify that the desired open/close pattern (trigger vs. programmatic) is explicitly documented. If a component only documents trigger-based opening, don't assume programmatic `Open` works across component boundaries.

## [2026-03-21] Partial Squad initialization needs a structural validation pass
- **What happened:** The repository already had a `.squad/` directory, but `team.md` had no members, `casting/registry.json` was missing, and the Scribe files were only loosely scaffolded.
- **Root cause:** Squad setup stopped after creating baseline files, so Team Mode state existed without a usable roster or casting metadata.
- **Fix:** Rebuilt the roster, routing, casting policy/registry/history, normalized Scribe, and created the core agent charters/histories before routing work.
- **Prevention:** When `.squad/` exists, validate `team.md`, `casting/*.json`, and agent charter/history files together before assuming the squad is operational.

## [2026-03-21] ServiceDefaults cannot reference Bethuya.Hybrid.Shared without circular dependencies
- **What happened:** Build error CS0246 — `using Bethuya.Hybrid.Shared.Auth` in ServiceDefaults failed because ServiceDefaults has no project reference to Shared.
- **Root cause:** ServiceDefaults → Web/Backend (shared infra), Shared → Web/Client/MAUI (UI). Adding Shared → ServiceDefaults would drag ASP.NET FrameworkReference into the Razor class library and MAUI project.
- **Fix:** Inlined the role/policy string values in ServiceDefaults extension methods with a sync-note comment. Kept the constants as the source of truth in Shared.
- **Prevention:** ServiceDefaults should only depend on framework packages and NuGet libraries, never on application projects. If shared types are needed, inline them or create a minimal abstractions package.

## [2026-03-21] TUnit TUnitAssertions0005 — cannot Assert.That() on const values
- **What happened:** Build errors on `await Assert.That(BethuyaRoles.Admin).IsEqualTo("Admin")` — TUnit's source generator rejects assertions on compile-time constants.
- **Root cause:** TUnit v0.50 analyzer flags `Assert.That(constantValue)` as a code smell since the assertion is always trivially true/false.
- **Fix:** Replaced per-constant assertions with aggregate tests (e.g., "all roles are distinct and non-empty").
- **Prevention:** In TUnit, test computed/runtime values, not compile-time constants. For constant validation, test properties like uniqueness and non-emptiness.

## [2025-07-17] Blazor Blueprint Separator enum is `SeparatorOrientation`, not `Orientation`
- **What happened:** Build error CS0103 — `Orientation` does not exist in context
- **Root cause:** BbSeparator uses `SeparatorOrientation.Vertical` not generic `Orientation.Vertical`. Each BB component has its own prefixed enum.
- **Fix:** Changed to `SeparatorOrientation.Vertical`
- **Prevention:** Check BB DLL for exact enum type names before using. Pattern: `{Component}Orientation`.

## [2025-07-17] Naming conflict between EventCallback parameter and private method
- **What happened:** Build error CS0119 — method `OnOpenChanged` referenced as EventCallback
- **Root cause:** `OpenChanged="@OnOpenChanged"` in Razor binding tried to use a method named `OnOpenChanged` but it conflicted with the EventCallback resolution.
- **Fix:** Renamed private method to `HandleOpenChanged` to avoid namespace clash.
- **Prevention:** Never name private methods the same as EventCallback parameter names. Use `Handle*` prefix for local handlers.

## [2025-07-17] Blazor Blueprint components don't support arbitrary HTML attributes
- **What happened:** Runtime `InvalidOperationException` — `BbAlert` does not have property `data-test`
- **Root cause:** BB components (BbCard, BbAlert, BbButton, etc.) don't use `@attributes` splatting, so `data-test="..."` is treated as a component parameter and fails.
- **Fix:** Wrapped BB components in plain HTML elements (`<div data-test="...">` or `<article data-test="...">`), or placed `data-test` on inner `<span>` children.
- **Prevention:** Always place `data-test` selectors on standard HTML elements, never directly on Blazor component tags.

## [2025-07-18] AlertVariant.Danger not Destructive; BbAlert has no AutoDismissAfter
- **What happened:** Build errors using `AlertVariant.Destructive` and non-existent `BbAlert` properties (`AutoDismissAfter`, `PauseOnHover`, `ShowCountdown`, `AccentBorder`).
- **Root cause:** `BadgeVariant` has `Destructive` but `AlertVariant` uses `Danger`. BB component properties were hallucinated by agents — `BbAlert` only supports `Variant`, `Dismissible`, `OnDismiss`, `Class`.
- **Fix:** Changed to `AlertVariant.Danger`. Rewrote Notification component to use `Task.Delay` + `CancellationTokenSource` for auto-dismiss instead of non-existent props.
- **Prevention:** Always verify BB enum/property names against the actual DLL. `AlertVariant` values: `Default, Success, Info, Warning, Danger`. For auto-dismiss, implement manually with `Task.Delay`.

## [2026-03-26] BbCategoryPortalHost required in MainLayout for dialogs/overlays
- **What happened:** `BbDialog` backdrop rendered as an invisible full-screen overlay, silently blocking all clicks on the page. No visual indication — button appeared clickable but never fired.
- **Root cause:** BlazorBlueprint overlay components (Dialog, Sheet, Popover, Tooltip) use a portal service to render outside the component tree. Without `<BbCategoryPortalHost />` in `MainLayout.razor`, the portal falls back to inline rendering — placing the full-screen dialog overlay directly in the DOM where it intercepts every mouse event.
- **Fix:** Added `@using BlazorBlueprint.Primitives.Services` and `<BbCategoryPortalHost />` to `MainLayout.razor`. Also added `@rendermode="InteractiveServer"` to `<HeadOutlet>` and `<Routes>` in `App.razor` per BlazorBlueprint docs.
- **Prevention:** Any app using BlazorBlueprint overlay components MUST have `<BbCategoryPortalHost />` in the root layout. Note: the README says `<BbPortalHost />` but the actual component in v3.5.2 is `BbCategoryPortalHost` from `BlazorBlueprint.Primitives.Services`.


- **What happened:** The "New Event" button on Events.razor did nothing at runtime. No JS errors, no visual feedback.
- **Root cause:** `<Routes/>` in `App.razor` had no `@rendermode`, so the router ran in static SSR. Per-page `@rendermode InteractiveServer` directives on shared-RCL pages are unreliable when routed through `AuthorizeRouteView` in static SSR mode — the render mode may not be picked up.
- **Fix:** Set `@rendermode="InteractiveServer"` on `<Routes>` in `App.razor` (Web project only — MAUI has its own app entry). This makes the entire web app interactive globally. Per-page directives in shared pages were then redundant and removed.
- **Prevention:** For a Blazor Web App where all pages need interactivity, set the render mode at the router (`<Routes @rendermode="InteractiveServer"/>`) in `App.razor`, not on individual shared-library pages. Per-page `@rendermode` in a shared RCL with `AuthorizeRouteView` is fragile.

## [2026-03-26] E2E tests must always run alongside unit tests in CI verification
- **What happened:** `dotnet test tests/Hackmum.Bethuya.Tests/` only ran TUnit unit tests. The Playwright MSTest project (`Hackmum.Bethuya.E2E`) was never executed, so the static SSR render mode bug shipped undetected.
- **Root cause:** The E2E project uses MSTest and requires a live Aspire stack — it was excluded from the unit test run command by targeting the wrong project path.
- **Fix:** Fixed E2E tests to assert dialog visibility immediately after button click, added `data-test="create-dialog"` wrapper, corrected `event-card`→`event-row` and `"View →"`→`data-test="view-event-btn"` selector mismatches.
- **Prevention:** CI verification must run both `dotnet test tests/Hackmum.Bethuya.Tests/` (TUnit) AND `dotnet test tests/Hackmum.Bethuya.E2E/` (Playwright, requires live stack). Always add a post-click `ToBeVisibleAsync()` assertion for any dialog or panel opened by a button — this is the cheapest guard against static SSR regressions.

## [2026-03-28] Blazor Blueprint requires a theme CSS file — no built-in defaults for --primary etc.
- **What happened:** "Create New Event" button rendered blue instead of the Hackerspace Mumbai gold. BbButton Default variant uses Tailwind `bg-primary` which resolves to `var(--primary)`, but `--primary` was never defined.
- **Root cause:** Blazor Blueprint v3.5.2 does NOT ship a `themes.css` (that's a newer website feature). The compiled `blazorblueprint.css` references `var(--primary)`, `var(--background)`, etc. via `@theme inline`, but **the consumer must define these variables** in their own theme CSS file. Without a theme file, `--primary` is undefined → falls back to browser default or gets overridden by Bootstrap's `!important` `.bg-primary`.
- **Fix:** Created `bethuya-theme.css` defining all BB CSS variables (`--primary: #D4A830`, `--background: #0d0b09`, etc.) mapped to the Hackerspace Mumbai dark gold design system. Added `class="dark"` to `<html>`. Removed Bootstrap CSS entirely (zero classes used, `!important` conflict).
- **Prevention:** When adding Blazor Blueprint to a project, **always** create a theme CSS file first (per https://blazorblueprintui.com/docs/installation Step 3). Define at minimum: `--primary`, `--primary-foreground`, `--background`, `--foreground`, `--card`, `--border`, `--ring`, `--radius`. Load it BEFORE `blazorblueprint.css`. Never mix Bootstrap with BB — they both define `.bg-primary` and Bootstrap uses `!important`.

## [2026-03-28] BbDialog Open/OpenChanged is non-functional for programmatic control in v3.5.2
- **What happened:** Restored `BbDialog Open="@IsOpen" OpenChanged="@HandleOpenChanged"` after confirming per-page `@rendermode InteractiveServer` works and BbButton OnClick fires (both verified via diagnostic counter test). Clicking "Create New Event" still did nothing — the dialog never opened.
- **Root cause:** `BbDialog` in BlazorBlueprint v3.5.2 only opens via `BbDialogTrigger` nested inside the component tree. The `Open`/`OpenChanged` parameters exist in the compiled binary but are **not wired to internal state** — external parameter changes are silently ignored.
- **Fix:** Replaced `BbDialog` with `@if (IsOpen)` custom CSS modal overlay. BB form components (BbLabel, BbInput, BbTextarea, BbButton, BbAlert) work perfectly inside the custom modal.
- **Prevention:** Never use `BbDialog` for programmatic/controlled open state. Use `BbDialogTrigger` (uncontrolled, trigger must be inside BbDialog tree) or replace with `@if (IsOpen)` + custom modal CSS. File issue with BlazorBlueprint for programmatic dialog support.

## [2026-03-29] BlazorBlueprint Tailwind v4 @layer utilities lose to unlayered Blazor CSS
- **What happened:** CreateEvent form fields were severely misaligned despite using BB Tailwind utility classes (`grid grid-cols-2 gap-4`, `space-y-4`, `flex`, etc.) — everything stacked vertically, fields overflowed the card.
- **Root cause:** BB v3.5.2 bundles **Tailwind CSS v4.1.16** which uses `@layer utilities { .grid { display: grid; } }`. CSS cascade spec: **unlayered CSS always beats layered CSS** regardless of specificity. Blazor's scoped CSS bundle (`*.styles.css`) and `app.css` are unlayered → they win over BB's Tailwind utilities for any property they also target.
- **Fix:** Wrote explicit scoped CSS classes in `.razor.css` (which is unlayered) to replace Tailwind utility classes for layout (`display:grid`, `display:flex`, `gap`, `grid-template-columns`). BB Tailwind utilities still work when no competing unlayered CSS targets the same property on the same element (e.g., `mt-6`, `w-full`, `text-2xl` on BB components).
- **Prevention:** In Blazor projects using BB, don't rely on Tailwind utility classes for layout on elements that have Blazor scoped CSS. Either: (1) use explicit scoped CSS in `.razor.css`, or (2) pass Tailwind utilities via `Class=` parameter on BB components (which renders in the component's own DOM, avoiding Blazor's scoped bundle collision).

## [2026-03-29] Blazor scoped CSS doesn't reach child component root elements
- **What happened:** `.card-top[b-n9etwsyia6]` targeted `BbCard` but had no effect — BbCard's rendered `<div class="rounded-lg border bg-card...">` lacked the `b-n9etwsyia6` scope attribute.
- **Root cause:** Blazor CSS isolation adds scope attributes only to HTML elements **directly rendered by the component's own Razor template**. Child component root elements (e.g., BbCard's div) are rendered by the child component, so they don't get the parent's scope attribute.
- **Fix:** Use BB's `Class=` parameter to pass styling to child components (e.g., `BbCard Class="mt-6"`), or use `::deep` combinator. Don't put scoped CSS class names on BB component tags expecting them to match rendered HTML.
- **Prevention:** When styling BB (or any) child components from parent scoped CSS, either: (1) wrap in a `<div>` you control, (2) use `::deep`, or (3) pass styling via the component's `Class` parameter.

## [2026-03-29] BlazorBlueprint components reject arbitrary HTML attributes at runtime
- **What happened:** `InvalidOperationException: Object of type 'BbTimePicker' does not have a property matching the name 'data-test'` — occurred twice across sessions.
- **Root cause:** BB components don't use `[Parameter(CaptureUnmatchedValues = true)]`, so any unknown attribute (including `data-test`) throws at runtime. **This is invisible at build time** — the Razor compiler doesn't validate component parameter names.
- **Fix:** Always wrap BB components in `<div data-test="...">` wrappers. Added bUnit render test (`CreateEventRenderTests.cs`) that catches this at test time.
- **Prevention:** Never put `data-test` or any custom HTML attribute directly on a BB component. Always wrap in a plain HTML element. The bUnit test catches this regression — ensure it runs in CI.

## [2026-03-30] bethuya-theme.css uses rgba/hex — never wrap in hsl()
- **What happened:** Capacity InputNumber had white background in dark theme — visually jarring vs all other dark-themed inputs.
- **Root cause:** `.field-input` CSS used `background-color: hsl(var(--input))` but `bethuya-theme.css` defines `--input: rgba(212, 168, 48, 0.2)` — an rgba value, NOT an HSL component. `hsl(rgba(...))` is invalid CSS → browser falls back to default (white for input elements). Same issue for `--border`, `--foreground`, `--ring`.
- **Fix:** Changed all color references in `.field-input` to use `var(--border)`, `var(--background)`, `var(--foreground)`, `var(--ring)` directly without any `hsl()` wrapper.
- **Prevention:** **Always check bethuya-theme.css variable format before writing CSS.** The theme uses full color values (hex `#0d0b09`, rgba `rgba(212,168,48,0.2)`), NOT HSL components. Use `var(--name)` directly. The `hsl()` wrapping pattern is from ShadCN/Tailwind docs that use `--primary: 210 40% 98%` — bethuya-theme.css does NOT follow that convention.

## [2026-03-30] Blazor Blueprint MCP docs report non-existent components
- **What happened:** Refactored CreateEvent.razor to use `BbFormFieldTextarea`, `BbFormFieldNumericInput`, and `BbFormFieldFileUpload` — all three failed with RZ10012 "unexpected name".
- **Root cause:** The BB MCP tool (`blazorblueprint-get_component`) returned documentation for these components, but they **do not exist** in BlazorBlueprint.Components v3.5.2. Binary search of the DLL confirmed only `BbFormFieldInput`, `BbFormFieldSelect`, and `BbFormSection` exist as form-field wrappers.
- **Fix:** Replaced with standalone components (`BbTextarea`, `BbNumericInput`, `BbFileUpload`) wrapped manually with `<div class="form-group">` + `BbLabel` + `ValidationMessage`.
- **Prevention:** **Always verify BB component existence by binary-searching the DLL** before using components documented only by the MCP tool. The MCP docs may be aspirational/ahead of the installed version. Updated AGENTS.md, CLAUDE.md, and copilot-instructions.md to list the *actual* form-field wrappers vs standalone components.

## [2026-03-30] Use Aspire 13.2 CLI detached mode instead of manual PID killing
- **What happened:** During the Event Cover Pic feature build, every `dotnet build` while Aspire was running failed with locked DLL errors. Workaround was to manually stop the Aspire shell session, find locked PIDs via `Get-Process`, kill them with `Stop-Process`, rebuild, then restart Aspire — wasting significant time across multiple iterations.
- **Root cause:** Running Aspire via `dotnet run --project AppHost` holds locks on all project DLLs. There was no clean stop/start mechanism being used.
- **Fix:** Aspire 13.2 introduced dedicated CLI commands for this exact scenario:
  - `aspire start` — run AppHost in detached (background) mode
  - `aspire stop` — cleanly stop the running AppHost (releases all DLL locks)
  - `aspire ps` — list running AppHosts
  - `aspire resource <name> rebuild` — rebuild a specific resource without stopping everything
  - `--isolated` flag — randomized ports + isolated user-secrets for parallel instances (great for worktrees)
  - `aspire describe --follow` — stream resource state changes from CLI (useful for agents)
  - `aspire wait <resource> --status healthy` — block until a resource is ready (useful for automation)
- **Prevention:** **Always use `aspire start` / `aspire stop` instead of `dotnet run --project AppHost`.** Before building, run `aspire stop` to release locks, build, then `aspire start` to resume. For worktrees or parallel agent instances, use `aspire start --isolated`. See: https://aspire.dev/whats-new/aspire-13-2/#detached-mode-and-process-management

## [2026-03-31] Use Playwright for .NET — not npx playwright
- **What happened:** Attempted to install Playwright multiple times via `npx playwright install` (Node.js). The commands failed or were unnecessary because this is a .NET project that uses **Playwright for .NET** (`Microsoft.Playwright`), not the Node.js version.
- **Root cause:** Defaulted to the more commonly seen Node.js Playwright installation path instead of checking the project's actual test stack. Bethuya uses `Microsoft.Playwright` NuGet package — the .NET bindings.
- **Fix:** For Playwright browser installation in .NET projects, use the PowerShell script generated by the build:
  ```powershell
  pwsh bin/Debug/net10.0/playwright.ps1 install
  ```
  Or reference the `Microsoft.Playwright` package and let the test framework handle browser provisioning.
- **Prevention:** **Always check the project's test framework before installing Playwright.** If the project uses `Microsoft.Playwright` (NuGet), use `playwright.ps1 install` from the build output — never `npx`. The `AGENTS.md` and `CLAUDE.md` files both specify "Playwright for .NET" as the E2E framework. Read them first.

---

### Lesson: Microsoft.Playwright.MSTest is binary-incompatible with MSTest 4.x on .NET 10
- **Date:** 2026-03-31
- **Context:** E2E tests using `Microsoft.Playwright.MSTest` 1.52.0 with `MSTest.Sdk/4.1.0` discovered 0 tests.
- **Root Cause:** `Microsoft.Playwright.MSTest` depends on `MSTest.TestFramework` 2.2.7. The `PageTest` base class is compiled against MSTest 2.x attribute types. MSTest 4.x source generators can't recognize `[TestClass]` from classes inheriting `PageTest` because the attribute types were compiled against MSTest 2.x assemblies. Standalone test classes (no PageTest) are discovered fine.
- **Fix:** Replace `Microsoft.Playwright.MSTest` with `Microsoft.Playwright` directly. Manage browser lifecycle manually in `[TestInitialize]`/`[TestCleanup]` (create Playwright→Browser→Context→Page, dispose in reverse). Replace `Expect()` (inherited from PageTest) with `Assertions.Expect()` (static from Microsoft.Playwright).
- **Prevention:** When using MSTest 4.x (`MSTest.Sdk`), never depend on packages compiled against MSTest 2.x base classes. Check NuGet dependency graphs for MSTest.TestFramework version conflicts.

---

### Lesson: .NET 10 SDK requires Microsoft Testing Platform (MTP) mode for `dotnet test`
- **Date:** 2026-03-31
- **Context:** `dotnet test` failed with: "Testing with VSTest target is no longer supported by Microsoft.Testing.Platform on .NET 10 SDK"
- **Root Cause:** .NET 10 removes VSTest adapter support. The `dotnet test` command requires MTP mode to discover and run tests.
- **Fix:** Add `"test": { "runner": "Microsoft.Testing.Platform" }` to `global.json`. The `TestingPlatformDotnetTestSupport` MSBuild property is NOT needed with MTP mode. The `--timeout` flag uses format like `2m` or `30s` (not milliseconds).
- **Prevention:** When targeting .NET 10, always configure MTP mode in `global.json` before running `dotnet test`.

---

### Lesson: Blazor InteractiveServer pages need SignalR circuit before form interaction
- **Date:** 2026-03-31
- **Context:** E2E tests navigated to `/events/create` and immediately filled form fields, but clicks on submit had no effect.
- **Root Cause:** `@rendermode InteractiveServer` pages render SSR HTML first, then establish a SignalR circuit. The form HTML is present but not wired up until the circuit connects. Filling fields before the circuit is established results in the form submission being a no-op.
- **Fix:** Use `WaitUntil = WaitUntilState.NetworkIdle` in `GotoAsync` to wait for SignalR handshake. Additionally, wait for an interactive-only element (e.g., submit button) to be enabled before filling fields: `await Assertions.Expect(submitBtn).ToBeEnabledAsync()`.
- **Prevention:** In E2E tests for Blazor Server pages, always verify interactivity before form interactions. Click the actual `<button>` inside wrapper divs, not just the wrapper div.

---

### Lesson: Use unique identifiers in E2E test data to avoid strict mode violations
- **Date:** 2026-03-31
- **Context:** E2E test `CreateEvent_OnEventsPage_ShouldShowInList` failed with "strict mode violation: resolved to 2 elements" because multiple events had the same title from previous test runs.
- **Root Cause:** Test data persists in the database across test runs. Hardcoded titles like "Test Community Meetup" accumulate duplicates.
- **Fix:** Use unique titles with embedded GUIDs: `var uniqueTitle = $"E2E Meetup {Guid.NewGuid().ToString("N")[..8]}";` Use `.First` on locators when strict mode is a concern.
- **Prevention:** Always use unique test data in E2E tests that create persistent resources. Use `.First` on locators when testing against lists that may have prior data.

---

### Lesson: NBomber scenarios must not use `using var` for HttpClient in factory methods
- **Date:** 2026-03-31
- **Context:** `ImageUploadScenario.Create()` and `EventApiScenario.CreateListScenario()`/`CreatePostScenario()` declared `using var httpClient` inside the factory method, but the NBomber scenario lambda captured it for later execution.
- **Root Cause:** `using var` disposes at end of enclosing scope. The factory method returns a `ScenarioProps` — the `HttpClient` is disposed when the method returns, but the lambda still references it. During the actual load test run, every HTTP call uses a disposed `HttpClient` → `ObjectDisposedException`.
- **Fix:** Declare `HttpClient? httpClient = null;` without `using`. Initialize it in `.WithInit()` hook (runs before scenario execution) and dispose in `.WithClean()` hook (runs after). This ensures the client is alive for the entire test duration and properly cleaned up.
- **Prevention:** In NBomber scenarios, **never use `using var` for resources captured by the scenario lambda**. Always manage lifecycle via `WithInit`/`WithClean` hooks. This applies to any IDisposable shared across the scenario boundary (HttpClient, database connections, etc.).

---

### Lesson: Run code-review agent and explain-diff skill BEFORE committing — not after
- **Date:** 2026-03-31
- **Context:** The `using var` HttpClient bug, misleading RPS comments, and other issues in the load test code were only caught because the user manually ran a code review and sent findings one-by-one. Multiple built-in tools were available that should have caught these proactively.
- **Root Cause:** Skipped the pre-commit review step. Did not use any of the available analysis tools before pushing code.
- **Available tools that should have been used:**
  1. **`code-review` agent** — reviews staged/unstaged changes for bugs, security vulnerabilities, logic errors. Would have caught the `using var` use-after-dispose.
  2. **`dotnet-diag:optimizing-dotnet-performance` agent** — scans for ~50 .NET anti-patterns across async, memory, collections, I/O. Would have flagged the HttpClient lifecycle issue.
  3. **`explain-diff` skill** — PR summary & risk callouts (Curator guardrails, AppHost wiring, AI routing). Should run before every PR.
- **Fix:** Added mandatory pre-commit protocol below.
- **Prevention — Mandatory Pre-Commit Protocol:**
  1. **Before every commit:** Run `code-review` agent on staged changes.
  2. **For .NET code changes:** Run `dotnet-diag:optimizing-dotnet-performance` agent on modified files.
  3. **Before opening/updating a PR:** Run `/explain-diff` skill for risk callouts.
  4. **Never rely on the user to send individual review findings** — catch them proactively with the tools available.

## [2026-04-06] azd + Aspire azure.yaml: `host` must be `containerapp`, not `apphost`
- **What happened:** `azd up` and `azd infra gen` failed with "Aspire services must be configured to target the container app host at this time."
- **Root cause:** In azd's `importer.go`, when an Aspire AppHost is detected (`IsAspireHost: true`), the service config's `Host` field is checked against `ContainerAppTarget` (the string `"containerapp"`). If `host: apphost` is used instead, the check fails. Without any `services` section, azd falls back to looking for `infra/main.bicep`.
- **Fix:** Change `host: apphost` to `host: containerapp` in azure.yaml.
- **Prevention:** The correct azure.yaml for an Aspire project is:
  ```yaml
  name: bethuya
  services:
    app:
      language: dotnet
      project: AppHost/AppHost/AppHost.csproj
      host: containerapp   # NOT host: apphost
  ```

## [2026-04-06] EF Core auto-generated migration files violate IDE0161 (block-scoped namespace)
- **What happened:** `azd up` failed generating the Aspire manifest because `dotnet run --publisher manifest` built the Infrastructure project, which now contained the auto-generated Migrations directory. The generated `.cs` files use `namespace Foo { }` block syntax, violating `IDE0161` (enforced as error via `TreatWarningsAsErrors`).
- **Root cause:** `dotnet ef migrations add` generates C# files using block-scoped namespaces. There is no flag to emit file-scoped namespaces. These files are regenerated on every `dotnet ef migrations add`, so manual fixes get overwritten.
- **Fix:** Added to `.editorconfig`:
  ```
  [**/Migrations/**.cs]
  generated_code = true
  csharp_style_namespace_declarations = block_scoped:none
  dotnet_diagnostic.IDE0161.severity = none
  ```
- **Prevention:** Always add this `.editorconfig` rule before creating the first EF Core migration. It persists across all future migration additions without requiring manual intervention.

## [2026-07-25] BbFormFieldSelect<T> Options attribute vs child element syntax

- **What happened:** `AideProfile.razor` used `<Options>` as a child element inside `<BbFormFieldSelect>`, causing build error RZ10012.
- **Root cause:** `Options` is a component *parameter* of type `IEnumerable<SelectOption<T>>`, not a child element. It must be passed as a C# attribute value, not markup.
- **Fix:** `Options="@_genderOptions"` where `_genderOptions` is an `IReadOnlyList<SelectOption<string>>`. Constructor: `new SelectOption<string>(value, displayText)`.
- **Prevention:** Always define option lists as `IReadOnlyList<SelectOption<T>>` fields and pass via `Options="@field"` attribute. `@using BlazorBlueprint.Primitives` is required for `SelectOption<T>`.

## [2026-07-25] BbButton type="submit" fails at build — use native <button> for form submission

- **What happened:** `<BbButton type="submit">` caused CS0103: "The name 'submit' does not exist".
- **Root cause:** BB components don't support arbitrary HTML attributes. `type="submit"` is interpreted as a C# expression — `submit` is evaluated as a variable, not an HTML string.
- **Fix:** Use `<button type="submit" class="bb-button bb-button-default" ...>`. Native HTML button with BB styling classes works identically.
- **Prevention:** Never write HTML attribute names on BB component tags. For form submission, always use native `<button type="submit">`.

## [2026-07-25] EnsureCreatedAsync will not add new tables to an existing dev database

- **What happened:** Adding `AttendeeProfiles` table won't appear in existing dev databases — `EnsureCreatedAsync` is a no-op when the DB exists.
- **Root cause:** `EnsureCreatedAsync` only creates the schema on first run. It does not diff or alter an existing schema.
- **Fix:** Developers must drop and recreate their local dev database after adding new entities.
- **Prevention:** Every new `DbSet` should have an EF Core migration added. Note in PR description that existing dev DBs must be dropped. Long-term: replace `EnsureCreatedAsync` with `MigrateAsync`.
- **What happened:** CI E2E job (Playwright) failed with SQL error 18456 State 38 — `Login failed for user 'sa'. Reason: Failed to open the explicitly specified database 'BethuyaE2EDb'`. SQL Server was running; the database just didn't exist.
- **Root cause:** Deleting the Migrations folder (per no-migrations directive) made `GetPendingMigrationsAsync` return 0, so `MigrateAsync` was never called, so EF never created the database. The CI workflow also didn't run MigrationService — it started the backend directly, which can't create the schema.
- **Fix:** (1) Changed `MigrationWorker` from `MigrateAsync` to `EnsureCreatedAsync` — creates the database and all tables from the current EF model without any migration tracking. (2) Added a "Create E2E database schema" step in ci.yml that runs MigrationService (with the E2E connection string) before starting the backend API.
- **Prevention:** When no EF migrations exist, `MigrateAsync` is a no-op — it does NOT create the database. Use `EnsureCreatedAsync` for pre-migration / no-migration scenarios. `EnsureCreatedAsync` creates the DB + full schema from the model. Caveat: when migrations are eventually added at formal release, the existing `EnsureCreated`-provisioned database will need to be dropped/recreated (it has no `__EFMigrationsHistory` table).


## [2026-04-15] Sensitive onboarding cards must render truthful loading and load-error states

- **What happened:** The `/registration/social` LinkedIn URL WIP rendered the same "not connected yet" affordances before the saved social state had loaded, which made the page look disconnected even while the server roundtrip was still in flight.
- **Root cause:** The shared card layout reserved stable space for empty and connected states, but async hydration was still falling through to the default disconnected UI. That leaked the wrong story into a sensitive onboarding step and left connect actions clickable before the host had confirmed the saved state.
- **Fix:** Keep the card skeleton stable, but swap in explicit loading/error copy and disable OAuth/edit controls until the server has either hydrated the saved state or surfaced a blocking load error.
- **Prevention:** For async onboarding surfaces, never let loading reuse the disconnected state. Preserve layout rhythm with placeholders, but make status text truthful and gate primary actions until the saved state is known.

## [2026-04-15] Asymmetric onboarding cards need semantic tests, not symmetry assumptions

- **What happened:** The social onboarding step now gives LinkedIn more content and behavior than GitHub, so older “aligned cards” assertions were no longer the best regression net for the intended stacked layout.
- **Root cause:** The previous coverage was optimized for equal-height card rhythm and placeholder spacing, which is brittle once one card legitimately owns an extra field and longer copy.
- **Fix:** Assert stable DOM order, per-card ownership of the LinkedIn URL field, and provider-specific CTA/status copy instead of relying on visual symmetry assumptions.
- **Prevention:** When cards intentionally diverge, test the user-visible semantics each card owns and the reading order they appear in; leave pixel-perfect layout proof to screenshots, not unit-style render tests.

## [2026-04-15] Tall stacked onboarding cards need explicit continuation copy

- **What happened:** On shorter viewports, the taller LinkedIn card can push the GitHub card below the fold, so correct DOM order alone is not enough to tell users another required card still follows.
- **Root cause:** The stacked layout solved card asymmetry, but discoverability still depended on scroll affordance instead of durable visible copy.
- **Fix:** Add regression coverage for visible stack text that mentions GitHub and that it continues below, alongside the CTA gating tests.
- **Prevention:** When one stacked card can legitimately dominate the viewport, require an explicit continuation cue and test it semantically rather than relying on screenshots.


## [2026-08-04] Layer 2 integration test: RegistrationId Vogen value object serializes as plain Guid in JSON

- **What happened:** CurationRegistrantResponse.RegistrationId is a Vogen [ValueObject<Guid>]. When reading the curation dashboard JSON response in an integration test using JsonElement, the field is a plain GUID string, not a nested { "value": "..." } object.
- **Root cause:** Vogen generates a System.Text.Json.Serialization.JsonConverter attribute on value objects by default. The generated converter serializes/deserializes to the underlying primitive (Guid), not a wrapper object.
- **Fix/Takeaway:** In integration tests, JsonElement.GetProperty("registrationId").GetGuid() works directly for Vogen Guid value objects — no .GetProperty("value") nesting needed.
- **Prevention:** When writing integration tests against endpoints that return Vogen value objects in their response contracts, treat them as their underlying primitive type in JSON. Only add nesting if a custom converter explicitly wraps them.

## [2026-08-04] Layer 2 integration tests: POST /api/dev/curation/seed minimum reviewableCount is 26

- **What happened:** CurationSampleSeeder.SeedAsync uses Math.Clamp(reviewableCount, SandboxCapacity + 1, MaxReviewableRegistrants) where SandboxCapacity = 25. Passing ?reviewableCount=0 via query string results in 26 registrants being seeded (clamped to minimum). Minimal safe value for seeding just enough to get one registrant for a decision test: pass ?reviewableCount=26 explicitly.
- **Prevention:** When writing seeded integration tests for the curation endpoint, use ?reviewableCount=26 as the minimum. The seeder always creates 8 pre-selected + N reviewable + historical registrants; the selected ones come first in the dashboard Registrants list.

## 2026-10-05 — Community Graph implementation
- The existing ledger has no verification or structured graph targets. Do not infer project, chapter or mentorship ties from free-text evidence; introduce explicit metadata and default legacy records to unverified.
- BbInput defaults to OnChange. Graph search needs UpdateTiming.Immediate (JS-driven), confirmed from the installed 3.10.2 API documentation and covered by a render interaction test.
- Aspire resource descriptions can include secret-valued environment fields. Always project only resource name, state and URLs before returning diagnostic output.
- A fresh worktree needs restore; initial Aspire startup may time out during Copilot CLI download. Complete restore/build before retrying.


- Graph SVG and HTML nodes must share the same coordinate mapping: use preserveAspectRatio=none for a rectangular percentage-positioned stage.
- Joint relationship proof contains multiple members’ records. Preserve record ownership and filter Passport metrics to the selected member while retaining joint proof in the relationship view.
- Stop the affected Aspire resource before rebuilding a shared Razor dependency on Windows; running Web processes hold its output assemblies open.

- Approved feature references establish layout and information architecture; use the existing app's shared theme tokens for branding unless the user explicitly requests an app-wide visual rebrand.
- Brand surface tokens and categorical data colors serve different purposes. Preserve distinct graph/legend colors when applying app branding; check text and composited edge contrast instead of replacing every accent with the primary brand color.

- Re-discover Aspire resource ownership after interrupted work: localhost ports can be reused by another worktree. E2E graph focus fixtures must follow actual ledger edges (Community Portal connects to Maya, not David).

- Blazor E2E tests must await enabled actions and updated focus status before keyboard activation or resolving nodes after rerender. Opportunity titles can repeat across members; wait until the focused neighborhood renders before asserting a unique accessible-name locator.

- Normalize shared graph evidence in the response, not just within each edge. Keep community discovery independent of organizer-only consent. Clear tracked seed entities on retry replay. Browser screenshot setup must check toolbar state before toggling it.
## [2026-10-01] Validate deterministic UI independently when Aspire dependencies are unhealthy
- An unrelated EF `PendingModelChangesWarning` in the migration/backend startup path can keep the Aspire `web` resource behind its `WaitFor(backend)` gate even when the Web project and backend-independent pages compile correctly.
- Read `backend` and `migration-service` logs first, preserve the failure as evidence, then validate deterministic UI slices with the Web host directly instead of weakening migrations or masking the dependency failure.

## [2026-10-01] Never hand-write an EF migration without metadata and snapshot updates
- **What happened:** A hand-written `AddClaimTokenToEventArchiveOutbox` class had no generated designer metadata, so EF did not discover it and continued to report pending model changes.
- **Root cause:** The schema change was split between an undiscoverable migration and a rewrite of an already-published historical migration, leaving the migration chain ambiguous for clean and previously initialized databases.
- **Fix:** Restored the historical migration, regenerated a complete migration plus designer and snapshot, and made its SQL reconcile databases where `ClaimToken` is either absent or already present.
- **Prevention:** Generate migrations with `dotnet ef migrations add`, verify `has-pending-model-changes`, and test both clean-database and upgrade paths before changing published migration history.

## [2026-10-01] Microsoft Testing Platform does not accept VSTest logger arguments
- **What happened:** The first targeted E2E invocation ran zero tests because `--logger` is not supported by this repository's Microsoft Testing Platform runner.
- **Root cause:** The command used a VSTest CLI option even though the project uses `MSTest.Sdk`'s executable test runner.
- **Fix:** Re-ran with `--output Detailed`; all three targeted Playwright tests passed.
- **Prevention:** Use the runner's displayed options (`--output`, `--report-trx`) rather than VSTest-only arguments for this test project.

## 2026-09-21 — Import wizard scope correction
The original backend implementation deferred the organizer UI, but the PRD success criterion requires a non-technical organizer workflow. The `/imports` wizard was added as a follow-up, and the docs were corrected to describe the UI as implemented rather than out of scope.

## [2026-09-24] Distinguish zero-job workflow records from PR security failures
- **What happened:** GitHub showed repeated failures named `.github/workflows/security-scan.yml` for push events on the PR branch, while the PR's actual `Security` check passed.
- **Root cause:** The workflow-path records had zero jobs and zero check-runs on every observed commit, so they do not represent a gitleaks execution or a code failure. The checked-in workflow is pull-request-only, and the active PR security jobs completed successfully.
- **Fix:** No source or workflow change was made; classify the records as a pre-existing GitHub workflow-registration/history anomaly rather than PR-caused or transient runner infrastructure.
- **Prevention:** Always inspect event type plus job/check-run count before treating a workflow-path failure as a failed security scan; corroborate with the named PR check and repeated-run behavior.

- **BbFileUpload replacement:** `MaxFileCount` counts files already in the queue, so `MaxFileCount="1"` rejects every replacement ("Maximum 1 files allowed") and the old file silently stays selected. For single-file flows, omit `MaxFileCount` and rely on non-`Multiple` mode, which clears the queue before adding. Verify replacement with a bUnit `InputFile.UploadFiles` test that uploads twice.


- **Compositional BB selects need DisplayTextSelector whenever a value is preselected.** Items register their text only when the popover opens, so a closed select with a data-driven value (e.g. the default import template) renders the raw id. Map the value to its label with `DisplayTextSelector`.

- **NavMenu event context must parse query strings.** `ToBaseRelativePath` keeps `?query`, so `/imports?eventId=…` (and `/events/{id}?x`) was never recognized as an event route and event-scoped links vanished. Strip the query before splitting segments, and read `eventId` from it where the route carries it there.
- **Minimal API DbContext params in shared endpoint groups need `[FromServices]`.** Test hosts that don't register the DbContext otherwise fail endpoint metadata inference for the whole group ("Body was inferred").

- **Guard messages must render next to the action that triggers them.** An early-return validation guard in the import wizard wrote to a status region at the top of the page, so clicking 'Run validation' appeared to do nothing. Also, stale query IDs (e.g. `?eventId=` after a reseed) must show a visible notice instead of silently leaving the selection empty.

## [2026-10-01] Generated EF migrations can misclassify snapshot drift as a new column

- **What happened:** The Community Passport migration attempted to add `EventArchiveOutboxMessages.ClaimToken`, and the live Aspire database rejected it because the column already existed.
- **Root cause:** The table-creation migration already contained `ClaimToken`, but the model snapshot did not. EF therefore generated an `AddColumn` operation when the model later constrained the property to 32 characters.
- **Fix:** Replaced the invalid add/drop operations with reversible `AlterColumn` operations from `text` to `character varying(32)`, then verified the migration against the live Postgres resource.
- **Prevention:** Before accepting a generated migration, compare every unrelated operation against earlier migrations and run it through the real Aspire database; snapshot drift can compile cleanly while producing invalid DDL.

## [2026-10-01] Build and test gates must not share output files concurrently

- **What happened:** Running the full solution build and TUnit suite in parallel produced compiler file-lock failures and enough resource contention to trigger unrelated bUnit timeouts.
- **Root cause:** Both commands wrote the same project `obj` and `bin` outputs while the tests were loading those assemblies.
- **Fix:** Re-ran the TUnit suite and solution build sequentially; both completed cleanly.
- **Prevention:** Run build and test gates sequentially when they share project outputs. Parallelize only read-only validation such as diff checks.
## [2026-10-07] Security-sensitive read models must share the same identity boundary
- **What happened:** Replacing an insecure ownership join in the primary Passport read model left an alternate Community Journey projection independently querying registrations by mutable email.
- **Root cause:** Sibling read models implemented the same ownership concept separately and did not share the immutable member-identity boundary.
- **Fix:** Member-specific participation reads now use `Registration.CommunityMemberId` throughout Passport and Journey projections; profile email remains display and contact data only.
- **Prevention:** After security remediation, search all sibling read models and endpoints for the original join key, then rerun the security review against the complete attack surface.

## [2026-10-01] Fresh-database EF history probes can look like migration failures
- **What happened:** Aspire displayed an error-level `SELECT` against `__EFMigrationsHistory` even though EF caught the missing-table exception, applied every migration, and exited successfully.
- **Root cause:** On a fresh PostgreSQL database, the provider's migration-history existence probe reads the table and treats the expected undefined-table response as control flow; command logging still records that probe as an error.
- **Fix:** Execute the provider-generated `CREATE TABLE IF NOT EXISTS` history script before `MigrateAsync`, avoiding the exception-driven probe without suppressing genuine EF command failures.
- **Prevention:** Validate one-shot migration resources by exit code, terminal success log, and structured error logs. Test both fresh and existing databases, and never globally filter `RelationalEventId.CommandError` to hide an expected startup probe.

- Merging new privacy enums requires an explicit visibility allow-list, not exclusion of only the formerly most restrictive value. Reconcile granular discovery consent and parallel activity names at the graph/Passport boundary.

- New graph validation must not retroactively require structured targets on unverified legacy ledger inputs. Validate supplied targets independently of requiring them for verified records.

## 2026-10-17 - Security servicing pins
- AppHost restore traverses hosted projects: audit the complete graph, including MessagePack and XML cryptography, rather than only the first reported vulnerabilities.
- With central transitive pinning, ASP.NET Core 10.0.13 also requires Hosting.Abstractions and Options.ConfigurationExtensions pins at least 10.0.13; older central pins cause NU1109.
- In this environment parallel restore failed without diagnostics; single-node restore exposed the NuGet network restriction and actionable errors. Network-enabled restore succeeded.
- Before merging, main already pinned MessagePack 3.1.12 and XML cryptography 10.0.13. Preserve these newer upstream fixes instead of downgrading MessagePack to the minimum patched version.
- Merge validation encountered DLL locks from a backend running in this worktree. Preserve the running app during a Git-only merge and report the validation limit; final dependency restore passed.

## 2026-11-20 - Minimal API dependency binding
- Explicitly mark injected endpoint services with `[FromServices]` and request payloads with `[FromBody]` when adding routes to a shared endpoint group. Otherwise, apps/tests that do not register every unrelated service can infer a service parameter as a request body and fail endpoint startup before the route under test executes.

## 2026-11-20 - Outbox completion atomicity
- An EF execution strategy alone does not make multiple database operations atomic. When recording the external publication result, wrap the conditional outbox completion and event-state update in an explicit transaction inside the execution strategy, and test rollback when the event update fails.

## [2026-11-28] Local TUnit runs can be blocked by Windows Application Control
- **What happened:** After a clean Release build (0 errors, 0 warnings), running `--treenode-filter` against the test project failed: "An Application Control policy has blocked this file" for `TUnit.Core.dll`.
- **Root cause:** A machine-level Windows Application Control policy rejects unsigned test-host DLLs under `tests/*/bin`. Not a code defect.
- **Fix:** None applied; the policy was not bypassed. Tests must be run on a machine or CI runner where that policy allows the test host.
- **Prevention:** Report test execution status separately from build status. Do not claim tests pass when only the build succeeded.

## [2026-11-28] Editing a file with a large old_string can duplicate imports
- **What happened:** A replacement that re-included the file's first lines duplicated two `using` directives (CS0105) in ApprovalEndpoints.cs.
- **Fix:** Removed the duplicates; the build then passed.
- **Prevention:** Anchor edits on lines that are actually changing, and rebuild after every edit of a file with a using block.
