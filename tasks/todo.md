# Task Tracker

All work items must be added here **before** writing code (plan-first protocol).

## [2026-11-22] Resolve archive preservation and state review defects
- [x] Refuse unsupported YAML mappings/keys and preserve community multiline values; validate adoption identities within the actual provenance mapping.
- [x] Prevent retries from recreating closed proposals, refuse retained merged branches, and atomically reject stale publication-status refreshes.
- [x] Add fake-GitHub and SQLite regressions for replay, claims, stale refresh/completion/failure, adoption and branch decisions; the full Release TUnit suite passes 605/605. Broad contract migrations remain excluded; the separately approved dependency remediation is tracked below.
- [x] Preserve retry of a newly created publication branch after an older merged branch was retired; distinguish it by confirmed-preview/tree provenance and retain human-edit refusal. The new regression failed before the fix; all 25 adapter cases and 608/608 Release TUnit tests now pass, and the full Release build has zero warnings/errors.
- [x] Resolve newly arriving archive review findings: confirmation validates the fresh event projection inside its serializable transaction; pending historical confirmations are not acknowledged as current; markdown raw-HTML markers and ambiguous YAML keys/identity comments are handled conservatively; foreign Bethuya IDs are refused; successful PR references are ordered independently of the latest pending projection. Strengthened regression fixtures. Final Release TUnit passes 626/626 and single-node solution build has zero warnings/errors.

## Format

```
## [YYYY-MM-DD] Task Title
- **Status:** pending | in-progress | done | blocked
- **Agent/Owner:** (who is doing this)
- **Description:** What needs to be done
- **Acceptance:** How we know it's done
```

---

## Active Tasks

## [2026-12-10] Fix GitHub Actions missing workflow permissions alert (#1)
- **Status:** done
- **Agent/Owner:** Antigravity
- **Description:** Add explicit least-privilege `permissions` block (`contents: read`) to `.github/workflows/ci.yml` to resolve GitHub code scanning alert #1 (`actions/missing-workflow-permissions`).
- **Acceptance:** `.github/workflows/ci.yml` defines explicit top-level `permissions: contents: read`, and both `build-and-test` and `e2e` jobs only require `contents: read`.
- **Completion Evidence:** Inspected alert #1 via `gh api repos/HackerspaceMumbai/bethuya/code-scanning/alerts/1` (rule `actions/missing-workflow-permissions`, targeting `.github/workflows/ci.yml` lines 11–42) and verified all other workflow files in `.github/workflows/` already define top-level `permissions`. Added top-level `permissions: contents: read` to `.github/workflows/ci.yml` (covering both `build-and-test` and `e2e` jobs) and verified via `git diff` and file inspection.

## [2026-11-30] Address multiple-speaker PR feedback
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Triage and address PR #123 review findings across validation, planning, migration, editing, and archive publication; investigate the failing Build & Test check.
- **Acceptance:** Actionable feedback has regression coverage and a thread disposition; relevant builds and tests pass, changes are pushed, and remaining blockers are reported without merging.
- **Completion Evidence:** 711/711 Release TUnit tests, clean Release web build, no pending EF model changes, and targeted Playwright for .NET pass. Isolated browser/API-fixture checks preserve manual co-presented sessions through approval, keep edited lineups on refinement, and lock publication; screenshots retained in session artifacts. Archive snapshot-first projection and stale confirmation regressions are integrated. Final code review findings on legacy roles and extra Markdown columns were fixed; follow-up code review and performance review have no actionable findings. The unrelated CI timeout passed on its one rerun and is tracked in #124; new-head CI remains a GitHub handoff gate.

## [2026-11-30] Support multiple speakers per session
- **Status:** done
- **Agent/Owner:** Copilot (needs squad review)
- **Description:** Replace singular session speakers with validated owned JSON values, migrate legacy data, retain all imported/planner speakers, and support human speaker edits.
- **Acceptance:** Persistence, legacy parsing, validation and editor regressions pass; affected builds pass; commit without opening a PR.
- **Completion Evidence:** Debug/Release affected-project builds have zero warnings/errors; 672/672 Release TUnit cases pass. Targeted Playwright for .NET verifies add/remove, duplicate handles, field-level invalid state/error associations and actual keyboard focus; screenshot retained in session artifacts. PostgreSQL fixture verifies legacy metadata conversion, empty lists, reversible single-speaker downgrade and refusal to discard co-presenters. Precommit review finding on cancelled editor references was fixed; narrowed follow-up review is clean and performance review found no meaningful regression. The pre-existing fixed Aspire backend port required session-owned verification hosts on alternate ports, without touching other running checkouts.

## [2026-11-29] Address optional cloud integration review
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Correct planner resilience and curation unavailable responses, Cloudinary opt-in guidance, and incompatible E2E planner configurations.
- **Acceptance:** Focused endpoint and planner tests pass; both cloud-off and sample-enabled browser scenarios remain covered in separate runs.
- **Completion Evidence:** All 655 Release TUnit tests and 37 optional-resource graph cases pass. Fresh isolated Aspire Playwright runs passed the cloud-off and sample-planner scenarios and all six backend-dependent community acceptance/graph tests. Azure OpenAI request-path regressions exercise both resource-root and preconfigured API-base endpoints.
- **Additional review:** Verify bundled planner endpoint precedence, Azure OpenAI request paths, intentional AI-unavailable retry and circuit-breaker handling, missing Copilot CLI behavior, and sample E2E backend discovery.

## [2026-11-29] Make cloud resources optional for local development
- **Status:** done
- **Agent/Owner:** Neo (AppHost), Tank (runtime)
- **Description:** Default local cloud integrations to disabled with individual opt-ins; preserve publish behavior, keep optional AI out of core startup waits, and report unavailable AI without blocking manual event operations.
- **Acceptance:** TUnit graph/routing/endpoint regressions, affected builds, isolated Aspire backend/web readiness without Azure, and targeted web evidence. Deterministic planner samples remain explicitly opt-in.
- **Completion Evidence:** Neo's AppHost build has zero warnings/errors and 36 graph tests pass, including publish composition and residual-credential suppression. Tank's affected-project build has zero warnings/errors; all 643 TUnit tests pass. Final isolated cloud-off Aspire graph has no Foundry/planner resources; migration completes and backend/web/PostgreSQL/Keycloak/Scalar become healthy. Targeted Playwright for .NET creates a manual event and verifies actionable date/planner unavailable messages; screenshots are preserved in session artifacts. Explicit local sample returns a labelled five-block hybrid agenda; a standalone non-sample planner returns 503 without fabricated agenda fields. Review findings were resolved. No commit, Azure deployment, or changes to the other checkout's running instance.

## [2026-11-22] Protect event mutation endpoints
- **Status:** done
- **Agent/Owner:** Tank
- **Description:** Apply the existing organizer policy to the five specified event mutations and derive creation attribution from the authenticated stable subject, preserving authorized PUT behavior and public reads.
- **Acceptance:** Endpoint tests demonstrate unauthorized requests have no side effects, organizer/admin success, stable-subject handling, and public GET compatibility; run the bounded TUnit suite and stage the task files for independent review.
- **Completion Evidence:** Tank implemented commit `39cb6cb`; Morpheus independently verified organizer policy/claims attribution, the backend build and 569/569 tests. Later archive/dependency changes preserve the matrix in the full 605/605 Release run.

## [2026-11-22] Preserve archive Draft PR branch edits
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Replace forced PR-branch rewrites with fast-forward updates based on the observed PR head; refuse unconfirmed human tree edits and ready PRs with actionable resolution. Record generated tree provenance in commit messages and preserve confirmed-preview/idempotent retry safeguards.
- **Acceptance:** Fake GitHub tests protect README and unrelated-file branch edits, reject concurrent ref advances and ready PR updates, and retain deterministic branching and retries; repository tests pass; PR #68 stays Draft.
- **Completion Evidence:** Seven new fake-GitHub cases cover README/unrelated-file edits, non-fast-forward races, ready PRs before and during preparation, legacy heads without provenance, and retry after an applied ref update loses its response. Existing heads provide the base tree and parent; PATCH uses GitHub's `git/refs` endpoint with `force: false`. The bounded TUnit project passes 567/567, with no live archive writes.

## [2026-11-22] Bind archive publication to confirmed preview snapshot
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Fix stale Draft-PR branch detection by comparing actual branch file contents, persist the organizer-confirmed preview token in the outbox, pin preview reads to one target commit, and reject stale snapshots before GitHub writes with an actionable reconfirmation path.
- **Acceptance:** Changed projections update existing branches; unchanged retries remain idempotent; target changes after confirmation cause no branch/PR writes; reconfirmation can safely requeue the same projection; focused TUnit tests and the repository test suite pass.
- **Completion Evidence:** Existing-branch comparisons now use actual files; retries after branch update/PR-creation failure reuse the commit. The nullable confirmed-token column was added by migration; stale snapshots become failed without retry, and explicit reconfirmation resets the failed outbox item. Different-token confirmation while pending is rejected explicitly without disturbing active claims. Preview reads use one commit SHA. `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore -v minimal` passed 560/560; `dotnet ef migrations has-pending-model-changes` reported no pending model changes.

## [2026-10-23] Fix mentorship recommendation CTA mismatch
- **Status:** done
- **Agent/Owner:** Cursor
- **Description:** Greptile P2 — "Expand mentorship capacity" links to Immediate Decisions, which now only has Track Lead promotions. Retarget CTA to a surface where organizers can grow mentor capacity (Programs / Mentorship Circle).
- **Acceptance:** Recommendation action no longer points at Track Lead inbox; tests cover CTA/route alignment; CommunityCommandCenterTests pass. Do not push until asked.
- **Completion Evidence:** `rec-mentors` CTA → "Open Mentorship Circle" `/programs`. Regression test `DeterministicProvider_MentorshipCapacityRecommendation_RoutesToProgramsNotTrackLeadInbox`. CommunityCommandCenterTests 35/35.

## [2026-10-23] Command Center V9 — PR #66 post-fix residual reviews
- **Status:** done
- **Agent/Owner:** Cursor
- **Description:** Resolve remaining valid Greptile/CodeRabbit notes after e63c0a5: MAUI `evidenceDrawer.js`, Rina/Jordan decision↔Track Lead journey alignment, review-session focus return to opener, Home `_camelCase` fields, journey stage status as SR/visible text.
- **Acceptance:** MAUI index loads evidence drawer script; mentor decision content matches Mentor→Track Lead; card-opened review restores focus to that Review button; Home private fields use `_`; stages expose status text (not aria-label alone); focused Command Center tests pass. Do not push until asked.
- **Completion Evidence:** MAUI `index.html` loads `evidenceDrawer.js`. Decision copy + labels aligned to Mentor→Track Lead; Rina agreement test extended. Review focus returns to queue launch or card Review button. Home fields renamed `_camelCase`. Journey stages expose Completed/Current/Recommended/Upcoming text (SR for non-recommended). CommunityCommandCenterTests 34/34.

## [2026-10-21] Command Center V9 — PR #66 review must/should fixes
- **Status:** done
- **Agent/Owner:** Cursor
- **Description:** Address PR review must-fix (Skip, Graph view query, review dialog a11y, auth-reset state, insight ::deep) and should-fix (h1, journey a11y, reduced motion, Hacktoberfest year, Rina consistency, Programs empty/finally, data-test, drawer test, CSS comments, XML docs). Track aggregate→candidate review disaggregation as a future GitHub issue (not blocking).
- **Acceptance:** Skip advances without removing; Graph tabs follow `?view=`; review uses native dialog focus; auth reset clears drawer/review; insight styles apply; should-fix items landed; GitHub issue filed; tests pass locally. Do not push until asked.
- **Completion Evidence:** Must/should fixes applied locally (unpushed). Issue https://github.com/HackerspaceMumbai/bethuya/issues/67 filed for candidate-level review disaggregation. CommunityCommandCenterTests 32/32, CommunityGraphRenderTests 7/7.

## [2026-10-21] Command Center V9 — InteractiveServer hot-path perf
- **Status:** done
- **Agent/Owner:** Cursor
- **Description:** Fix High/Medium perf findings: decision resolve double-render + full-page re-render, leave-anim height collapse, Take/lambda/Where/string.Join allocs, drawer dual JS interop.
- **Acceptance:** Resolve removes a card with one Home re-render after leave; static V9 sections skip re-render via ShouldRender; CommunityCommandCenterTests still pass.
- **Completion Evidence:** Leave anim owned by ImmediateDecisionsQueue; Home RemoveAt once; ShouldRender on static sections; DecisionCard/JourneyCard avoid per-render lambdas; workspaces split + journey paths cached; `closeAndRestoreFocus` single interop. CommunityCommandCenterTests 30/30.

## [2026-10-21] Command Center V9 — Final refinement pass
- **Status:** done
- **Agent/Owner:** Cursor
- **Description:** Correct nav IA (Community / Insights / My Space / Organizer + Path Finder), demote Welcome vs Strategic Insight, strengthen decision evidence previews, readiness-first event workspaces, signal→journey linkage, visual Growth Journeys, tighter program cards. No new sections or batch approvals.
- **Acceptance:** Nav matches approved groups; Path Finder links to Opportunity Engine; insight dominates greeting; decision cards show WHY evidence; events lead with readiness; signals show journey/next/future; journeys are visual pathways; tests updated.
- **Completion Evidence:** Nav regrouped (Ledger before Topology/Graph; Path Finder under Organizer → `/opportunities`). Home order Insight → Decisions → compact `command-context`. Decision cards expose Evidence + Recommended action; event workspaces lead with readiness; signals show Journey/Next/Future; growth journeys use visual pathway rails. CommunityCommandCenterTests 30/30, OpportunityEngineTests 8/8.

## [2026-10-20] Command Center V9 — Evidence-Backed Community Leadership OS
- **Status:** done
- **Agent/Owner:** Cursor
- **Description:** Reshape the existing organizer homepage (`Home.razor` at `/`) and shared sidebar into the V9 nine-section leadership operating view: Strategic Insight, Immediate Decisions (HITL, no batch approve), Programs & Guilds, Event Workspaces, Leadership Signals, Member Growth Journeys with evidence drawer, Chapter Recommendations, and Chapter Health. Regroup nav into Operate / Community Graph / My Space / Administration. Extend the deterministic command-center projection; keep participation surface unchanged.
- **Acceptance:** Operating personas see the nine sections in order; no Approve All; guided review removes one decision at a time; growth journey drawer is a native dialog with focus return; `/programs` lists the same program projection; Community Graph reads `view=ledger|topology`; TUnit + Playwright coverage updated; participation personas unchanged.
- **Completion Evidence:** Rebuilt `Home.razor` with nine fixed sections; extended deterministic projection; added decision review session + growth journey evidence drawer (`<dialog>` + `evidenceDrawer.js`); regrouped `NavMenu`/`MainLayout`; added `/programs`; deleted unused V8 modules. CommunityCommandCenterTests 30/30, CommunityGraphRenderTests 6/6, NavMenuCurationRenderTests 6/6 passed.

## [2026-10-13] Fix ambiguous /community-graph route after Community Graph merge
- **Status:** done
- **Agent/Owner:** Cursor
- **Description:** PR #64 added `CommunityGraph` on `/community-graph` while `WorkspacePreview` still claimed the same route, crashing every Blazor circuit (including Home) with ambiguous-route `InvalidOperationException`.
- **Acceptance:** Only `CommunityGraph` owns `/community-graph`; workspace preview keeps the remaining placeholder routes; command-center unit/E2E expectations point at the real graph page; home loads without circuit errors after rebuild/restart.
- **Completion Evidence:** Removed `@page "/community-graph"` (and its preview definition) from `WorkspacePreview.razor`. Updated command-center unit + E2E expectations. WorkspacePreview tests 2/2 and CommunityGraphRenderTests 5/5 passed. Restarted AppHost from this worktree; Home and `/community-graph` load with no ambiguous-route / circuit errors in Aspire otel logs.

## [2026-10-12] Fix NU1109 central package downgrades after Aspire 13.6.1
- **Status:** done
- **Agent/Owner:** Cursor
- **Description:** Raise centrally managed package versions so Aspire.Npgsql.EFCore / Aspire.Hosting.Azure.AppContainers 13.6.1 and EF Core Design transitive floors no longer trigger NU1109.
- **Acceptance:** `dotnet restore` succeeds with no NU1109 package-downgrade errors.
- **Completion Evidence:** Bumped OTel 1.17.0, EF Core 10.0.12, Extensions.* 10.0.12, KeyVault.Secrets 4.11.1 in Directory.Packages.props. `dotnet restore` exit 0; previously failing AppHost/Backend/Infrastructure/MigrationService/Tests/IntegrationTests restored with no NU1109.

## [2026-10-07] Clear final Passport review and CI findings
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Resolve duplicate lifecycle static-analysis comments and replace the event archive hosted-service test's timing delay with completion-based synchronization after CI failed under runner load.
- **Acceptance:** Organizer Passport lifecycle guards remain disposal-safe without constant-condition findings; the hosted-service test waits for the actual publish event rather than a fixed delay; focused/full tests and solution build pass; all review threads are replied to and resolved.
- **Completion Evidence:**Removed redundant post-await `_disposed` conditions while retaining disposal safety through generation invalidation and the initial disposed guard. Replaced the hosted-service test's fixed delay with bounded synchronization on both persisted outbox completion and event archive URL. The formerly flaky test passes three consecutive Release runs; the CI-equivalent Release solution build and all 489 tests pass.

## [2026-10-07] Prevent stale organizer Passport actions
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Address the latest CodeRabbit review by preventing a previously loaded organizer Passport from exposing Champion actions after the route changes to a different member.
- **Acceptance:** Changing `MemberId` immediately disassociates the previous Passport and closes its action dialogs; stale or overlapping loads cannot overwrite the current member state; Champion mutations target only the successfully loaded matching member; focused render regression, affected tests, and solution build pass; the review thread is replied to and resolved.
- **Completion Evidence:**Organizer Passport loads now clear stale member state, cancel superseded reads, ignore out-of-order completions, and expose Champion actions only for a successfully loaded matching member. Award/revoke continuations are member-and-generation guarded so old requests cannot update or reload a newly selected member. Focused regressions cover navigation during both reads and mutations; all 489 TUnit/bUnit tests and the solution build pass.

## [2026-10-07] Normalize registration email ownership
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Address the post-commit Greptile review by normalizing submitted registration email whitespace before immutable member ownership comparison and persistence.
- **Acceptance:** A signed-in member registering with surrounding whitespace in their own email receives the correct `CommunityMemberId`; the stored registration email is trimmed; focused endpoint tests and the affected build pass; the review thread is replied to and resolved.
- **Completion Evidence:**The registration endpoint now trims the submitted email once and reuses it for profile lookup, immutable member comparison, and persistence. A TestServer regression verifies surrounding whitespace still links `CommunityMemberId` and stores the canonical email. The focused test, all 487 TUnit/bUnit tests, full solution build, correctness review, and .NET performance review pass.

## [2026-10-07] Remediate Community Passport security findings
- **Status:** done
- **Agent/Owner:** Copilot (privacy-sensitive backend fix; requires Squad security review)
- **Description:** Prevent mutable profile email from granting access to another member's registration-derived Passport history, and enforce organizer participation-sharing consent when projecting Passport connections.
- **Acceptance:** Passport registration ownership is anchored to immutable member identity rather than editable email; organizer views cannot receive stored or inferred connections for members who disabled organizer participation sharing; regression tests cover both exploit paths; affected tests and solution build pass.
- **Completion Evidence:**Added nullable `Registration.CommunityMemberId` with an indexed, set-null foreign key and migration; authenticated registration creation and simulation seeding now establish or repair that immutable link. Legacy Passport, unified Passport, directory signals, Community Journey, and co-attendee inference no longer establish member ownership through email. Organizer stored and inferred connections now require the target's `ShareParticipationWithOrganizers` consent. Security regression coverage includes mutable-email attempts across Passport and Journey plus both organizer connection paths. All 448 TUnit/bUnit tests pass, the full solution builds with 0 warnings/errors, and the final security verification found no unresolved high-confidence vulnerabilities.

## [2026-10-06] Correct Community Passport wireframe structure
- **Status:** done
- **Agent/Owner:** Copilot (working in Trinity's frontend domain; Squad capability: needs review)
- **Description:** Refactor the Community Passport into reusable section components and a wireframe-faithful primary journal column plus secondary context rail, while preserving existing APIs, permissions, interactions, Bethuya branding, and evidence semantics.
- **Acceptance:** CommunityPassport composition uses dedicated Hero, Participation Summary, Journey, Recommendations, Portfolio, Connections, Contribution Timeline, Participation Rhythm, and Privacy components; desktop keeps summary/journey/portfolio/timeline in the primary column and recommendations/connections/rhythm/supporting context in a secondary rail; mobile preserves reading order; centralized `--bethuya-*` tokens drive the dark editorial styling; human-readable attestations remain prominent; prohibited social/reputation/technical-ledger patterns are absent; bUnit/TUnit, full build, and live desktop/mobile Playwright verification pass. Performance and security reviews remain deferred until explicitly requested.
- **Completion Evidence:**The 674-line presentation monolith is now a 160-line composition host plus dedicated Hero, Summary, Journey, Recommendations, Portfolio, Connections, Timeline, Rhythm, Trust Context, and Privacy components. Desktop Playwright measured a 586px primary journal column and 304px secondary context rail with four required sections in each; 390px mobile had no horizontal overflow. Human-readable organizer, chapter, mentorship, and repository attestations replace technical ledger language; roles and recognition remain separately labeled; prohibited social/reputation patterns are absent. Owner sharing/privacy and organizer Champion/event-registration provenance flows pass live verification with zero browser console errors. All 444 TUnit/bUnit tests pass, the full solution builds with 0 warnings/errors, and screenshots are saved in session artifacts. Performance and security reviews were not run.

## [2026-10-06] Align Community Passport with evidence-first wireframes
- **Status:** done
- **Agent/Owner:** Copilot (Squad capability: needs review)
- **Description:** Restructure the shared member/organizer Community Passport into the continuous wireframe hierarchy while retaining Bethuya branding, application shell, existing APIs, member controls, organizer Champion workflow, and source-event navigation.
- **Acceptance:** The Passport presents identity and standing, verified communities, evidence-derived summary, living journey, What's Next, verified portfolio, connection summary, contribution highlights, participation rhythm, and member-controlled privacy as one integrated Bethuya page; roles and recognition remain distinct; provenance is prominent; no social/reputation mechanics or backend identifiers appear; member editing and organizer read-only behavior remain intact; bUnit/TUnit tests, solution build, and live Playwright visual verification pass. Performance and security reviews are explicitly deferred until requested by the user.
- **Completion Evidence:**The shared Passport now renders the full continuous evidence-first hierarchy inside the existing Bethuya shell and dark/gold brand; active pathways are prioritized while future tracks remain visible; member share, privacy, portfolio, export endpoint, and contribution provenance behaviors remain wired; organizer verification confirmed Champion controls, read-only member data, and event/registration links. Desktop and 390px Playwright checks reported no horizontal overflow, final screenshots are stored in session artifacts, all 444 TUnit/bUnit tests pass, the full solution builds with 0 warnings/errors, and the isolated seeded Aspire environment is running for manual verification. Performance and security reviews were not run, as requested.

## [2026-10-05] Link Passport contributions to source events
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Add navigable event provenance to event-backed Community Passport contributions so members can open the source event and organizers can open the event registration records directly from the contribution ledger.
- **Acceptance:** The versioned Passport contract carries an optional event ID, ledger and registration projections populate it, event-backed contribution cards render stable event links plus organizer-only registration links, non-event evidence stays unlinked, bUnit/TUnit regression coverage passes, and the solution builds without warnings.
- **Completion Evidence:**Event-backed ledger and registration contributions now carry `EventId`; contribution cards render accessible `View event` links and organizer-only `View registrations` links; canonical CSV export includes `event_id`; event metadata loading projects only title/date; 444 TUnit/bUnit tests pass; the full solution builds with 0 warnings/errors; `git diff --check` passes; and live Aspire/Playwright verification traversed Priya's organizer-view contribution to both the seeded event and registrations page.

## [2026-10-01] Redesign the Community Passport Phase 1 experience
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Deliver a production-ready member Community Passport from real Unified Participation Ledger data, including explainable community signals, deterministic story, multi-track journey, contributions and activity graph, verified and member-curated portfolio, consent-aware connections, opportunity history, expanded privacy/discovery controls, canonical portable export, and a narrow organizer directory/individual-passport surface.
- **Acceptance:** The unified member/organizer passport template is backed by permission-aware versioned APIs and durable Phase 1 models; derived signals and organizer-awarded Champion recognition always explain their evidence without scores; portfolio CRUD/order/pinning, consent controls, opportunity/relationship summaries, and canonical ZIP export work end to end; organizer directory access is role- and visibility-gated; targeted TUnit, bUnit, Aspire, and Playwright verification passes with visual proof and mandatory review gates completed.
- **Completion Evidence:**Full solution build succeeds with 0 warnings/errors; 444 TUnit/bUnit tests pass; `git diff --check` passes; isolated Aspire/Postgres probes verified the normalized-email migration, organizer directory, member detail and connection query, ledger-only Champion evidence selection, and award/revoke audit flow; desktop/mobile proof is preserved in the session artifacts; correctness and .NET performance review findings were remediated, including consent synchronization, metadata-preserving portfolio edits, active-award uniqueness/concurrency, pre-pagination visibility filtering, narrow directory projections, indexed literal email matching, directory batching, and bounded eligible co-attendee queries. This Squad task remains flagged for squad-member review before merge.

## [2026-10-05] Opportunity Engine MVP operational workspace
- **Status:** done
- **Agent/Owner:** Cursor Agent
- **Description:** Replace the `/opportunities` foundation stub with a full operational Opportunity Engine workspace. Wireframe guides IA and workflows; Bethuya Hackerspace/Command Center visual language; deterministic mock provider with client-side human-review actions (no new backend opportunity APIs).
- **Acceptance:** `/opportunities` renders Community Needs (default), Member Opportunities with detail panel, Risks & Interventions, Champion Pipeline, and Progression Pathways; governance badges visible; Approve only in sticky panel; TUnit/bUnit + targeted Playwright proof pass; NavMenu links to the workspace.
- **Evidence:** 466/466 TUnit tests pass including OpportunityEngineTests; Playwright OpportunityEngineFlowTests passes against Aspire `https://localhost:64278`; screenshot `artifacts/opportunity-engine-workspace.png`.

## [2026-10-05] Addressing Homepage load review findings
- **Status:** done
- **Agent/Owner:** Copilot Coding Agent
- **Description:** Address PR #61 feedback by logging unexpected Homepage projection failures and expressing cancellation-source ownership with a using declaration.
- **Acceptance:** The Homepage preserves its user-facing error state, records the underlying exception, disposes each cancellation source on every exit path, relevant tests pass, and both review threads are replied to and resolved.
- **Evidence:** Added structured error logging and a using declaration for each load's cancellation source; 461/461 TUnit+bUnit tests pass; code and performance reviews are clean.

## [2026-10-05] Constraining readiness status pills
- **Status:** done
- **Agent/Owner:** Copilot Coding Agent
- **Description:** Prevent touchpoint readiness status pills from overflowing narrow event-mode cards while preserving legibility and risk emphasis.
- **Acceptance:** Every readiness pill remains within its card at desktop and mobile widths; targeted bUnit/TUnit and Playwright checks pass.
- **Evidence:** Live browser geometry confirms all six pills remain within their card bounds; 461/461 TUnit+bUnit tests pass; targeted Playwright event-mode test passes.

## [2026-10-02] Making Homepage personas claims-driven
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Remove the manual Homepage role impersonation control, resolve a stable command-center audience from the authenticated claims principal, provide distinct deterministic experiences for Anish, Priya, Rohan, Maya, Farah, and Vikram, and preserve Strategic/Event mode behavior.
- **Acceptance:** All six personas have distinct documented user stories and visible homepage priorities; unknown identities use a safe role-derived fallback; TUnit/bUnit and Playwright verify the claims-driven experiences end to end; build, Aspire, and mandatory reviews pass.
- **Completion Evidence:**Added an issuer-bound development persona claim and claims-to-audience resolver without changing authorization roles; removed “View As”; implemented six distinct priorities and narratives; documented all six user stories and trust boundaries; 454/454 TUnit/bUnit tests, solution build, migration-service exit 0, and 3/3 targeted Playwright tests pass; security, code, and performance reviews completed with final review clean.

## [2026-10-02] Fixing curation-load cancellation disposal race
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Capture the curation availability cancellation token before awaiting authentication so superseded or disposed loads cannot access a disposed token source.
- **Acceptance:** Superseding a load while authentication is pending does not throw, only the current load queries availability, focused/full TUnit tests pass, and the review thread is resolved.
- **Completion Evidence:**Added a pending-authentication regression test and captured the token before the await; the full TUnit suite passes 440/440.

## [2026-10-01] Refreshing same-event curation availability
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Address the non-inline PR review finding by refreshing curation availability when navigation remains within the same event context.
- **Acceptance:** Returning from imports to another route for the same event re-queries availability and updates the Curation link; unrelated navigation does not add API calls; focused tests pass.
- **Completion Evidence:**Added a same-event imports-to-event regression test that ends on a non-curation route so link visibility depends on the latest availability response; the full TUnit suite passes.

## [2026-10-01] Documenting Homepage v3 command-center architecture
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Add durable product and architecture documentation under `/docs` covering the Homepage v3 ethos, Strategic/Event mode semantics, deterministic intelligence rationale, stable provider boundary, workspace-routing principle, migration bootstrap decision, and verification expectations; link it from the README.
- **Acceptance:** A dedicated document explains both current behavior and future integration seams without relying on task logs or PR context, and the README provides a discoverable link.
- **Completion Evidence:**Added `docs/HOMEPAGE_COMMAND_CENTER.md` and linked it from `README.md`; the document covers the 30-second operating questions, human-review ethos, operational mode hierarchy, module responsibilities, provider contract, future replacement rules, workspace boundaries, migration reliability decision, verification contract, and v3 non-goals.

## [2026-10-01] Addressing migration and E2E review follow-ups
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Use EF Core's provider-aware migration-history creation API and make Event Mode Playwright assertions independent of the system date.
- **Acceptance:** Migration-history bootstrap remains idempotent and concurrency-safe through the provider API; both command-center E2E tests explicitly select Event Mode; build, TUnit, fresh Aspire migration, and targeted Playwright checks pass; both review threads are replied to and resolved.
- **Completion Evidence:**Solution build passed with 0 warnings/errors; 438/438 TUnit tests passed; fresh Aspire migration-service finished with no `Failed executing` logs while backend/web became healthy; 2/2 Playwright tests passed after explicitly selecting Event Mode.

## [2026-10-01] Making command-center modes operational
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Make Strategic and Event modes materially change homepage hierarchy, deterministic content, operational metrics, approvals, event readiness detail, insight framing, and contributor prioritization.
- **Acceptance:** Event Mode promotes the attention queue and approvals, uses event-specific snapshot metrics, expands event readiness intelligence, and adapts insight/momentum content; Strategic Mode keeps insight and momentum primary; TUnit, build, Aspire, targeted Playwright, and visual screenshots verify both modes.
- **Completion Evidence:**Solution build passed with 0 warnings/errors; 438/438 TUnit tests passed; 2/2 targeted Playwright tests passed against fresh Aspire URL `https://localhost:52899`; migration-service finished successfully while backend/web became healthy; desktop Event/Strategic and mobile visual captures confirm the hierarchy shift. Pre-commit review findings for metric-label contrast, duplicate approval-rail coverage, and render-time enum allocations were resolved.

## [2026-10-01] Removing redundant profile switch condition
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Replace the exhaustive boolean switch arm flagged by PR #61 code quality review with direct profile property patterns.
- **Acceptance:** The profile redirect behavior remains unchanged, the relevant tests pass, and the review thread is replied to and resolved.
- **Completion Evidence:**The profile redirect switch now uses property patterns and the full TUnit suite passes 436/436.

## [2026-10-01] Addressing Homepage v3 review findings
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Resolve all actionable PR #61 feedback covering clock-driven mode selection, navigation correctness, BB scoped styling, accessibility semantics, exception handling, and E2E artifact paths; document and resolve inapplicable feedback.
- **Acceptance:** Every review thread receives a disposition and is resolved; deterministic clock tests, query/fragment routing coverage, full unit tests, build, fresh Aspire migration proof, and targeted Playwright tests pass; changes are committed and pushed.

## [2026-10-01] Removing false migration failure and updating PR branch
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Reconcile the Homepage v3 branch with current `main`, eliminate the fresh-database `__EFMigrationsHistory` probe that appears as a migration failure in Aspire, and preserve genuine migration error reporting.
- **Acceptance:** ✅ Fresh isolated PostgreSQL startup completes `migration-service` with exit code 0 and no error-level migration logs. ✅ Provider-specific migration history creation is idempotent and covered by TUnit. ✅ PostgreSQL, backend, and web become healthy. ✅ Command-center Playwright tests pass against the merged Aspire app. ✅ PR #61 is updated from current `main`.

## [2026-09-29] Clarify registration approval import workflow
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Make the import wizard explain that registration artifacts may arrive at request and approval stages, support partial approval-only updates by email, and avoid implicitly approving imports without an approval field.
- **Acceptance:** Render and service tests cover the organizer guidance, pending default, separate approval artifact update, and no duplicate registrations/members; documentation explains both combined and stage-specific exports. Verified all 393 tests pass; changes remain local for manual verification.

## [2026-09-28] Add empty event curation seed action
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Add a separate Development-only backend action, exposed under the Aspire backend resource actions, that creates a fresh event with no registrations or attendees for exercising registration/attendance import.
- **Acceptance:** Running the action creates exactly one event and no attendee/registration rows; existing curation sandbox seeding remains unchanged; tests and targeted builds pass.
- **Completion Evidence:**Backend build succeeded with 0 warnings/errors; `EmptyImportEventSeederTests` 1/1 passed and full unit suite 389/389 passed. AppHost build succeeded with 0 warnings/errors; after restarting Aspire, the backend is Running and the enabled `seed-empty-import-event` action is visible in its dashboard resource commands. The action is documented under import manual-testing instructions.

## [2026-09-24] Investigating PR #60 security workflow and review state
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Determine whether the failing `.github/workflows/security-scan.yml` runs are caused by PR #60, pre-existing workflow configuration, or transient infrastructure; inspect and classify current unresolved review feedback; apply only necessary surgical fixes and validate merge readiness.
- **Acceptance:** Failure classification is evidence-backed from GitHub run metadata and repository files; actionable review threads are fixed/resolved or explicitly classified; PR checks and local targeted validation are recorded.
- **Completion Evidence:**PR `Security` check, CodeQL, dependency review, vulnerable-package scan, build/test, and Squad CI are green on `e5a76eb`; the failing workflow-path runs are push events with zero jobs/check-runs across repeated commits; all 43 review threads report `isResolved=true`; no code fix was warranted.

## [2026-09-21] Address Greptile archive ordering and collision findings
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Prevent stale outbox projections and archive path collisions, make duplicate recovery transaction-safe, and preserve Vogen identifiers through the processor.
- **Acceptance:** Newer projections supersede older eligible work, archive paths include immutable event identity, unique insert races recover safely, build/tests pass, and every Greptile thread is replied to and resolved.

## [2026-09-21] Address archive outbox review findings
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Replace raw archive outbox identifiers with Vogen value objects, document public members, and normalize the migration namespace syntax.
- **Acceptance:** The infrastructure and targeted tests build cleanly with no warnings, and the review findings are resolved without changing archive behavior.

## [2026-09-13] Implementing durable event archive synchronization
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Replace synchronous GitHub publication with a transactional outbox, deterministic public archive projection, and resilient background processing while preserving existing archive contracts.
- **Acceptance:** Published event mutations commit without GitHub availability; an outbox message is persisted atomically; a hosted worker processes with durable leasing/backoff; generated projection is public-only and deterministic; targeted tests/build pass.

## [2026-08-08] Developer Testing Harness — Layer 5: Community Acceptance Test Harness
- **Status:** done
- **Completion Evidence:**
  - Branch: `indcoder-musical-spork`
  - Build: `dotnet build Bethuya.slnx --nologo` — 0 errors, 0 warnings
  - Integration: `tests\\Bethuya.IntegrationTests\\bin\\Debug\\net10.0\\Bethuya.IntegrationTests.exe --filter-uid <7 harness UIDs>` — 7/7 passed, 0 failed, 0 skipped
  - E2E: `BETHUYA_BASE_URL=https://localhost:7112 ASPIRE_BACKEND_URL=http://localhost:8080 dotnet test tests\\Hackmum.Bethuya.E2E\\Hackmum.Bethuya.E2E.csproj --filter "FullyQualifiedName~CommunityAcceptanceHarnessTests" --no-build` — 5/5 passed, 0 failed, 0 skipped
  - Screenshots: `artifacts\\layer5\\*.png`
  - Evidence: exact fixture-event lookup against `/api/events/slug/community-simulation-fixture`, seeded persona journey proof, curation auth gate proof, and exact event-row UI assertion
  - Review gates: thread-safe persona client caching, concurrency-safe seeding, falsifiable curation auth probe, and shared HttpClient mutation fixes verified
  - PR #57 remained on the existing harness branch; final SHA recorded in the handoff
- **Agent/Owner:** Squad Coordinator (Copilot, autopilot mode)
- **Description:** Implement Layer 5 acceptance test harness proving deterministic seeding from Layer 4 enables repeatable acceptance tests. Focus on persona persistence, auth boundaries, decision audit attribution, and structured log capture using existing APIs (Passport/Dashboard).
- **Surfaces:**
  1. `tests/Bethuya.IntegrationTests/CommunityAcceptanceHarnessFixture.cs` — typed helper for seeding orchestration and persona client provisioning; reuses `BethuyaAppFixture`; provides `SeedAsync()`, `GetPersonaClient()`, `GetPassportJourneyAsync()`, `GetDashboardReadModelAsync()`.
  2. `tests/Bethuya.IntegrationTests/CommunityAcceptanceHarnessTests.cs` — TUnit acceptance tests (7 tests in this class): deterministic seeding (all 6 personas, stable IDs), idempotency (zero new rows on reseed), journey/API persistence for the exact community-simulation fixture event, authorization boundaries (Farah→403, Vikram→200), and dashboard visibility.
  3. `tests/Hackmum.Bethuya.E2E/Tests/CommunityAcceptanceHarnessTests.cs` — Playwright E2E acceptance flow (5 tests): homepage/toolbar visibility, persona switching persistence across nav, Vikram/Farah curation auth probes, exact fixture event lookup + UI row match, persona screenshots.
  4. No new CLI commands or entry points (targeted `dotnet test` uses `--filter-uid` for TUnit and `--filter` for E2E).
  5. No new production code (tests-only layer leverages Layer 4 endpoints).
- **Constraints satisfied:** Reused Layer 4 seeding endpoint only; no new seeder/duplicated seed-curation; tested current models/APIs only (no Graph/Chapters/Projects/Mentorship); TUnit+Playwright per standards; Vogen/Refit/BB/EF-retry/auth/privacy rules honored; central package management preserved; no Layer 6 work.
- **Acceptance:** All Layer 5 TUnit tests pass against real Aspire/Postgres; all Layer 5 Playwright tests pass with `BETHUYA_BASE_URL` and `ASPIRE_BACKEND_URL` set; `dotnet build Bethuya.slnx` 0 warnings; screenshots captured under `artifacts/layer5`; PR #57 updated on the existing harness branch and pushed forward from remote tip `ca3cb75`.

## [2026-08-08] Developer Testing Harness — Layer 4: Deterministic Community Simulation Seeder
- **Status:** done
- **Agent/Owner:** Tank (implementation + tests), code-review + dotnet-diag:optimizing-dotnet-performance (review gates, run by Squad Coordinator)
- **Result:** Delivered on branch `indcoder-community-simulation-seeder` (commits `0693d88`, `fa29a9f`, `3722108`) targeting PR #53 (`indcoder-developer-persona-toolbar`). `CommunitySimulationSeeder.cs` idempotently provisions the six catalog personas (CommunityMember + Platform ExternalIdentity + 2-3 differentiated ParticipationLedgerEntry rows each), one shared fixture `Event` (dedup key: `Hashtag="community-simulation-fixture"`), and one `Registration` per persona against it. New endpoint `POST /api/dev/community-simulation/seed` requires `RequireOrganizer` and is Development-only. New AppHost command `seed-community-simulation` (impersonates Vikram via `X-Bethuya-Dev-Persona` header — documented dev-only trust boundary). Code review caught a real gap (no unique DB index backing Registration idempotency) — fixed with migration `20260808123745_RegistrationEventEmailUniqueness` (unique index on `Registration(EventId, Email)`) plus a verified re-query fallback. Final evidence: `dotnet build Bethuya.slnx` 0 warnings/0 errors; 334/334 unit tests passing (`Hackmum.Bethuya.Tests`); 16/16 real Aspire/Postgres integration tests passing (`Bethuya.IntegrationTests`), including seed-twice idempotency, Farah→403/Vikram→200, and passport/dashboard visibility proofs. `seed-curation`/`CurationSampleSeeder`/`/api/dev/curation/seed` left untouched (only a shared guard-comment line was extended to mention the new route). Layers 5/6 not started.
- **Description:** Add a *separate*, explicit development seed path for the six canonical development personas (Anish/Priya/Rohan/Maya/Farah/Vikram from `ServiceDefaults.Auth.DevelopmentPersonaCatalog`) that deterministically and idempotently persists `CommunityMember` + `ExternalIdentity` (Platform provider, subject = persona catalog `Subject`, e.g. `dev-persona-anish`) + a small differentiated `ParticipationLedgerEntry` history + a couple of `Event`/`Registration` rows per persona, reusing existing EF entities/repositories only (no new domain/read models). Must NOT touch/duplicate `seed-curation`/`/api/dev/curation/seed`/`CurationSampleSeeder`, must not duplicate the persona catalog, must not violate the `(CommunityMemberId, Connector, ProvenanceKey)` ledger uniqueness, and must not invent Graph/Chapters/Projects/mentorship-progression/CommunityLead/analytics/federation/SimulationDataset domains (issue #50 v2 out of scope).
- **Surfaces:**
  1. `src/Hackmum.Bethuya.Backend/Services/CommunitySimulationSeeder.cs` — new seeder service (mirrors `CurationSampleSeeder` structural conventions: primary-ctor DI, `[LoggerMessage]` structured summary log, narrow `CommunitySimulationSeedResult` record with created/existing/repaired counts + stable persona keys, no PII dumps).
  2. `src/Hackmum.Bethuya.Backend/Endpoints/DevelopmentEndpoints.cs` — add `POST /api/dev/community-simulation/seed` inside the existing `MapDevelopmentEndpoints` (Development-only guarded group), with `.RequireAuthorization(BethuyaPolicyNames.RequireOrganizer)` (new — the legacy curation seed route stays exactly as-is, unauthenticated, unchanged).
  3. `AppHost/AppHost/Commands/SeedCommandExtensions.cs` — add a new `seed-community-simulation` command alongside (not replacing) `seed-curation`, POSTing to the new endpoint. AppHost is Neo's exclusive-lock area per routing.md §9 — coordinate before editing.
  4. `src/Hackmum.Bethuya.Backend/Program.cs` — register `CommunitySimulationSeeder` via `AddScoped<>()`.
  5. `tests/Hackmum.Bethuya.Tests/Development/CommunitySimulationSeederTests.cs` (or `Services/` to match existing convention) — unit/characterization tests: fixture determinism, all six persona anchors present, catalog not duplicated, idempotent rerun (in-memory DbContext), preserves `CurationSampleSeeder` behavior (regression check import only, no edits).
  6. `tests/Bethuya.IntegrationTests/CommunitySimulationSeederFlowTests.cs` — real Aspire/Postgres integration test: seed twice → identical logical counts/stable persona identifiers; verify via `GET /api/community/passport/journey` (as each persona, using the existing `X-Bethuya-Dev-Persona` header) and `GET /api/community/passport/dashboard/read-model` (RequireOrganizer, as Vikram) that seeded data is visible through existing APIs — not just direct table checks; verify Farah (Attendee-only) gets 403 and Vikram (Organizer) succeeds on the new seed endpoint; verify endpoint absent/fails closed outside Development.
- **Constraints carried from parent prompt:** deterministic natural fixture keys/provenance markers (e.g. `ProvenanceKey = "sim-seed:{personaKey}:{ordinal}"`) over raw Guid literals; Vogen IDs only (no raw Guid/int primitives); EF retry-safe `Database.CreateExecutionStrategy().ExecuteAsync(...)` wrapping `BeginTransactionAsync` (mirror `ParticipationLedgerService.WriteAsync`); small reviewable dataset (6 personas × a few ledger/registration rows) — no Bogus, no 1000-member generation (that's optional Layer 6); repair-only-safe-missing-fixtures semantics on rerun (never overwrite arbitrary user data).
- **Acceptance:** All six persona anchors persisted & locatable by stable external key; rerun produces identical logical counts (no duplicate members/identities/ledger provenance); ledger uniqueness constraint never violated; unauthorized persona (Farah) → 403, authorized (Vikram) → success; endpoint fails closed outside Development; `seed-curation`/`/api/dev/curation/seed` untouched and still passing its existing tests; targeted TUnit unit tests + real `dotnet test tests/Bethuya.IntegrationTests` (Aspire/Docker/Postgres) + full `dotnet build Bethuya.slnx` all green; code-review + dotnet-diag:optimizing-dotnet-performance findings resolved; PR opened targeting `indcoder-developer-persona-toolbar` (PR #53), not main. Layers 5/6 explicitly out of scope for this PR.



## [2026-08-04] Perf follow-up — cache dev auth provider options
- **Status:** done
- **Agent/Owner:** Tank
- **Description:** Close the remaining dotnet performance review finding on Layer 2 by registering `BethuyaAuthOptions` with `Configure<T>` in both auth builder extensions, switching `DevelopmentAuthenticationHandler` from per-request raw configuration parsing to `IOptionsMonitor<BethuyaAuthOptions>`, and recording the learning/decision trail.
- **Acceptance:** `DevelopmentAuthenticationHandler` resolves `Authentication:Provider` via typed options instead of `IConfiguration.GetValue<string>()` per request, build stays at 0 warnings/0 errors, `tests\\Hackmum.Bethuya.Tests` stays green, history is updated, and the fix is committed/pushed on `indcoder-developer-identity-switching`.

## [2026-08-04] Developer Testing Harness — Layer 2: Developer Identity Switching Infrastructure (PR2)
- **Status:** done
- **Agent/Owner:** Tank (implementation + perf fix ✅), Morpheus (security review — ✅ approved with 2 fixes: CSRF drive-by guard + open-redirect guard, plus a self-found defense-in-depth env guard), Neo (architecture review — ✅ approved, 8/8 checklist items pass), Switch (integration test — ✅ written and independently executed 9/9 by coordinator), code-review built-in (✅ 2 findings, both fixed by Morpheus), dotnet-perf built-in (✅ 1 moderate finding fixed by Tank, 1 info-level FrozenDictionary note deemed not worth applying)
- **Description:** Implement trustworthy end-to-end persona identity propagation for Development+Provider=None only: a fixed allowlisted persona catalog in ServiceDefaults (Anish/Priya/Rohan/Maya/Farah/Vikram with existing roles only), Backend construction of claims from an allowlisted persona key (never trusting arbitrary caller claims), a Web SSR persona cookie + Backend persona header, a `DevPersonaPropagationHandler` attached to every Backend Refit client, Web persona selection endpoint, Backend identity-diagnostic endpoint, structured auth logs, TUnit unit tests (catalog/principal, unknown-key fail-closed, environment/provider isolation, Web principal, Refit propagation, policy differences), and an Aspire/Postgres integration test proving Farah→403 vs Vikram→success on an organizer-gated endpoint plus a Decision record reflecting the selected persona. No toolbar, seeder, new roles, manual role override, or v2 domains. Base branch `indcoder-developer-auth-review` (PR #51), not main.
- **Acceptance:** Persona catalog + catalog-driven principal construction; Backend never trusts caller-asserted roles; unknown/malformed persona key fails closed (does not escalate to admin); default (no persona selected) preserves existing fixed dev-admin characterization tests; mechanism inert outside Development+Provider=None; Refit clients (Event, ImageUpload, PlanningCycle, Profile, CommunityPassport, Registration, Curation) all carry the selected persona key; a Decision-producing endpoint records `DecidedBy` from the selected persona, not the fixed dev admin; targeted TUnit suites and both project builds pass; code-review + dotnet performance review findings resolved; Anvil evidence produced; PR opened targeting `indcoder-developer-auth-review`.

### Deliverable completion status (Tank — 2026-08-04)

1. ✅ `ServiceDefaults/Auth/DevelopmentPersona.cs` — immutable record created
2. ✅ `ServiceDefaults/Auth/DevelopmentPersonaCatalog.cs` — 6 personas, TryGet case-insensitive, cookie/header name constants (`bethuya-dev-persona` / `X-Bethuya-Dev-Persona`)
3. ✅ `DevelopmentAuthenticationDefaults.cs` updated — `CreatePersonaPrincipal()` + `CreateUnknownPersonaPrincipal()` added alongside unchanged `CreatePrincipal()`
4. ✅ `DevelopmentAuthenticationHandler.cs` rewritten — three-way resolution (no-persona→legacy / known-key→catalog / unknown-key→fail-closed), IHostEnvironment+IConfiguration injection, structured logging via LoggerMessage.Define
5. ✅ `DevelopmentAuthenticationStateProvider.cs` updated — per-request via IHttpContextAccessor, no longer static cached
6. ✅ `DevPersonaPropagationHandler.cs` created — DelegatingHandler that propagates persona cookie as request header on all 7 Refit clients
7. ✅ `DevPersonaEndpointExtensions.cs` created — `GET /dev/persona/{key}` (set) + `GET /dev/persona/clear` (clear), dev+Provider=None only, HttpOnly/SameSite=Lax cookie
8. ✅ `Program.cs` (Web) refactored — `ConfigureBackendAuth` adds `DevPersonaPropagationHandler` to all 7 Refit clients in dev mode; `MapDevPersonaEndpoints()` called
9. ✅ `DevelopmentEndpoints.cs` (Backend) updated — `GET /api/dev/identity` diagnostic endpoint added
10. ✅ TUnit tests — `DevelopmentPersonaSwitchingTests.cs` (26 tests, incl. 7 added by Morpheus for CSRF/open-redirect) + `DevelopmentEndpointGuardTests.cs` (3 tests) covering catalog, principal shape, three-way resolution, Farah-vs-Vikram policy proof, env/provider isolation, StateProvider per-request, PropagationHandler, CSRF guard, open-redirect guard, and Production/Staging/Development env-guard behavior. All 321 unit tests pass (0 regressions).
11. ✅ `.squad/decisions/inbox/` — `tank-persona-fail-closed-default.md`, `morpheus-persona-security-review.md`, `neo-persona-architecture-review.md`, `switch-persona-integration-test.md`, `tank-perf-ioptions-fix.md` — decision trail recorded for Scribe merge
12. ✅ `docs/development-authentication.md` — "Superseded by Layer 2" note added and re-confirmed accurate after all review fixes
13. ✅ Full Aspire+Postgres integration test — `tests/Bethuya.IntegrationTests/DevelopmentPersonaSwitchingFlowTests.cs` (5 tests: Farah→403, Vikram→auth-gate 404, Vikram decision→DecidedBy=vikram@bethuya.dev, Farah/Vikram identity diagnostics). **Independently executed by coordinator against live Docker/Aspire/Postgres containers: 9/9 passed** (2 full runs, ~52-61s each). Docker was confirmed available (v29.6.2 client, Desktop 4.84.0 server) — this is real execution evidence, not build-only.
14. ✅ Morpheus security review — APPROVED WITH FIXES. Round 1: found+fixed missing defense-in-depth env guard on `MapDevelopmentEndpoints` (commit `95b7234`). Round 2 (after coordinator relayed code-review's findings): fixed CSRF drive-by cookie-plant vulnerability (`Sec-Fetch-Site` guard → 403) and open-redirect via `returnUrl` (`IsLocalUrl()` + `Results.LocalRedirect()`) in commit `181ef4a`, adding 7 new tests. Neo architecture review — APPROVED, 8/8 checklist items pass, no blocking findings. code-review (built-in) — found the 2 defects above, both fixed by Morpheus (author Tank locked out per reviewer-rejection protocol). dotnet-perf (built-in) — 1 moderate finding (per-request `IConfiguration` string-parse instead of `IOptions<T>`) fixed by Tank in commit `95f6e6e`; 1 info-level `FrozenDictionary` note for the 6-entry catalog deemed not worth applying (reviewer's own assessment).

**`DecidedBy` path:** `CurationEndpoints.cs` line ~136 already derives `DecidedBy` from `user.FindFirst("email")`. Once the Backend authenticates as a named persona, `DecidedBy` automatically reflects the persona email (e.g. `vikram@bethuya.dev`). No changes to `CurationEndpoints.cs` required — confirmed by code trace, and confirmed empirically by the integration test's Decision assertion.

**Build status:** ServiceDefaults ✅ · Bethuya.Hybrid.Web ✅ · Hackmum.Bethuya.Backend ✅ · Hackmum.Bethuya.Tests ✅ (321/321, 0 failures, 0 warnings) · Bethuya.IntegrationTests ✅ (9/9, real Aspire+Postgres execution)

**Exit-gate confirmation:** ✅ Persona changes observable in Backend auth (`/api/dev/identity`) · ✅ policy decisions differ Farah (403) vs Vikram (success) · ✅ Refit carries selected key across all 7 clients (Event, ImageUpload, PlanningCycle, Profile, CommunityPassport, Registration, Curation) · ✅ structured logs identify selected subject (no sensitive data) · ✅ a Decision record (`DecidedBy`) identifies the selected persona · ✅ no switched call executes as fixed `dev-user-001`/`dev@bethuya.local` · ✅ mechanism inert outside Development+Provider=None (guarded at endpoint mapping, handler resolution, and propagation handler). PR #52 opened targeting `indcoder-developer-auth-review` (not main).

## [2026-08-04] Developer Testing Harness — Layer 3: Developer Persona Toolbar (PR3)
- **Status:** done
- **Agent/Owner:** Trinity (frontend implementation), Switch (bUnit + E2E), Morpheus (security review), Neo (architecture review), code-review + dotnet-perf built-ins
- **Description:** Add the minimal development persona toolbar on top of the already-proven Layer 2 switching infrastructure. `DevPersonaToolbar.razor` in `Bethuya.Hybrid.Web/Components/Dev/` (Web-only, not shared RCL), rendering all 6 allowlisted personas from `DevelopmentPersonaCatalog` (no duplication), showing the active display name/email/subject/effective auth roles via `<AuthorizeView>`, and driving persona selection exclusively through the existing Layer 2 secure endpoint (`GET /dev/persona/{key}?returnUrl=`) via a native `<button>` calling `NavigationManager.NavigateTo(url, forceLoad: true)` (full server reload, existing CSRF + local-redirect validation — no cookie planting, no bypass; a plain `<a href>` was tried first but is intercepted by Blazor's enhanced navigation and never reaches the server — see lessons.md). Visibility is gated by a DI marker (`IDevPersonaToolbarFeature`) registered only when `Authentication:Provider=None && Environment=Development` (mirrors the exact condition used to register the Layer 2 endpoints), not by a cosmetic Razor `@if` alone. Wired into `Components/App.razor` as its own `@rendermode="InteractiveServer"` island. Explicitly excludes: simulation seeding, persona signals as local state, manual role override, quick actions, destructive reset (no clear/reset button), new roles, v2 domains.
- **Acceptance:** `DevPersonaToolbar.razor` renders `data-test="dev-persona-toolbar"`, `persona-selector`, `persona-{anish,priya,rohan,maya,farah,vikram}`, `active-persona`, `active-persona-role` on native wrapper elements only (never directly on Bb components); bUnit `DevPersonaToolbarRenderTests.cs` covers all 6 personas, active identity/roles, visibility (incl. negative case for Production/real-provider), and BB unknown-parameter runtime safety — 5/5 pass; E2E test (`DevPersonaAuthorizationFlowTests.cs`) switches to Farah via the toolbar, confirms hard-reload persistence via the SSR-rendered identity, confirms the organizer-gated `/curation/{eventId}` page returns HTTP 403 for Farah (a top-level `[Authorize]`-decorated Blazor Server page is denied at the ASP.NET Core middleware tier, not via client-rendered "not authorized" text — see lessons.md), then switches to Vikram and confirms HTTP 200 plus the expected data-loading business error, with 4 Playwright screenshots captured to `artifacts/`; targeted TUnit/bUnit + E2E + solution build pass; PR opened targeting `indcoder-developer-identity-switching` (PR #52), not main.

## [2026-08-04] Developer Testing Harness — Layer 1: Developer Authentication Review (PR1)
- **Status:** done
- **Agent/Owner:** Copilot CLI (Neo/Morpheus review boundary)
- **Description:** Characterization-only layer of the approved Bethuya Developer Testing Harness PR stack. Document the current dev auth path (Browser → Web `DevelopmentAuthenticationStateProvider` → Refit clients (no token attached when `Provider=None`) → Backend `DevelopmentAuthenticationHandler` → ASP.NET authorization policies) and the fixed `dev-user-001` / `dev@bethuya.local` admin-everything defect. Record the proposed future persona-boundary decision in `.squad/decisions/inbox/`. Extend TUnit coverage to characterize (not change) current fixed-principal behavior and the environment/provider fail-closed guard. Add an integration test exercising the Backend-observed identity/authorization outcome via the existing Aspire fixture, scoped to what the current architecture actually supports. Do NOT implement persona switching, toolbar, seeder, new roles, or v2 domains.
- **Acceptance:** `docs/development-authentication.md` added; `.squad/decisions/inbox/copilot-dev-persona-auth.md` added; `DevelopmentAuthenticationBoundaryTests.cs` added with fixed-principal/policy characterization tests; `Bethuya.IntegrationTests/DevelopmentAuthenticationFlowTests.cs` added (Backend-direct scope documented — full Web→Refit path infeasible without persona-switching infra); targeted TUnit tests pass and both projects build; code-review and .NET performance review run with findings resolved; PR opened targeting `main` explaining this is characterization-only with no persona switching implemented.

## [2026-08-01] Implement observability framework foundations
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Implement the first observability framework slice by reusing `ServiceDefaults` for shared telemetry/resource metadata, extending planner-agent trace tags, adding health endpoint compatibility aliases, and updating project docs for portability/security/performance guardrails.
- **Acceptance:** Shared telemetry/resource defaults and health endpoint aliases are in code, planner invocation telemetry carries `gen_ai`/`mcp` tags with existing bounded trace persistence, focused tests cover the new behavior, and README/docs explain the observability contract.

## [2026-07-31] Build recommendation audit foundation (PR6)
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Add a shared recommendation-and-evidence schema across planner/curator/reporter outputs, introduce initial member-growth opportunity recommendations plus weekly community briefing drafts under explicit human approval boundaries, and reuse planning-cycle style invocation-audit metadata patterns for these broader AI recommendation flows.
- **Acceptance:** Shared recommendation/evidence contracts are available to planner/curator/reporter responses, organizer-only backend endpoints can draft and approve member-growth/weekly-briefing recommendations with persisted audit payloads and explicit pending/applied human-review status, and focused TUnit coverage validates schema shape, audit metadata persistence, and role-gated flows.

## [2026-07-31] Build opportunity engine foundation (PR4)
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Evolve curation fairness/capacity/candidate scoring into a generalized opportunity engine foundation by adding volunteer role definitions, shift-assignment rules, and conflict detection seams while reusing existing fairness budget heuristics and organizer curation workflow surfaces.
- **Acceptance:** Curation dashboard contracts include opportunity engine outputs (roles, shifts/rules, conflicts, candidate suggestions), backend fairness service produces these outputs from existing curation signals and fairness dimensions, organizer-curator authorization is enforced on curation surfaces, and focused TUnit coverage validates opportunity engine behavior plus role-gated endpoint access.

## [2026-07-31] Apply PR3 rubber-duck hardening in stacked PR4
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Implement the deferred PR3 rubber-duck feedback in participation ledger flows by resolving write attribution via `ExternalMemberKey` identity links, tightening dedupe scope to avoid cross-member collisions, and adding an ingestion authorization seam suitable for connector/webhook principals.
- **Acceptance:** Participation writes resolve each entry to the correct member via linked external identities (with deterministic fallback), dedupe uniqueness is scoped by member+connector+provenance, ingestion endpoints enforce a dedicated connector-ingestion policy, and focused tests cover the new behavior.

## [2026-07-31] Build connector and participation ledger foundation (PR3)
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Add external connector abstractions (Luma/Eventbrite/Meetup/GitHub/Forms/Discord) with reusable sync/webhook contracts, introduce a normalized participation ledger + member timeline projection seam, and expose backend APIs/services for ingesting normalized participation entries and reading timeline data while reusing current orchestration/retry/provenance conventions.
- **Acceptance:** Connector and normalization contracts exist in Core, participation ledger persistence is added via EF model/config/migration, backend endpoints/services can ingest normalized entries and return member timeline projection, shared Refit contracts are wired for the new endpoints, and focused TUnit coverage validates normalization + timeline behavior.

## [2026-07-31] Build Bethuya vNext community foundation
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Introduce the first Bethuya vNext foundation slice by adding community-member identity primitives, external identity linking, jurisdiction-aware passport privacy/residency metadata, and an initial Community Passport experience that reuses existing attendee profile and registration data instead of rewriting current event flows.
- **Acceptance:** CommunityMember and ExternalIdentity are persisted with safe defaults, the backend exposes authenticated Community Passport read/update endpoints backed by existing profile/registration data, the web app surfaces a Community Passport page, and targeted tests cover projection/privacy behavior.

## [2026-07-23] Stabilize Azure Postgres deployment password
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Prevent Aspire/azd Azure deployments from rotating the containerized Postgres password between provision and deploy steps by threading a stable `Parameters__postgres_password` value through the workflow and deployment guidance, and document the one-time existing-environment password reset/sync requirement.
- **Acceptance:** Azure deployment guidance and workflow both require the same stable Postgres password parameter for provision/deploy, and the repo documents that existing initialized databases must either be reset or updated to the configured password before the new workflow can succeed.

## [2026-07-22] Bridge Aspire parameters to hosted Key Vault secrets
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Implement a repeatable AppHost pattern that preserves existing local Aspire parameter names while provisioning canonical `--` Key Vault secret names for hosted environments without `ParameterResource`/`AzureKeyVaultSecretResource` naming collisions.
- **Acceptance:** ✅ AppHost now uses `AddSecret(name, secretName, parameter)` through `AddBridgedSecret(...)`, giving each hosted secret a collision-safe internal resource name while keeping canonical `Cloudinary--*` and `SocialConnections--*` Key Vault names. ✅ Cloudinary env var injection is local-only so hosted environments rely on Key Vault + managed identity. ✅ Hosted config mapping now translates `--` to `:` via `DoubleHyphenSecretManager`. ✅ `dotnet build AppHost\\AppHost\\AppHost.csproj -v minimal` and `dotnet test tests\\Hackmum.Bethuya.Tests\\Hackmum.Bethuya.Tests.csproj -v minimal` passed. ✅ `aspire deploy --publisher manifest` advanced through resource graph generation without the previous `ParameterResource`/`AzureKeyVaultSecretResource` collision and stopped only at expected non-interactive unresolved-parameter prompting.

## [2026-07-20] Harden Cloudinary AppHost parameter defaults
- **Status:** in-progress
- **Agent/Owner:** Copilot CLI
- **Description:** Make the restored Cloudinary AppHost parameters safe for both local optional-use flows and Azure publish by adding explicit empty local defaults, retaining `secret: true` on the credential parameters, and keeping hosted Cloudinary resolution on Key Vault instead of plaintext container environment variables.
- **Acceptance:** `AppHost/AppHost/appsettings.json` provides empty defaults for all three Cloudinary parameters, `AppHost/AppHost/AppHost.cs` uses `secret: true` on the Cloudinary credentials, Cloudinary env vars are scoped to local backend startup only, and targeted AppHost validation passes.

## [2026-07-20] Remove redundant web Cloudinary env wiring
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Remove the Cloudinary environment variable injection from the AppHost `web` resource because the current web host only calls the backend image-upload API and does not bind or use Cloudinary configuration directly.
- **Acceptance:** ✅ `AppHost/AppHost/AppHost.cs` no longer sets `Cloudinary__CloudName`, `Cloudinary__ApiKey`, or `Cloudinary__ApiSecret` on the `web` resource. ✅ `dotnet build AppHost\\AppHost\\AppHost.csproj -v minimal` passed.

## [2026-07-20] Restore AppHost Cloudinary wiring
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Restore Cloudinary parameter ownership in AppHost, provide the values to the backend as environment variables, and seed the same three values into the AppHost-managed Key Vault resource for hosted deployments.
- **Acceptance:** ✅ `AppHost/AppHost/AppHost.cs` declares the Cloudinary parameters again. ✅ `backend` now references `Cloudinary__CloudName` / `Cloudinary__ApiKey` / `Cloudinary__ApiSecret` through AppHost. ✅ Publish-mode Key Vault receives `Cloudinary--CloudName` / `Cloudinary--ApiKey` / `Cloudinary--ApiSecret`. ✅ `dotnet build AppHost\\AppHost\\AppHost.csproj -v minimal` and `dotnet test tests\\Hackmum.Bethuya.Tests\\Hackmum.Bethuya.Tests.csproj -v minimal` passed.

## [2026-07-19] Address PR 29 review comments
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Evaluate Copilot and CodeRabbit feedback from PR #29 on top of GitHub `main`, resolve valid lifecycle validation, URL normalization, retry-safe import count, and image upload error mapping comments.
- **Acceptance:** Valid PR review comments are either fixed or documented as non-actionable, targeted TUnit coverage proves the behavior, and the affected backend tests pass.

## [2026-07-19] Document event lifecycle and cover uploads
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Update README and relevant docs for the event lifecycle management expansion, Sessionize/GitHub integration behavior, and Cloudinary cover upload configuration/failure handling.
- **Acceptance:** README and relevant docs describe the current feature set, local configuration expectations, secure upload behavior, and validation/runbook guidance.

## [2026-07-19] Improve cover upload unavailable handling
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Make cover-image upload failures actionable when Cloudinary is not configured, avoiding generic UI errors and noisy retry behavior where possible.
- **Acceptance:** Upload attempts without Cloudinary credentials show a clear unavailable/configuration message, do not mask the backend ProblemDetails payload, and targeted tests pass.

## [2026-07-19] Fix event save without Cloudinary config
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Prevent event draft/publish saves from failing when Cloudinary credentials are not configured and no cover image upload is being used.
- **Acceptance:** Event create/update can save without a cover image in local development, direct image upload attempts still fail clearly when Cloudinary is unavailable, and targeted tests pass.

## [2026-07-19] Evolve event management lifecycle
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Extend the current basic event creation flow into a lifecycle-driven event management domain with session provenance, asset governance, Sessionize ingestion, GitHub publishing, lifecycle orchestration ports, schedule-change resilience, and UI/API contract updates. Teams and Luma concrete adapters are deferred behind ports.
- **Acceptance:** Lifecycle transitions are validated and tested; event/session persistence supports lifecycle, provenance, integration references, and asset state; Sessionize ingestion and GitHub publishing have concrete, idempotent implementations; Teams/Luma remain safe no-op ports; APIs/Refit contracts expose the new workflows; relevant TUnit and targeted UI checks pass.

## [2026-06-30] Implement Key Vault-first secret architecture
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Move hosted secret resolution to Azure Key Vault via Managed Identity, remove deployment-time secret propagation paths from AppHost/AZD/GitHub workflow, add fail-fast non-development startup validation, and document end-to-end secret lifecycle + local development flow.
- **Acceptance:** ✅ Backend/web now load Azure Key Vault only outside Development through `DefaultAzureCredential`. ✅ Startup now fails fast in hosted mode when required config keys or required Key Vault secret names are missing. ✅ AppHost secret parameter propagation for Cloudinary/AI/social auth was removed and both hosted apps now receive least-privilege Key Vault access (`KeyVaultSecretsUser`). ✅ `azure-deploy.yml` no longer propagates application secrets through workflow env. ✅ `docs/security/secrets-management.md` documents architecture, inventory, rotation, and incident response. ✅ `dotnet build Bethuya.slnx -v minimal` and `dotnet test tests\\Hackmum.Bethuya.Tests\\Hackmum.Bethuya.Tests.csproj -v minimal` passed.

## [2026-06-30] Harden backend startup DB bootstrap
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Run backend development-time migration and pending image-upload schema bootstrap inside a single execution strategy with a fresh scoped `DbContext` per retry attempt.
- **Acceptance:** `Program.cs` creates a fresh scoped context inside the execution-strategy delegate, both DB bootstrap steps run inside the same retry boundary, and backend file diagnostics remain clean.

## [2026-06-30] Harden planning-cycle persisted identifiers
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Reject oversized `WorkItemId` at the planning-cycle API boundary and bound provider-controlled persisted identifiers in `PlanningCycleService` so planner metadata cannot overflow constrained database columns.
- **Acceptance:** Draft endpoint returns validation errors for `WorkItemId` values longer than 100 characters, `PlanningCycleService` normalizes `ResponseId`/`AgentName`/`AgentVersionTag` before persistence, and focused endpoint/workflow tests pass.

## [2026-06-30] Bound persisted planning trace metadata
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Centralize and bound persisted `TraceParent`/`CorrelationId` values in `PlanningCycleService` so required audit placeholders and trace context strings never exceed the database column limits.
- **Acceptance:** `PlanningCycleService` normalizes persisted trace metadata through shared helpers/constants, missing-traceparent fallback stays within 200 chars, and focused workflow coverage proves the persisted audit record remains valid.

## [2026-06-30] Make forwarded-header hop limit configurable
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Replace the hard-coded forwarded-header `ForwardLimit = 1` assumption in `Bethuya.Hybrid.Web` with standard configuration-backed settings so deployments with multiple trusted proxy hops can override safely.
- **Acceptance:** `Program.cs` reads `ForwardedHeaders:ForwardLimit` with a safe default, `appsettings.json` documents/provides the default value, and touched files remain diagnostics-clean.

## [2026-06-09] Fix Postgres filtered index SQL
- **Status:** done
- **Agent/Owner:** Codex
- **Description:** Fix SQL Server bracket syntax left in EF model configuration that causes Npgsql `EnsureCreatedAsync` to fail while creating filtered indexes.
- **Acceptance:** ✅ Filtered index metadata uses Postgres-compatible SQL. ✅ SQL Server raw-SQL pattern search found no remaining provider-specific EF configuration. ✅ Backend and migration service builds pass with isolated output folders.

## [2026-06-09] Refactor backend and migration service for Postgres
- **Status:** done
- **Agent/Owner:** Codex
- **Description:** Replace remaining SQL Server EF Core/Aspire wiring in Hackmum.Bethuya.Backend infrastructure and Bethuya.MigrationService with Postgres-compatible packages, DI, and schema bootstrap SQL.
- **Acceptance:** ✅ Backend and migration service reference Postgres provider packages. ✅ Infrastructure and migration worker use Aspire/Npgsql DbContext registration. ✅ Pending image upload bootstrap SQL is Postgres-specific and provider-guarded. ✅ Integration fixture uses Npgsql + Respawn Postgres adapter. ✅ `dotnet build` passed for backend, migration service, and integration tests using isolated output folders. ⚠️ Direct AppHost build was blocked by an existing `Bethuya.Hybrid.Shared` obj-file lock; integration-test build compiled AppHost successfully through its project reference.

## [2026-05-28] Fix live curation split-pane scrolling
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Use live browser inspection to fix the remaining curation layout issue where the queue/profile panes expand with their content instead of scrolling independently.
- **Acceptance:** ✅ The document no longer owns the curation scroll (`scrollHeight == clientHeight`). ✅ The Fairness Budget and decision tray stay visible around the bounded workbench. ✅ Live Playwright inspection proves the queue list scrolls independently (`scrollTop` changes with content taller than the viewport) and the profile detail pane scrolls independently after selecting a registrant. ✅ `dotnet build src\Bethuya.Hybrid\Bethuya.Hybrid.Web\Bethuya.Hybrid.Web.csproj --no-restore -v quiet` and `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore -v quiet` passed (184/184).

## [2026-05-28] Fix fixed workbench scrolling
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Replace remaining page-level scrolling behavior by making the curation workbench itself fixed between the Fairness Budget rail and decision rail.
- **Acceptance:** ✅ `.workbench-grid` is now `position: fixed` with `top: var(--curation-topbar-height)` and `bottom: var(--curation-tray-height)`, so the browser page cannot scroll queue/profile together. ✅ Increased top rail height variables so the queue/profile panes start below the full Fairness Budget. ✅ Restarted Aspire `web`. ✅ `dotnet build src\Bethuya.Hybrid\Bethuya.Hybrid.Web\Bethuya.Hybrid.Web.csproj --no-restore -v quiet` passed. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore -v quiet` passed (184/184).

## [2026-05-28] Fix curation scroll container regression
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Fix the regression where the queue/profile still scrolled together by correcting the fixed-rail shell box model and adding regression coverage for the split scroll containers.
- **Acceptance:** ✅ `.curation-shell` now uses `box-sizing: border-box` so reserved top/bottom rail padding stays inside the viewport height instead of creating page-level scroll. ✅ Added a CSS regression test for bounded curation scroll panes. ✅ Restarted the Aspire `web` resource. ✅ `dotnet build src\Bethuya.Hybrid\Bethuya.Hybrid.Web\Bethuya.Hybrid.Web.csproj -v minimal` passed. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj -v minimal` passed (184/184).

## [2026-05-28] Make curation panes scroll independently
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Keep the selected registrant card visible in the left queue while scrolling the right profile details by making the queue and profile panes independent scroll containers.
- **Acceptance:** ✅ `.curation-shell` now prevents page-level scrolling between the fixed rails, `.workbench-grid` is bounded to the remaining viewport height, `.queue-list` owns left-pane scrolling, and `.detail-stack` owns right-pane scrolling. ✅ Restarted the Aspire `web` resource. ✅ `dotnet build src\Bethuya.Hybrid\Bethuya.Hybrid.Web\Bethuya.Hybrid.Web.csproj -v minimal` passed. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj -v minimal` passed (183/183).

## [2026-05-28] Fix Fairness Budget CSS isolation
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Fix the top rail still appearing in normal document flow by ensuring fixed positioning applies to a native element scoped by the page CSS, not only to the Blazor Blueprint card root.
- **Acceptance:** ✅ Wrapped the Fairness Budget `BbCard` in a native `.curation-topbar` section and moved the Blueprint card styling to `.curation-topbar-card`, so fixed positioning is applied by the page-scoped CSS. ✅ Restarted the Aspire `web` resource after clearing the locked process. ✅ `dotnet build src\Bethuya.Hybrid\Bethuya.Hybrid.Web\Bethuya.Hybrid.Web.csproj -v minimal` passed. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj -v minimal` passed (183/183).

## [2026-05-28] Restore curation fixed rails
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Fix the regression where the Fairness Budget still vanished while scrolling and the bottom decision tray disappeared after the scroll-container change.
- **Acceptance:** ✅ Replaced fragile sticky behavior with viewport-fixed top and bottom rails. ✅ Restored reserved top/bottom spacing so content scrolls under the pinned Fairness Budget and decision tray without hiding them. ✅ `dotnet build src\Bethuya.Hybrid\Bethuya.Hybrid.Web\Bethuya.Hybrid.Web.csproj -v minimal` passed. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj -v minimal` passed (183/183).

## [2026-05-28] Make fairness budget sticky
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Keep the Fairness Budget visible while scrolling the curation workbench so selecting registrants in the queue shows immediate top-bar impact context.
- **Acceptance:** ✅ Updated `.curation-topbar` sticky behavior with explicit sticky inset and higher z-index/layering so it remains pinned above scrolling content. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj -v minimal` passed (183/183). ✅ `dotnet build src\Bethuya.Hybrid\Bethuya.Hybrid.Web\Bethuya.Hybrid.Web.csproj -v minimal` passed.

## [2026-05-28] Fix fairness sticky follow-up
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Address the follow-up where the fairness budget still scrolled out of view by making the curation shell itself the scroll container and binding the workbench to available viewport height.
- **Acceptance:** ✅ `.curation-shell` now uses fixed viewport height with internal vertical scrolling, and `.workbench-grid` now uses `flex: 1; min-height: 0;` to keep the top bar pinned while content scrolls beneath it. ✅ `dotnet build src\Bethuya.Hybrid\Bethuya.Hybrid.Web\Bethuya.Hybrid.Web.csproj -v minimal` passed. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj -v minimal` passed (183/183).

## [2026-05-28] Rework selection-driven fairness budget
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Update the curation top bar to match the requested Fairness Budget model: Core/Gender/First Timer/Underrep, Diversity/Geo/Lang/Edu/Inclusion, Cohort Health/Org/Reliability. It should show current cohort state by default and reveal deltas, chip glow, and affected/unaffected emphasis only after selecting a registrant.
- **Acceptance:** ✅ The top bar is grouped as Core, Diversity, and Cohort Health with Gender, First Timer, Underrep, Geo, Lang, Edu, Inclusion, Org, and Reliability chips. ✅ Deltas are hidden until a registrant is selected; selection reveals deltas, affected glow, and unaffected dimming. ✅ Regression coverage, `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj -v minimal`, `dotnet build src\Bethuya.Hybrid\Bethuya.Hybrid.Web\Bethuya.Hybrid.Web.csproj -v minimal`, and `dotnet build AppHost\AppHost\AppHost.csproj -v minimal` pass.

## [2026-05-28] Subdue neutral curation impact copy
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Align queue-card impact copy with the wireframe by keeping green treatment only for positive fairness deltas and muting the "No positive fairness delta" state.
- **Acceptance:** ✅ Queue cards now apply `impact-line positive` only when there is a positive fairness delta and `impact-line subdued` for neutral/no-positive copy. ✅ Regression coverage asserts the subdued class for no-positive-delta text. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj -v minimal` passed (183/183) and `dotnet build src\Bethuya.Hybrid\Bethuya.Hybrid.Web\Bethuya.Hybrid.Web.csproj -v minimal` passed.

## [2026-05-28] Add curation gender core chip and click feedback
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Match the wireframe more closely by adding the missing Gender chip as the first Core metric without exposing per-registrant gender, and improve the queue-card click microinteraction so the active registrant clearly drives the projection/detail state.
- **Acceptance:** ✅ Gender appears first in the Core metric row as a k-anonymized aggregate signal derived from consented profile data, without exposing per-registrant gender. ✅ Clicking a registrant sets `aria-pressed`, highlights the selected card, shows "Projection live", and updates the projection banner/detail state. ✅ Regression coverage passed with `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj -v minimal` (182/182), plus web and AppHost builds.

## [2026-05-28] Align standout with organizer-marked contribution
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Ensure curation only presents a registrant as a standout when an organizer explicitly marked a past meetup contribution as standout; high intent, fairness lift, or attendance history alone should use a different label.
- **Acceptance:** ✅ Added an explicit `OrganizerMarkedStandout` signal and surfaced it as `HasOrganizerStandoutContribution` in curation profile summaries. ✅ Backend recommendations and the queue badge only show Standout when that organizer-marked contribution exists. ✅ Regression coverage proves no-history positive candidates use Strong new, while organizer-marked returning candidates use Returning standout. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj -v minimal` passed (180/180), `dotnet build src\Bethuya.Hybrid\Bethuya.Hybrid.Web\Bethuya.Hybrid.Web.csproj -v minimal` passed, and `dotnet build AppHost\AppHost\AppHost.csproj -v minimal` passed after clearing running resource locks.

## [2026-05-28] Enforce oversubscribed curation seed data
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Ensure the dev curation seeder always creates more mock registrants than the sandbox venue capacity so the generated event actually requires curation, even when a low reviewable count is requested.
- **Acceptance:** ✅ Seeder clamps requested reviewable registrants above venue capacity, so even low requests generate a curation-worthy oversubscribed event. ✅ Regression coverage proves low requests still create more reviewable registrants than capacity. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj -v minimal` passed (176/176).


## [2026-05-26] Add Show Agent Timeline overlay
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Add a toggle to Event Detail timeline that overlays agent planning intelligence, including energy levels, track balancing, and pacing decisions on each timeline block.
- **Acceptance:** ✅ `Show Agent Timeline` toggle appears in the timeline header. ✅ Enabling it adds visible energy, track-balance, and pacing-decision overlays to blocks. ✅ Default timeline remains clean when disabled. ✅ Dark-theme compatibility is preserved. ✅ Shared project build passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-26] Enhance timeline continuity and duration scaling
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Strengthen the Event Detail schedule timeline so it reads as a continuous event flow, with stronger vertical connection, subtle gradient flow line, duration-aware block spacing, and updated type colors (talk blue, workshop purple, break neutral).
- **Acceptance:** ✅ Timeline axis is visually stronger and continuous with a subtle gradient flow line. ✅ Block spacing/height reflects session duration via per-block CSS variables. ✅ Type colors match the requested mapping: talk blue, workshop purple, break neutral. ✅ Dark-theme compatibility is preserved. ✅ Shared project build passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-26] Refactor Refine Schedule into actionable steering panel
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Convert Event Detail refinement chips from passive local notes into actionable planner steering controls that show inline applying state, append conversational prompts, and invoke the planner with constraints.
- **Acceptance:** ✅ Shorten/add-networking/rebalance chips invoke planner generation with steering constraints. ✅ Inline `Applying: ...` status appears during execution. ✅ Add networking is sent as a schedule-modifying constraint. ✅ Chips disable during generation/published cycles. ✅ Shared project build passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-26] Add visual diff highlights to agent-generated schedule blocks
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Mark newly generated and updated Event Detail timeline blocks after planner drafts with visible tags, accent borders/glow, and insertion animation so users can immediately see the agent's impact.
- **Acceptance:** ✅ New blocks show a `New` tag and glow. ✅ Modified blocks show an `Updated` tag and accent border. ✅ Generated insertions animate using the existing timeline entrance/reveal motion. ✅ Previous schedule state is compared before applying a redraft using stable block IDs. ✅ Shared project build passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-26] Add Agent Reasoning layer to timeline blocks
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Add per-block reasoning metadata to Event Detail timeline cards, including why each block was placed there, its role in the event flow, and a compact visual indicator such as optimized/balanced.
- **Acceptance:** ✅ Each timeline block renders accessible expandable reasoning metadata. ✅ Reasoning includes flow role and placement rationale, including early keynote and talk-to-workshop continuity cases. ✅ Compact optimized/balanced indicators are shown on cards. ✅ Dark-theme-compatible CSS added. ✅ Shared project build passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-26] Consolidate Agent Console cycle context metadata
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Remove the separate Cycle Context card from Event Detail and move Cycle ID, Thread ID, and agent status into compact metadata badges in the Agent Console header. Preserve the existing `planner-cycle-meta` selector on the new inline metadata container.
- **Acceptance:** ✅ Agent Console header contains cycle/thread/status metadata. ✅ Separate Cycle Context card is removed. ✅ `planner-cycle-meta` remains on the inline metadata container. ✅ Shared project build passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-26] Make Event Detail Agent Console feel live while drafting
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Enhance the Event Detail Agent Console drafting flow with progressive "Planner is generating schedule..." state, animated dots, intermediate reasoning steps, and incremental typing messages before the planner API result is applied. Preserve the existing planner lifecycle and selectors.
- **Acceptance:** ✅ Draft CTA uses the existing generating state while the console shows live planner activity. ✅ Planner messages type in incrementally with a caret. ✅ Intermediate reasoning steps render (`Analyzing constraints...`, `Balancing session types...`, `Optimizing flow for engagement...`) with active/completed states. ✅ Subtle delay simulation precedes the planner API call without changing the backend contract. ✅ Reduced-motion handling disables new animations. ✅ Build: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal` — 0 errors, 0 warnings.

## [2026-05-26] Add micro-interactions to Event Detail for perceived responsiveness
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Add (1) explicit "Generating draft…" CTA state, (2) shimmer skeleton loaders in timeline while `isAiDrafting && sessions empty`, (3) CSS-only entrance transitions on new timeline blocks, (4) `is-new-block` reveal highlight on AI-generated cards cleared on interaction, (5) `timeline-is-updating` overlay when re-drafting over existing sessions. Respect `prefers-reduced-motion`. Preserve all data-test selectors and lifecycle behavior.
- **Acceptance:** ✅ ai-draft-btn shows "⏳ Generating draft…" while drafting. ✅ Skeleton renders in middle panel under `data-test="timeline-skeleton"` when `isAiDrafting && sessions empty`. ✅ New AI blocks have `is-new-block` card-shell class set from `_newlyGeneratedBlockIds`; cleared on edit/move/delete/approve/clear-all. ✅ `event-flow-item` entrance animation plays on new DOM nodes. ✅ `prefers-reduced-motion` block disables all animations. ✅ Build: 0 errors, 0 warnings.

## [2026-05-26] Add Agent Session status bar to Event Detail page
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Add a compact horizontal `Agent Session` status bar above the three-column schedule editor. Show shortened PlanningCycle ID (8 hex chars, or `no cycle`), truncated ConversationId (12 chars), and agent status (`idle` / `generating` / `completed` / `locked`) with an animated pulse during generation. Use monospaced pills, accent colors, and dark-mode-compatible theme tokens. Preserve all existing selectors and lifecycle behavior.
- **Acceptance:** ✅ Status bar renders above schedule-editor grid with `data-test="agent-session-status"`. ✅ Cycle pill (`data-test="agent-session-cycle-id"`), Thread pill (`data-test="agent-session-thread-id"`), Status pill (`data-test="agent-session-agent-status"`) all present. ✅ Animated pulse present only during `isAiDrafting`. ✅ All required selectors preserved. ✅ Build: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal` — 0 errors, 0 warnings.

## [2026-05-26] Improve Event Detail visual hierarchy — AI-first command center
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Make agent CTA primary/accented and full-width in Agent Console; add icon pill to "Proposed by Agent" badge; subdue timeline CRUD icons to utility weight; accent agent-driven elements (console header, thread, review insights, focus block) with restrained luminous primary color. Preserve all selectors, lifecycle behavior, dark mode.
- **Acceptance:** ✅ Draft CTA full-width + clearly accented (`ai-draft-cta` with primary gradient border/glow, inner button stretched to 100%). ✅ ProposedByAgent renders as `.status-badge-proposed-by-agent` icon pill with 🤖 prefix in both page header and Agent Console badge. ✅ Session CRUD buttons muted to `opacity: 0.38` at rest, restore to full on row hover/focus-within (`session-actions`). ✅ Agent Console card has primary accent border + glow (`agent-console-card`); header has accent underline rule (`agent-console-header`); Planner Insights panel has accent border (`agent-reasoning-card`); Review card header has accent left-edge strip (`review-card-header`). ✅ All required selectors preserved. ✅ Build: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal` — 0 errors, 0 warnings.

## [2026-05-26] Replace JSON schema display with structured review insight cards
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** In the Human Review section of `EventDetail.razor`, replace any raw JSON/schema-first display with structured insight cards (Objectives → blue bullet list, Constraints → yellow warning cards, Risks → red list with mitigation highlights, Next Actions → checklist). Keep raw JSON accessible via a collapsible `View Raw Schema` toggle hidden by default. Preserve all selectors, lifecycle behavior, dark mode, and right-side Agent Reasoning panel.
- **Acceptance:** ✅ New `data-test` selectors added: `review-insights`, `review-raw-schema-toggle`, `review-raw-schema-viewer`, `review-insight-objectives`, `review-insight-constraints`, `review-insight-risks`, `review-insight-next-actions`. ✅ All required selectors preserved. ✅ Raw schema collapsible (`_showRawSchema` bool + `ToggleRawSchema()`). ✅ Build: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal` — 0 errors, 0 warnings.

## [2026-05-26] Refactor left panel into interactive Agent Console
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Refactor the AI Planner / Agent Interaction left panel in `EventDetail.razor` into a live Agent Console. Move "Draft Schedule with AI" to prominent primary button at panel top; replace static planner card with conversational thread showing user+agent messages; add typing indicator when `isAiDrafting`; add Refine Schedule inputs (organizer constraints + target duration, UI-state only); add prompt chips (shorten event, add networking block, rebalance sessions) that update local thread state; keep refined command-center aesthetic compatible with existing timeline pass and dark mode.
- **Acceptance:** ✅ All required data-test selectors preserved (`schedule-editor`, `session-card`, `add-session-btn`, `ai-draft-btn`, `planner-cycle-meta`, `approve-btn`, `publish-btn`, `start-new-cycle-btn`). ✅ New selectors added: `agent-console-thread`, `refine-inputs`, `prompt-chips`, `chip-shorten-event`, `chip-add-networking`, `chip-rebalance`. ✅ Existing lifecycle behavior (draft/approve/publish/reload/start-new-cycle/clear-all/add/edit/move/delete) unchanged. ✅ `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal` passed — 0 errors, 0 warnings.

## [2026-05-26] Refine event detail schedule into event-flow timeline
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Transform only the middle Event Detail schedule panel from stacked cards into a stronger left-axis vertical timeline while preserving planner lifecycle behavior and required `data-test` selectors.
- **Acceptance:** ✅ Timeline uses a left-aligned time axis with start/end alignment, deterministic review focus (first non-break block, else first block), and type-safe accents for talk/workshop/break/other. ✅ Existing draft/approve/publish/reload/start-new-cycle/clear-all/add/edit/move/delete behavior and required selectors are preserved. ✅ Validation passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-25] Refactor event detail planner into agent-console layout
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Refactor `EventDetail.razor` so the planner flow uses a cohesive three-column command-center layout: agent interaction and cycle context on the left, a dominant timeline agenda editor in the center, and readable reasoning insights from planner JSON on the right.
- **Acceptance:** ✅ `EventDetail.razor` now uses a responsive three-column agent-console layout with a dominant timeline agenda editor, left-side Planner/User thread and cycle context, and right-side readable constraints/rationale/risks insight cards instead of raw JSON/schema tabs. ✅ Preserved planner draft, approve, publish, reload, start-new-cycle, clear-all, add/edit/move/delete session actions and required `data-test` selectors. ✅ Updated E2E coverage to assert readable Planner insights and absence of raw JSON UI. ✅ Validation passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`; `dotnet build .\tests\Hackmum.Bethuya.E2E\Hackmum.Bethuya.E2E.csproj --no-restore -v minimal`. ✅ Live Aspire visual proof captured at `artifacts\event-detail-agent-layout.png`.
  
## [2026-05-26] Redesign curation intelligence workbench
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Rework `/curation/{eventId}` to align much more closely with the curation intelligence wireframe using Blazor Blueprint-first composition, minimal page CSS, and real backend/shared contract support for the richer decision panels.
- **Acceptance:** ✅ The curation page now follows the provided command-center wireframe more closely with a sticky fairness top bar, metric clusters, a split queue/detail workbench, selected-attendee intelligence panels, and a sticky human decision bar. ✅ The implementation uses Blazor Blueprint cards, inputs, selects, buttons, badges, and Lucide icons, with page CSS constrained to the split-pane shell and wireframe-specific visual treatments. ✅ `dotnet build src\Bethuya.Hybrid\Bethuya.Hybrid.Web\Bethuya.Hybrid.Web.csproj -v minimal`, `dotnet build AppHost\AppHost\AppHost.csproj -v minimal`, and `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj -v minimal` passed.

## [2026-05-26] Add curation seed command
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Add a dev-only backend seed flow plus an Aspire dashboard command so organizers can generate a fresh curation sandbox event with about 50 varied registrants and historical attendance edge cases.
- **Acceptance:** ✅ Backend exposes a dev-only curation seed action, AppHost surfaces the backend seed command, the seed creates a curation-ready event with reviewable registrants plus fairness/reliability edge cases, and focused/full validation passes.
## [2026-05-31] Refine institution and organization capture in onboarding
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Improve mandatory onboarding employment branching so institution/company data is captured with clearer labels, better role-driven requirements, and lower-friction inputs for curation quality.
- **Acceptance:** ✅ Employment options reduced to Student, Working Professional, and Independent / Freelancer. ✅ Student path now shows only one required field labeled "College / University" with placeholder "Start typing your college name" and college-balance helper text. ✅ Working Professional and Independent / Freelancer paths now show only one required "Company / Organization" field with organization-balance helper text. ✅ Backend mandatory-profile validation and social requirement messaging updated to align with the new statuses while preserving legacy compatibility. ✅ Onboarding/auth tests updated and `dotnet test tests\\Hackmum.Bethuya.Tests\\Hackmum.Bethuya.Tests.csproj -v minimal /p:NuGetAudit=false` passed (169/169).

## [2026-05-31] Redesign social verification step (onboarding step 2)
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Refactor `/registration/social` to remove manual LinkedIn URL/handle-driven UX, present action-first LinkedIn/GitHub verification cards with clear status and motivation messaging, and enforce role-based required-provider gating before continue.
- **Acceptance:** ✅ Removed manual LinkedIn URL entry from Step 2 and kept the flow OAuth action-driven via two provider cards only. ✅ Added verification header (`LinkedIn ✅/❌`, `GitHub ✅/❌`), benefit messaging, and simplified right panel to the requested 3-step “What happens next” sequence. ✅ Cards now show required-role labels (“Required for working professionals” / “Required for students”) with connected/not-connected status and connect actions. ✅ Continue remains disabled until required-provider gating is satisfied (GitHub for students, LinkedIn for working professionals), while both can still be connected for stronger signal. ✅ `dotnet test tests\\Hackmum.Bethuya.Tests\\Hackmum.Bethuya.Tests.csproj -v minimal /p:NuGetAudit=false` passed (168/168).

## [2026-05-31] Simplify mandatory onboarding profile form
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Refactor `/registration/mandatory` to remove heavy identity-verification UI from onboarding, keep profile setup low-friction, and align copy/layout with the new registration-time curation data collection approach.
- **Acceptance:** ✅ Removed the Identity Document inputs (government ID type + last 4 digits) from the onboarding UI and restructured into Personal Details, Professional Context, and minimal Location (city + country). ✅ Updated heading/card/sidebar/footer copy to the requested “Let’s set up your Bethuya profile”, merged “Why we ask” + “Next” guidance, and added the GitHub/LinkedIn next-step hint. ✅ Relaxed mandatory-profile request validation so government-ID fields are no longer required by onboarding saves. ✅ Updated onboarding render + curation E2E tests for the new form shape and messaging. ✅ `dotnet test tests\\Hackmum.Bethuya.Tests\\Hackmum.Bethuya.Tests.csproj -v minimal /p:NuGetAudit=false` passed (172/172).

## [2026-05-31] Revamp registration flow for curation data and dev toggle
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Update the user event-registration flow so curation-relevant data is captured during registration, wire that data through shared/backend contracts into inclusion-signal generation, and add a development toggle that allows running the full onboarding registration flow instead of the default bypass path.
- **Acceptance:** ✅ `/events/{eventId}/registrations` now captures neighborhood, language proficiency, educational background, and socioeconomic background with updated consent copy, then sends them via `CreateRegistrationDto`. ✅ Backend `CreateRegistrationRequest` + registration endpoint now validate curation-source completeness and build inclusion signals from registration data (with authenticated-profile/email fallback when needed). ✅ AppHost now supports `ONBOARDING_ENABLE_FLOW_IN_DEVELOPMENT=true` (or `Onboarding:EnableFlowInDevelopment`) to disable onboarding bypass in development and run the full `/registration/mandatory -> /registration/social -> /registration/aide` flow. ✅ `dotnet test tests\\Hackmum.Bethuya.Tests\\Hackmum.Bethuya.Tests.csproj -v minimal /p:NuGetAudit=false` passed (172/172).

## [2026-05-26] Add Show Agent Timeline overlay
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Add a toggle to Event Detail timeline that overlays agent planning intelligence, including energy levels, track balancing, and pacing decisions on each timeline block.
- **Acceptance:** ✅ `Show Agent Timeline` toggle appears in the timeline header. ✅ Enabling it adds visible energy, track-balance, and pacing-decision overlays to blocks. ✅ Default timeline remains clean when disabled. ✅ Dark-theme compatibility is preserved. ✅ Shared project build passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-26] Enhance timeline continuity and duration scaling
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Strengthen the Event Detail schedule timeline so it reads as a continuous event flow, with stronger vertical connection, subtle gradient flow line, duration-aware block spacing, and updated type colors (talk blue, workshop purple, break neutral).
- **Acceptance:** ✅ Timeline axis is visually stronger and continuous with a subtle gradient flow line. ✅ Block spacing/height reflects session duration via per-block CSS variables. ✅ Type colors match the requested mapping: talk blue, workshop purple, break neutral. ✅ Dark-theme compatibility is preserved. ✅ Shared project build passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-26] Refactor Refine Schedule into actionable steering panel
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Convert Event Detail refinement chips from passive local notes into actionable planner steering controls that show inline applying state, append conversational prompts, and invoke the planner with constraints.
- **Acceptance:** ✅ Shorten/add-networking/rebalance chips invoke planner generation with steering constraints. ✅ Inline `Applying: ...` status appears during execution. ✅ Add networking is sent as a schedule-modifying constraint. ✅ Chips disable during generation/published cycles. ✅ Shared project build passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-26] Add visual diff highlights to agent-generated schedule blocks
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Mark newly generated and updated Event Detail timeline blocks after planner drafts with visible tags, accent borders/glow, and insertion animation so users can immediately see the agent's impact.
- **Acceptance:** ✅ New blocks show a `New` tag and glow. ✅ Modified blocks show an `Updated` tag and accent border. ✅ Generated insertions animate using the existing timeline entrance/reveal motion. ✅ Previous schedule state is compared before applying a redraft using stable block IDs. ✅ Shared project build passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-26] Add Agent Reasoning layer to timeline blocks
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Add per-block reasoning metadata to Event Detail timeline cards, including why each block was placed there, its role in the event flow, and a compact visual indicator such as optimized/balanced.
- **Acceptance:** ✅ Each timeline block renders accessible expandable reasoning metadata. ✅ Reasoning includes flow role and placement rationale, including early keynote and talk-to-workshop continuity cases. ✅ Compact optimized/balanced indicators are shown on cards. ✅ Dark-theme-compatible CSS added. ✅ Shared project build passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-26] Consolidate Agent Console cycle context metadata
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Remove the separate Cycle Context card from Event Detail and move Cycle ID, Thread ID, and agent status into compact metadata badges in the Agent Console header. Preserve the existing `planner-cycle-meta` selector on the new inline metadata container.
- **Acceptance:** ✅ Agent Console header contains cycle/thread/status metadata. ✅ Separate Cycle Context card is removed. ✅ `planner-cycle-meta` remains on the inline metadata container. ✅ Shared project build passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-26] Make Event Detail Agent Console feel live while drafting
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Enhance the Event Detail Agent Console drafting flow with progressive "Planner is generating schedule..." state, animated dots, intermediate reasoning steps, and incremental typing messages before the planner API result is applied. Preserve the existing planner lifecycle and selectors.
- **Acceptance:** ✅ Draft CTA uses the existing generating state while the console shows live planner activity. ✅ Planner messages type in incrementally with a caret. ✅ Intermediate reasoning steps render (`Analyzing constraints...`, `Balancing session types...`, `Optimizing flow for engagement...`) with active/completed states. ✅ Subtle delay simulation precedes the planner API call without changing the backend contract. ✅ Reduced-motion handling disables new animations. ✅ Build: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal` — 0 errors, 0 warnings.

## [2026-05-26] Add micro-interactions to Event Detail for perceived responsiveness
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Add (1) explicit "Generating draft…" CTA state, (2) shimmer skeleton loaders in timeline while `isAiDrafting && sessions empty`, (3) CSS-only entrance transitions on new timeline blocks, (4) `is-new-block` reveal highlight on AI-generated cards cleared on interaction, (5) `timeline-is-updating` overlay when re-drafting over existing sessions. Respect `prefers-reduced-motion`. Preserve all data-test selectors and lifecycle behavior.
- **Acceptance:** ✅ ai-draft-btn shows "⏳ Generating draft…" while drafting. ✅ Skeleton renders in middle panel under `data-test="timeline-skeleton"` when `isAiDrafting && sessions empty`. ✅ New AI blocks have `is-new-block` card-shell class set from `_newlyGeneratedBlockIds`; cleared on edit/move/delete/approve/clear-all. ✅ `event-flow-item` entrance animation plays on new DOM nodes. ✅ `prefers-reduced-motion` block disables all animations. ✅ Build: 0 errors, 0 warnings.

## [2026-05-26] Add Agent Session status bar to Event Detail page
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Add a compact horizontal `Agent Session` status bar above the three-column schedule editor. Show shortened PlanningCycle ID (8 hex chars, or `no cycle`), truncated ConversationId (12 chars), and agent status (`idle` / `generating` / `completed` / `locked`) with an animated pulse during generation. Use monospaced pills, accent colors, and dark-mode-compatible theme tokens. Preserve all existing selectors and lifecycle behavior.
- **Acceptance:** ✅ Status bar renders above schedule-editor grid with `data-test="agent-session-status"`. ✅ Cycle pill (`data-test="agent-session-cycle-id"`), Thread pill (`data-test="agent-session-thread-id"`), Status pill (`data-test="agent-session-agent-status"`) all present. ✅ Animated pulse present only during `isAiDrafting`. ✅ All required selectors preserved. ✅ Build: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal` — 0 errors, 0 warnings.

## [2026-05-26] Improve Event Detail visual hierarchy — AI-first command center
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Make agent CTA primary/accented and full-width in Agent Console; add icon pill to "Proposed by Agent" badge; subdue timeline CRUD icons to utility weight; accent agent-driven elements (console header, thread, review insights, focus block) with restrained luminous primary color. Preserve all selectors, lifecycle behavior, dark mode.
- **Acceptance:** ✅ Draft CTA full-width + clearly accented (`ai-draft-cta` with primary gradient border/glow, inner button stretched to 100%). ✅ ProposedByAgent renders as `.status-badge-proposed-by-agent` icon pill with 🤖 prefix in both page header and Agent Console badge. ✅ Session CRUD buttons muted to `opacity: 0.38` at rest, restore to full on row hover/focus-within (`session-actions`). ✅ Agent Console card has primary accent border + glow (`agent-console-card`); header has accent underline rule (`agent-console-header`); Planner Insights panel has accent border (`agent-reasoning-card`); Review card header has accent left-edge strip (`review-card-header`). ✅ All required selectors preserved. ✅ Build: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal` — 0 errors, 0 warnings.

## [2026-05-26] Replace JSON schema display with structured review insight cards
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** In the Human Review section of `EventDetail.razor`, replace any raw JSON/schema-first display with structured insight cards (Objectives → blue bullet list, Constraints → yellow warning cards, Risks → red list with mitigation highlights, Next Actions → checklist). Keep raw JSON accessible via a collapsible `View Raw Schema` toggle hidden by default. Preserve all selectors, lifecycle behavior, dark mode, and right-side Agent Reasoning panel.
- **Acceptance:** ✅ New `data-test` selectors added: `review-insights`, `review-raw-schema-toggle`, `review-raw-schema-viewer`, `review-insight-objectives`, `review-insight-constraints`, `review-insight-risks`, `review-insight-next-actions`. ✅ All required selectors preserved. ✅ Raw schema collapsible (`_showRawSchema` bool + `ToggleRawSchema()`). ✅ Build: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal` — 0 errors, 0 warnings.

## [2026-05-26] Refactor left panel into interactive Agent Console
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Refactor the AI Planner / Agent Interaction left panel in `EventDetail.razor` into a live Agent Console. Move "Draft Schedule with AI" to prominent primary button at panel top; replace static planner card with conversational thread showing user+agent messages; add typing indicator when `isAiDrafting`; add Refine Schedule inputs (organizer constraints + target duration, UI-state only); add prompt chips (shorten event, add networking block, rebalance sessions) that update local thread state; keep refined command-center aesthetic compatible with existing timeline pass and dark mode.
- **Acceptance:** ✅ All required data-test selectors preserved (`schedule-editor`, `session-card`, `add-session-btn`, `ai-draft-btn`, `planner-cycle-meta`, `approve-btn`, `publish-btn`, `start-new-cycle-btn`). ✅ New selectors added: `agent-console-thread`, `refine-inputs`, `prompt-chips`, `chip-shorten-event`, `chip-add-networking`, `chip-rebalance`. ✅ Existing lifecycle behavior (draft/approve/publish/reload/start-new-cycle/clear-all/add/edit/move/delete) unchanged. ✅ `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal` passed — 0 errors, 0 warnings.

## [2026-05-26] Refine event detail schedule into event-flow timeline
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Transform only the middle Event Detail schedule panel from stacked cards into a stronger left-axis vertical timeline while preserving planner lifecycle behavior and required `data-test` selectors.
- **Acceptance:** ✅ Timeline uses a left-aligned time axis with start/end alignment, deterministic review focus (first non-break block, else first block), and type-safe accents for talk/workshop/break/other. ✅ Existing draft/approve/publish/reload/start-new-cycle/clear-all/add/edit/move/delete behavior and required selectors are preserved. ✅ Validation passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`.

## [2026-05-25] Refactor event detail planner into agent-console layout
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Refactor `EventDetail.razor` so the planner flow uses a cohesive three-column command-center layout: agent interaction and cycle context on the left, a dominant timeline agenda editor in the center, and readable reasoning insights from planner JSON on the right.
- **Acceptance:** ✅ `EventDetail.razor` now uses a responsive three-column agent-console layout with a dominant timeline agenda editor, left-side Planner/User thread and cycle context, and right-side readable constraints/rationale/risks insight cards instead of raw JSON/schema tabs. ✅ Preserved planner draft, approve, publish, reload, start-new-cycle, clear-all, add/edit/move/delete session actions and required `data-test` selectors. ✅ Updated E2E coverage to assert readable Planner insights and absence of raw JSON UI. ✅ Validation passed: `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal`; `dotnet build .\tests\Hackmum.Bethuya.E2E\Hackmum.Bethuya.E2E.csproj --no-restore -v minimal`. ✅ Live Aspire visual proof captured at `artifacts\event-detail-agent-layout.png`.

## [2026-05-23] Fix planner draft 404
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Trace why `Draft Schedule with AI` returns `404 NotFound` on the event detail page, restore the missing planning-cycle HTTP wiring, and add regression coverage for the backend route seam.
- **Acceptance:** ✅ Added the missing `app.MapPlanningCycleEndpoints()` route wiring in `Hackmum.Bethuya.Backend`. ✅ Registered `PlanningCycleService` in backend DI so the mapped planning-cycle endpoints can start without startup-time request-delegate inference failures. ✅ Added `PlanningCycleEndpointValidationTests` to prove the HTTP seam reaches the planning-cycle domain handler instead of falling through to a missing-route 404. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore -v minimal` passed (172/172).

## [2026-05-23] Fix View Schedule runtime crash
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Trace the `View Schedule` crash on `/events/{id}`, restore any missing dependency injection or service wiring required by `EventDetail.razor`, and confirm the event detail page renders without the unhandled exception.
- **Acceptance:** ✅ Added the missing `IPlanningCycleApi` Refit registration to `Bethuya.Hybrid.Web`. ✅ Local AppHost validation at `https://localhost:59177/events/019e53cb-9462-7783-8a90-df2561599e57` now returns the schedule editor markup without the `PlanningCycleApi` service-resolution exception. ✅ `dotnet build Bethuya.slnx --no-incremental -v minimal` passed.

## [2026-05-23] Fix solution build blockers
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Investigate the current `dotnet build Bethuya.slnx` failures, remove stale shared API contracts, correct backend compile errors, and rebuild until the solution compiles cleanly or only known unrelated blockers remain.
- **Acceptance:** ✅ Removed the stale `ImageUploadResponse` Refit method from `IEventApi` after confirming the backend no longer exposes `/api/images/upload`. ✅ Fixed the malformed duplicate `group.MapDelete` declaration in `EventEndpoints`. ✅ `dotnet build Bethuya.slnx` now succeeds cleanly.

## [2026-05-16] Add privacy-safe inclusion signals to curation fairness budget
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Extend registration/profile-to-curation flow with derived InclusionSignals, organizer-configurable per-event fairness targets, fairness aggregation + impact preview, and UI updates that never expose raw sensitive AIDE responses.
- **Acceptance:** Backend persists derived geo/language/education/socioeconomic signals and per-event fairness targets; curation dashboard shows current/target/deficit + alerts + impact preview; sensitive raw fields never surface in curation APIs/UI; new unit + E2E coverage passes with curation screenshot artifact.

## [2026-04-11] Fix CI Playwright E2E harness drift
- **Status:** done
- **Agent/Owner:** Tank
- **Description:** Investigate the failing GitHub Actions Playwright E2E job, verify whether the break is infrastructure or test-harness drift, and fix the selector/navigation assertions so they match the current Blazor UI contracts.
- **Acceptance:** ✅ Root cause identified from CI evidence. ✅ E2E tests updated to use the real dashboard selector, client-side navigation waits, and published-event detail flow. ✅ Relevant validation run successfully. ✅ Tank history and lessons updated.

## [2026-04-27] Patch transitive DataProtection restore vulnerability
- **Status:** done
- **Agent/Owner:** Tank (Backend Dev)
- **Description:** Investigate why `Bethuya.MigrationService` and `AppHost` restore still resolve vulnerable `Microsoft.AspNetCore.DataProtection` 10.0.0 transitively, then apply the smallest central package management fix so restore no longer pulls the vulnerable version.
- **Acceptance:** ✅ `Directory.Packages.props` now centrally pins `Microsoft.AspNetCore.DataProtection` `10.0.7`, plus the required companion transitive pins `System.Security.Cryptography.Xml` `10.0.7` and `Microsoft.Extensions.Hosting.Abstractions` `10.0.7`, so the vulnerable `10.0.0` graph is no longer selected. ✅ `dotnet restore` succeeds for both `src\Bethuya.MigrationService\Bethuya.MigrationService.csproj` and `AppHost\AppHost\AppHost.csproj`, and `dotnet build .\src\Bethuya.MigrationService\Bethuya.MigrationService.csproj --no-restore -v minimal` passed. ✅ Recorded the central-package remediation lesson for future dependency fixes.

## [2026-04-16] Strengthen GitHub continuation cue on social onboarding
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Keep the `/registration/social` cards state-stable with LinkedIn first and GitHub second, but replace the weak stacked-card cue with a stronger visual continuation treatment that still feels professional across loading, connected, and error states.
- **Acceptance:** ✅ `/registration/social` now keeps the fixed LinkedIn → GitHub order while adding a visual stack map plus an inter-card bridge that makes the GitHub follow-up obvious without reordering. ✅ Updated onboarding render tests now assert the visual cue structure and the highlighted GitHub follow-up state when LinkedIn is connected but GitHub is still pending. ✅ `dotnet build .\src\Bethuya.Hybrid\Bethuya.Hybrid.Shared\Bethuya.Hybrid.Shared.csproj --no-restore -v minimal` passed, Aspire `web` rebuild/live markup checks passed, and `dotnet test --project .\tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore -v minimal` finished at 154/158 with only the pre-existing LinkedIn bUnit input-event failures remaining. ✅ Visual proof refreshed at `artifacts\social-connect-ui-continuation.png`.

## [2026-04-15] Stabilize profile edit hydration after onboarding completion
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Patch the Blazor onboarding/profile edit flow so the Profile nav lands in the correct edit surface after completion, mandatory/social/AIDE steps load saved values truthfully while hydrating, and incomplete users still resume the correct step.
- **Acceptance:** ✅ Profile nav now routes through `/profile` so incomplete users resume the right step while completed users re-enter the edit flow. ✅ Mandatory and AIDE pages now hydrate saved values with disabled/loading states instead of reopening blank. ✅ Backend + web builds succeeded after clearing Aspire locks, scoped review/perf/Anvil checks were clean, and the full test run stayed at 153/158 with the remaining 5 failures isolated to pre-existing `SocialProfileConnections` regressions.

## [2026-04-15] Rehydrate saved profile data in the onboarding edit flow
- **Status:** done
- **Agent/Owner:** Tank (Backend Dev)
- **Description:** Trace the post-onboarding profile/edit path, fix any backend/shared-contract load gaps so saved mandatory, social, and AIDE profile data rehydrates when users revisit Profile, and preserve the existing three-step completion flow.
- **Acceptance:** ✅ Added dedicated profile read contracts/endpoints so `/registration/mandatory`, `/registration/social`, and `/registration/aide` can rehydrate saved state instead of reopening blank. ✅ Mandatory and AIDE pages now load persisted data before edit-mode submit continues the existing three-step flow. ✅ Backend/shared projects compile successfully when built with isolated output paths to avoid running-dev-process file locks, and the isolated TUnit app now runs with 153/158 passing; the remaining 5 failures are pre-existing `SocialProfileConnections` bUnit regressions around LinkedIn input event wiring/helper-copy assertions.

## [2026-04-15] Guard LinkedIn connect on `/registration/social`
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Disable the LinkedIn connect/reconnect action until a meaningful LinkedIn public profile URL is present when LinkedIn is still unverified, prevent blank locked URL states through the normal onboarding path, and add a clear visual cue that the stacked GitHub card continues below LinkedIn without weakening the verified-member-ID completion rule.
- **Acceptance:** ✅ LinkedIn connect now stays disabled until the unverified card has a non-empty trimmed public profile URL, while verified LinkedIn still keeps the field locked and the reconnect action available. ✅ Added an intentional stack-intro cue so users can see GitHub continues below the LinkedIn card, and verified the new markers on the live `https://localhost:7400/registration/social` page plus `artifacts\social-connect-ui.png`. ⚠️ Targeted `OnboardingNavigationRenderTests` execution is still blocked by the repository’s pre-existing auth-test compile failures (`HasCount` usage in `Auth\UserInfoTests.cs` and `Auth\AuthProviderTypeTests.cs`); separate test attempts that rebuild the web host are additionally blocked when the running `web` resource locks copied assemblies.

## [2026-04-15] Restack social verification cards on `/registration/social`
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Rework the `/registration/social` card layout so LinkedIn and GitHub stack vertically, preserve LinkedIn URL edit/lock behavior across truthful async states, keep the CTA/right-column hierarchy polished, and add targeted regression coverage for the stacked presentation.
- **Acceptance:** ✅ LinkedIn and GitHub now render in a single intentional vertical stack on the live `/registration/social` page while preserving the existing loading, error, mixed, connected, and disconnected state contract. ✅ GitHub gained richer support copy so the simpler card still feels complete beside the LinkedIn URL workflow. ✅ Updated targeted onboarding render tests to assert the stacked wrapper and GitHub support copy. ✅ `aspire` rebuild for `web` succeeded and live HTML at `https://localhost:7400/registration/social` includes the new stacked class/copy markers. ⚠️ `dotnet test --project .\tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore --filter "FullyQualifiedName~SocialProfileConnections|FullyQualifiedName~OnboardingNavigationRenderTests"` remains blocked by pre-existing unrelated auth-test compile failures (`HasCount` usage in `Auth\UserInfoTests.cs` and `Auth\AuthProviderTypeTests.cs`).

## [2026-04-15] Add stacked social-card regression coverage
- **Status:** done
- **Agent/Owner:** Switch (Tester)
- **Description:** Update targeted `/registration/social` regression coverage so the asymmetric LinkedIn and GitHub cards stay semantically stable if Trinity stacks them vertically, with LinkedIn retaining its editable/locked URL field behavior and GitHub keeping clear standalone CTA copy.
- **Acceptance:** ✅ Replaced the older “aligned cards” assertions with focused bUnit checks that lock LinkedIn-first card order, the single LinkedIn URL field, and GitHub-only status/meta/CTA semantics without depending on brittle visual measurements. ✅ Recorded the regression pattern for the squad in `.squad/decisions/inbox/switch-social-card-stack-regression.md`. ⚠️ `dotnet test --project .\tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore --filter "FullyQualifiedName~SocialProfileConnections"` is still blocked by pre-existing unrelated auth-test compile failures (`HasCount` usage in `Auth\UserInfoTests.cs` and `Auth\AuthProviderTypeTests.cs`), so the updated social tests could not be executed end-to-end in this worktree.

## [2026-04-15] Patch transitive System.Security.Cryptography.Xml vulnerability
- **Status:** done
- **Agent/Owner:** Tank (Backend Dev)
- **Description:** Trace the package path pulling `System.Security.Cryptography.Xml` 9.0.0 into `Bethuya.MigrationService`, apply the smallest central-package fix that removes the vulnerable version without weakening NU1901 gating, and validate the AppHost restore/build path as far as existing blockers allow.
- **Acceptance:** ✅ Traced the transitive path as `Bethuya.MigrationService` → `ServiceDefaults` → `Microsoft.Identity.Web` 3.8.4 → `Microsoft.Identity.Web.TokenCache` / `Microsoft.AspNetCore.DataProtection` → `System.Security.Cryptography.Xml`. ✅ Pinned `System.Security.Cryptography.Xml` to `10.0.6` centrally in `Directory.Packages.props` without suppressing NU1901. ✅ `dotnet restore` now succeeds for both `src\Bethuya.MigrationService\Bethuya.MigrationService.csproj` and `AppHost\AppHost\AppHost.csproj`, and the resolved package graph shows `System.Security.Cryptography.Xml` `10.0.6`. ⚠️ `dotnet build AppHost\AppHost\AppHost.csproj --no-restore` still fails on the repository’s pre-existing duplicate assembly-attribute errors in `Hackmum.Bethuya.Core`, `Hackmum.Bethuya.AI`, `ServiceDefaults`, and `Bethuya.Hybrid.Shared`, with no remaining NU1901 failures.

## [2026-04-14] Prepare LinkedIn social onboarding validation coverage
- **Status:** done
- **Agent/Owner:** Switch (Tester)
- **Description:** Review the in-flight `/registration/social` LinkedIn URL UX changes and update targeted tests so Switch can validate alignment, editable/locked URL states, caution copy, and the required full-time-employed flow as soon as Trinity/Tank finish landing their work.
- **Acceptance:** ✅ Added targeted bUnit coverage for the LinkedIn URL field’s editable and locked states, the mixed LinkedIn/GitHub card structure used to keep actions aligned, and the employee-required flow when only a typed LinkedIn URL is present. ✅ File diagnostics are clean for the touched UI/auth test files and `SocialProfileConnections.razor`. ⚠️ `dotnet test --project .\tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore` is still blocked by the repository’s pre-existing duplicate generated-assembly-attribute errors in `Hackmum.Bethuya.Core`, `Hackmum.Bethuya.AI`, `ServiceDefaults`, and `Bethuya.Hybrid.Shared`.

## [2026-04-14] Refine LinkedIn onboarding URL UX
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Replace the LinkedIn post-connect meta copy on `/registration/social` with a real public profile URL field that stays editable until LinkedIn verification succeeds, then locks without disturbing the card rhythm or onboarding layout.
- **Acceptance:** ✅ LinkedIn card now keeps a Blazor Blueprint URL field visible through empty, connected, loading, mixed, and load-error states, while only the verified LinkedIn member ID satisfies completion. ✅ The URL stays editable before verified connect, trims into the OAuth return/save flow, and locks once LinkedIn verification succeeds. ✅ Social card actions stay aligned by reserving stable status/feedback regions and disabling controls during blocking load failures. ✅ Added targeted bUnit coverage for loading-state gating and truthful load-error behavior. ⚠️ `dotnet test --project .\tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore --filter "FullyQualifiedName~SocialProfileConnections|FullyQualifiedName~DevelopmentAuthenticationTests"` is still blocked by the repository's pre-existing duplicate generated-assembly-attribute errors in `Hackmum.Bethuya.Core`, `Hackmum.Bethuya.AI`, `ServiceDefaults`, and `Bethuya.Hybrid.Shared`.

## [2026-04-14] Verify LinkedIn social save contract supports typed profile URLs
- **Status:** done
- **Agent/Owner:** Tank (Backend Dev)
- **Description:** Confirm whether the existing social profile save contract already persists a user-entered LinkedIn profile URL independently from the verified LinkedIn member ID, and add the smallest regression coverage needed without weakening the member-ID verification boundary.
- **Acceptance:** Existing backend/shared contracts are either confirmed as sufficient or patched surgically; regression tests prove a LinkedIn profile URL can be stored alongside a verified member ID while a typed URL alone still fails the LinkedIn-required validation.

## [2026-04-14] Fix LinkedIn OAuth scope mismatch and graceful callback handling
- **Status:** done
- **Agent/Owner:** Tank (Backend Dev)
- **Description:** Investigate the LinkedIn onboarding OAuth failure on `/oauth/linkedin/callback`, determine whether the local app now needs OpenID Connect scopes instead of `r_liteprofile`, update the social-connect flow accordingly, and make remote LinkedIn failures return users to `/registration/social` with actionable provider-specific guidance instead of the developer exception page.
- **Acceptance:** ✅ LinkedIn onboarding now defaults to the OpenID Connect `openid profile` scopes through AppHost-managed runtime config, while the web auth flow still supports explicit legacy scope overrides when needed. ✅ Existing social-connect error handling continues to route LinkedIn scope failures back to `/registration/social` with actionable provider guidance instead of leaving the user on a callback exception page. ✅ Added targeted auth coverage for LinkedIn scope defaults and callback error redirects, and file diagnostics for the touched sources are clean. ⚠️ Full `dotnet build` / `dotnet test` remains blocked by a pre-existing duplicate assembly-attribute generation issue in `ServiceDefaults` and `Bethuya.Hybrid.Shared`.

## [2026-04-13] Align social connect card actions across empty and connected states
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Keep LinkedIn and GitHub social-connect buttons aligned on `/registration/social` before and after verified account data renders, so the cards remain visually balanced and professional even when one provider is connected and the other is not.
- **Acceptance:** ✅ Both social cards now reserve a consistent details area for status + profile metadata, so reconnect buttons stay aligned across mixed states. ✅ Connected and disconnected states use the same structural wrapper and placeholder metadata line to keep the layout stable. ✅ `dotnet test --project .\tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore` passed (128/128). ✅ The running Aspire `web` resource was rebuilt successfully.

## [2026-04-12] Split mandatory onboarding and social verification into separate steps
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Refactor first-login onboarding so required attendee details save on `/registration/mandatory`, verified GitHub/LinkedIn OAuth runs on a dedicated `/registration/social` page, and the user only moves to `/registration/aide` after the social step is saved.
- **Acceptance:** ✅ Mandatory profile save no longer depends on social identities in the shared/backend contracts. ✅ Added dedicated social profile read/write API endpoints and a `/registration/social` onboarding page that survives OAuth roundtrips without losing saved mandatory details. ✅ Home now redirects incomplete users to `/registration/mandatory` or `/registration/social` based on the next missing step. ✅ Updated onboarding render/auth regression tests for the three-step flow. ✅ `dotnet build Bethuya.slnx --no-restore -v minimal` passed. ✅ `dotnet test --project .\tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore` passed (127/127).

## [2026-04-12] Refactor social OAuth for stable AppHost-managed callbacks
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Refactor social connect so AppHost owns the GitHub/LinkedIn OAuth settings, the web app uses a stable externally configured callback URL, and the server-side OAuth roundtrip works reliably under Aspire instead of depending on dynamic launch-profile ports or per-project user secrets.
- **Acceptance:** ✅ AppHost now owns the social OAuth values and injects them into `web` using the existing AppHost secret keys (`oauth-github-clientid` / `oauth-github-clientsecret`, plus `Parameters:` variants, with nested `SocialConnections:*` keys also supported). ✅ The web app now runs on stable HTTPS `https://localhost:7400`, and GitHub callback configuration matches `/oauth/github/callback`. ✅ `Bethuya.Hybrid.Web` no longer depends on its own `UserSecretsId` for social config. ✅ `https://localhost:7400/authentication/social/github/start?returnUrl=%2Fregistration%2Fmandatory` now returns a real GitHub OAuth `302` with `redirect_uri=https://localhost:7400/oauth/github/callback`. ✅ AppHost build and test validation succeeded.

## [2026-04-12] Improve social connect messaging and card alignment
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Make the LinkedIn/GitHub onboarding errors provider-specific and place them adjacent to the social connect cards, strengthen the visual treatment of failed social sign-in states, align the connect buttons across cards, and ensure the web project reads the shared user-secrets store for local social OAuth config.
- **Acceptance:** ✅ Social callback errors now preserve the provider name and render a prominent inline social error block beside the social cards. ✅ LinkedIn and GitHub connect actions now use consistent bottom alignment within equal-height cards. ✅ `dotnet build` for `Bethuya.Hybrid.Web` passed and `dotnet test --project tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore` passed (123/123). ✅ `web` resource rebuild completed successfully. ⚠️ Social secret ownership was later moved fully to AppHost in the stable callback refactor.

## [2026-04-12] Restore local styling and static asset delivery
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Fix the local web app so shared and scoped CSS assets are actually served again after the AppHost launch-profile changes, and verify the styled site renders from the normal local URLs.
- **Acceptance:** ✅ `web` now runs under AppHost with explicit `ASPNETCORE_ENVIRONMENT=Development` and `ASPNETCORE_STATICWEBASSETS` so shared/static CSS is served with real content instead of zero-byte responses. ✅ Full AppHost restart applied the updated resource config. ✅ Live CSS endpoint `https://localhost:7112/_content/Bethuya.Hybrid.Shared/bethuya-theme.css` returned its full stylesheet content again, and both `backend` and `web` are `Running` + `Healthy` on `7092` / `7112`.

## [2026-04-12] Prevent web startup failure when social connect is unconfigured
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Stop the web app and Aspire health checks from failing when GitHub or LinkedIn social-connect OAuth settings are blank locally by only registering those providers when they are configured.
- **Acceptance:** ✅ Social OAuth handlers are only registered when their `ClientId` and `ClientSecret` are configured, so blank local `SocialConnections` settings no longer crash auth middleware. ✅ The AppHost now runs `web` without importing its launch profile and declares the proxied HTTP/HTTPS endpoints explicitly, preventing fixed-port conflicts with Aspire's external endpoint proxy. ✅ After `aspire start --isolated`, the `web` resource reached `Running` + `Healthy`, and its current isolated health endpoint returned `200 Healthy`.

## [2026-04-12] Replace typed social profile fields with verified GitHub and LinkedIn connect
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Replace manual LinkedIn/GitHub profile entry on the mandatory onboarding page with verified OAuth-based connect buttons, populate the form from provider callbacks, and persist the verified social identity values through the shared contracts, backend validation, and attendee profile model.
- **Acceptance:** ✅ Added GitHub and LinkedIn social connection auth options and callback endpoints in `Bethuya.Hybrid.Web`. ✅ Mandatory onboarding now renders verified connect actions instead of freeform social URL inputs and hydrates connected state from callback query values. ✅ Shared DTOs, backend validation, and persistence model/configuration now store verified GitHub and LinkedIn identity data. ✅ `dotnet build` for `Bethuya.Hybrid.Web` passed and `dotnet test --project tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore` passed (122/122) using isolated output paths.

## [2026-04-12] Expand mandatory onboarding profile fields
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Add Visage-aligned mandatory profile fields for government photo ID type + last four digits, employment status with conditional company/institute requirements, and LinkedIn/GitHub profiles across UI, contracts, persistence, and tests.
- **Acceptance:** ✅ Added government-approved photo ID type + last-4 capture, employment-status radio selection, conditional company/institute fields, and LinkedIn/GitHub profile fields to the mandatory onboarding form. ✅ Backend contracts, endpoint validation, and attendee profile persistence now store the new data. ✅ `dotnet build` for `Bethuya.Hybrid.Web` passed and `dotnet test --project tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore` passed (121/121) using isolated output paths.

## [2026-04-12] Restore onboarding select dropdowns on AIDE profile
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Fix the onboarding layout so Blazor Blueprint select menus on `/registration/aide` can render their popup content again, then rebuild and rerun the shared test project.
- **Acceptance:** ✅ Restored `BbPortalHost` and `BbDialogProvider` in `OnboardingLayout.razor`, which is required for Blazor Blueprint popup/select content. ✅ The onboarding layout still builds cleanly. ✅ `dotnet build` for `Bethuya.Hybrid.Web` and `dotnet test --project tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore` both passed using isolated output paths.

## [2026-04-11] Improve onboarding shell and first-login flow clarity
- **Status:** done
- **Agent/Owner:** Trinity (Frontend Dev)
- **Description:** Perform a frontend UX review of onboarding and adjacent dashboard/navigation states, then ship safe improvements to hide privileged navigation during onboarding, strengthen branded onboarding CTAs, and clarify the redirect/setup experience for new users.
- **Acceptance:** Registration routes render in a focused onboarding shell that suppresses sidebar navigation even for elevated local dev users. Organizer-only and curator-only nav entries are role-aware in the shared nav. Mandatory and AIDE onboarding steps now use branded cards, reassurance copy, and stronger primary actions. Dashboard redirect UX clearly hands incomplete users into setup. Evidence captured: screenshots (`tasks/artifacts/onboarding-*.png`), `dotnet build Bethuya.slnx --no-restore` ✅, `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore` ✅ (118/118).

## [2026-04-11] Harden Onboarding Identity Boundary: Role-Based Navigation Visibility
- **Status:** done
- **Agent/Owner:** Morpheus (Security Engineer)
- **Description:** Audit and harden role-based navigation visibility during onboarding to prevent new users seeing admin/organizer-only nav links. Implement minimal safe hardening with explicit render modes.
- **Acceptance:** ✅ `NavMenu.razor` wrapped "AI Agents" and "Curation" sections in `<AuthorizeView Roles="Admin,Organizer,Curator">`. ✅ `Home.razor` now has explicit `@rendermode InteractiveServer`. ✅ NewUserProfile/AideProfile already protected (verified: `@rendermode InteractiveServer` + `[Authorize]`). ✅ Onboarding trust boundary hardened: new users (Attendee role) never see organizer/curator nav links. ✅ No regressions: all other pages maintain intended visibility. ⚠️ Future `/agents` and `/curation` page implementations MUST include `@rendermode InteractiveServer` + role-based `[Authorize]` policies (documented in decisions.md follow-ups).

## [2026-04-11] Cover onboarding and nav regression risk with automated checks
- **Status:** done
- **Agent/Owner:** Switch (Tester)
- **Description:** Review first-login onboarding and nav UX regression risks, fix the highest-confidence navigation issue, and add automated checks around redirect + mandatory/AIDE profile flows.
- **Acceptance:** ✅ Added `OnboardingNavigationRenderTests` covering home redirect, organizer-tool visibility for anonymous/attendee/organizer/curator states, focused onboarding-shell rendering for both registration routes, mandatory profile submit, and onboarding accessibility/primary-action contracts across both profile steps. ✅ Fixed onboarding profile navigation to use `/registration/mandatory` and wired shared layout imports so onboarding pages compile with `OnboardingLayout`. ✅ Latest verification rerun: `dotnet test --project .\tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore` passed (118/118). ⚠️ Broader Playwright coverage is still environment-blocked when no app is listening on `https://localhost:7112`, and Cloudinary-dependent coverage remains inconclusive without credentials.

## [2026-04-11] Fix local onboarding auth wiring for registration flow
- **Status:** done
- **Agent/Owner:** Tank (Backend Dev)
- **Description:** Repair the local `Authentication:Provider=None` path so `/registration/mandatory` no longer throws missing auth services, and make the new-user onboarding API flow work locally or record the remaining blocker with evidence.
- **Acceptance:** ✅ `Authentication:Provider=None` now registers a shared development authentication scheme for both web and backend startup via `ServiceDefaults/Auth`. ✅ `/registration/mandatory` and `/registration/aide` render without the missing `IAuthenticationService` exception. ✅ Backend profile endpoints resolve the shared development user and accept mandatory + AIDE profile saves locally. ✅ Added auth regression tests for a protected web route and profile endpoints (103/103 TUnit tests passed). ✅ Runtime evidence gathered with live Aspire resources: `GET https://localhost:7112/registration/mandatory` returned 200, `GET/POST https://localhost:7092/api/profile*` returned 200. ⚠️ Remaining unrelated blocker for full suite: `dotnet test --solution Bethuya.slnx --no-build` still fails in existing Playwright E2E coverage (network-changed/timeouts and missing Cloudinary credentials).

## [2026-03-21] Repair Squad Setup and Implement Extensible Identity System
- **Status:** done
- **Agent/Owner:** Squad Coordinator
- **Description:** Normalized `.squad/` workspace and implemented production-ready identity system with interchangeable Entra External ID, Auth0, and Keycloak strategies via `Authentication:Provider` config switch.
- **Acceptance:** ✅ Squad repaired. ✅ Identity system implemented with strategy pattern. ✅ `NullCurrentUserService` retained for dev mode. ✅ `InteractiveServer` pages protected with `[Authorize]` policies. ✅ Build: 0 errors, 0 warnings. ✅ Tests: 55/55 pass.

## [2026-03-17] Wire Event Drafting End-to-End (Create + List)
- **Status:** done
- **Agent/Owner:** Squad (Tank, Trinity, Switch) + Copilot CLI Coordinator
- **Description:** Connect Blazor UI to Backend API for event creation and listing. Replace hardcoded mock data with Refit-based API calls. Add DataAnnotations form validation and toast notifications. Covers CreateEventDialog, Home.razor, and Events.razor.
- **Acceptance:** ✅ CreateEventDialog persists events via POST /api/events. ✅ Home and Events pages load from GET /api/events. ✅ "New Event" button added to Events.razor. ✅ Server-side validation on POST/PUT (title, capacity, dates, createdBy). ✅ EventResponse DTO replaces raw entities. ✅ Success/error toast notifications integrated. ✅ data-test selectors on all interactive elements. ✅ E2E selectors fixed. ✅ TUnit tests: 64/64 pass. ✅ Solution builds: 0 errors, 0 warnings.

## [2025-07-17] Dashboard UX Revamp — Blazor Blueprint Components
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Decompose monolithic Home.razor into reusable Razor components using Blazor Blueprint (BbCard, BbButton, BbBadge, BbAlert, BbDialog) and Lucide icons. Match refreshed design mockup with golden glow effects, horizontal meta layout, dark theme.
- **Acceptance:** Home.razor is a thin orchestrator (~100 lines) composing AiInsightsBanner, StatCard, FeaturedEventCard, CreateEventDialog, EventCard components. All inline SVGs replaced with LucideIcon. Solution builds cleanly.

## [2025-07-18] TUnit Tests for Cloudinary Image Upload Feature
- **Status:** done
- **Agent/Owner:** Switch (Tester)
- **Description:** Write TUnit tests covering Event.CoverImageUrl model behaviour and ImageEndpoints validation logic (file size, content type, success path, boundary cases). Uses NSubstitute for IImageUploadService mock and ASP.NET Core TestHost for endpoint integration tests.
- **Acceptance:** ✅ EventCoverImageTests: 4 tests (default null, set via init, update, clear). ✅ ImageEndpointValidationTests: 8 tests (oversized reject, invalid content-type reject, 4 valid types parameterised, URL response, exact-limit accept, 1-byte-over reject, fileName forwarded). ✅ All 80 tests pass. ✅ Build: 0 errors, 0 warnings.

<!-- Add new tasks here -->

## [2026-07-31] PR5 lifecycle journeys + analytics read models
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Build PR5 foundation on top of PR4 by adding lifecycle journey progression and timeline projections for Community Passport members, plus projection/read-heavy dashboard metrics for retention, attendance, volunteer growth, and leadership funnel. Reuse existing event/registration/passport/ledger/opportunity foundations, keep writes unchanged, and add focused tests for projection correctness and API auth behavior.
- **Acceptance:** ✅ Added `CommunityJourneyReadModelService` with lifecycle journey progression and timeline milestone projections for authenticated members. ✅ Added organizer-only dashboard read-model endpoint exposing retention/attendance/volunteer growth/leadership funnel metrics. ✅ Updated shared Refit contracts in `ICommunityPassportApi`. ✅ Added focused TUnit coverage in `CommunityJourneyReadModelServiceTests` and `CommunityPassportEndpointTests`. ✅ `dotnet test tests/Hackmum.Bethuya.Tests/Hackmum.Bethuya.Tests.csproj -v minimal` passed (256/256).

## [2026-07-25] Surface social OAuth failures in Aspire telemetry
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Ensure social connection failures in `/authentication/social/*` and `/registration/social` do not fail silently by emitting structured logs + trace tags/events that appear in Aspire dashboard, while keeping user-facing error copy generic.
- **Acceptance:** ✅ Added structured social failure telemetry in `SocialProfileConnectionExtensions` for start-time misconfiguration, callback auth failure, remote provider failure, unsupported provider, and incomplete claim payload paths. ✅ Each failure now records sanitized log fields (provider, stage, error code, provider error, return path, trace id) and tags/events on the active request span (`bethuya.social.*`) so failures are visible in Aspire logs and traces. ✅ Updated `SocialProfileConnections.razor` to log social error-query context and previously silent load/save exceptions while preserving existing user-friendly error copy. ✅ `dotnet build src\\Bethuya.Hybrid\\Bethuya.Hybrid.Web\\Bethuya.Hybrid.Web.csproj --no-restore -v minimal` passed. ✅ `dotnet test tests\\Hackmum.Bethuya.Tests\\Hackmum.Bethuya.Tests.csproj --no-restore -v minimal` passed (229/229).

## [2026-07-24] Aspire Secrets Audit + aspire-secrets Skill
- **Status:** done
- **Agent/Owner:** Tank (DevOps & Infrastructure)
- **Description:** Audited all `AddParameter()` calls in `AppHost/AppHost/AppHost.cs` for correct use of `secret: true`. Created `copilot/skills/aspire-secrets/SKILL.md` skill to guide future additions.
- **Acceptance:** ✅ AppHost.cs audit complete — `cloudinary-api-key` and `cloudinary-api-secret` already marked `secret: true`; `cloudinary-cloud-name` correctly has no secret flag (public CDN identifier). ✅ `aspire-secrets` skill created with before/after examples, checklist, and user-secrets setup guide. ✅ Build: 0 errors, 0 warnings.

## [2026-04-06] Azure Deployment Readiness
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Prepared Bethuya for Azure deployment with azd + Aspire. Added `azure.yaml` (azd entry point), Azure Key Vault provisioning, AI provider parameters, `Bethuya.MigrationService` (EF Core migrations worker with WaitForCompletion dependency), Azure Monitor / Application Insights telemetry, always-on health check endpoints for Azure Container Apps probes, and `azure-deploy.yml` GitHub Actions workflow using OIDC federated credentials. Fixed `AllowedHosts` from "localhost" to "*" in production appsettings.
- **Acceptance:** ✅ `azure.yaml` created. ✅ Key Vault (`AddAzureKeyVault("vault")`) + AI parameters added to AppHost. ✅ `/health` + `/alive` endpoints exposed in all environments. ✅ Azure Monitor enabled (conditional on `APPLICATIONINSIGHTS_CONNECTION_STRING`). ✅ `AllowedHosts: "*"` in backend + web appsettings.json. ✅ `Bethuya.MigrationService` created + wired to AppHost with `WaitForCompletion`. ✅ `azure-deploy.yml` OIDC workflow created. ✅ Build: 0 errors, 0 warnings.
- **Pre-deploy prerequisite:** `dotnet ef migrations add InitialCreate --project src/Hackmum.Bethuya.Infrastructure --startup-project src/Hackmum.Bethuya.Backend`


## [2026-07-24] AI-Powered Date Recommendation via GitHub Copilot SDK
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Added "✨ Suggest Dates" button to CreateEvent page that calls the GitHub Copilot SDK (.NET) to recommend optimal event dates. Backend service wraps `CopilotClient` with system prompt containing HackerspaceMumbai community event patterns (Eventbrite + Meetup seed data). Architecture: CreateEvent.razor → Refit IEventApi → POST /api/agents/recommend-dates → DateRecommendationService → CopilotClient session. Supports auto-fill of date/time fields, loading/error/reasoning states, graceful degradation.
- **Acceptance:** ✅ `GitHub.Copilot.SDK` v0.2.1 NuGet added. ✅ CommunityEventPatterns seed data with Eventbrite/Meetup patterns. ✅ DateRecommendationService with singleton CopilotClient + session-per-request. ✅ POST /api/agents/recommend-dates endpoint in AgentEndpoints. ✅ Refit DTOs + method in IEventApi. ✅ "Suggest Dates" button with loading spinner, reasoning display, error handling. ✅ 7 TUnit ParseResponse tests + 2 bUnit UI tests. ✅ Build: 0 errors, 0 warnings. ✅ Tests: 89/89 pass.

## [2026-07-25] New User Profile — First-Login Detection & AIDE Registration Flow
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Ported the Visage project's first-login detection and attendee profile flow to Bethuya. On first login, users are redirected to `/registration/mandatory` (name, email, location, occupation) and then `/registration/aide` (optional accessibility, inclusivity, diversity, equity fields). Flow checks profile completion via `GET /api/profile/completion-status` and redirects from `Home.razor`. Mirrors Visage's `User.cs`, `MandatoryRegistration.razor`, and `ProfileCompletionStatusDto` patterns.
- **Acceptance:** ✅ `AttendeeProfile.cs` domain entity (mandatory + 21 AIDE fields). ✅ `IAttendeeProfileRepository` + `AttendeeProfileRepository` (EF Core). ✅ `AttendeeProfileConfiguration` (unique index on UserId). ✅ `DbSet<AttendeeProfile>` in `BethuyaDbContext`. ✅ DI registration. ✅ `ProfileContracts.cs` (backend contracts). ✅ `ProfileEndpoints.cs` (3 endpoints: completion-status, POST profile, POST aide). ✅ `IProfileApi.cs` (Refit + shared DTOs). ✅ `NewUserProfile.razor` + `AideProfile.razor` pages (InteractiveServer, Authorize). ✅ `Home.razor` profile check + redirect. ✅ CSS for both pages. ✅ Build: 0 errors, 0 warnings. ✅ Tests: 100/100 pass.

---

## Completed Tasks

## [2026-09-28] Preserve Luma approval and check-in milestones
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Map Luma approval_status to registration state, import only nonempty checked_in_at as attendance, update seeded Luma templates and passport projections without duplicating members, registrations, or attendance on later exports.
- **Acceptance:** TUnit covers pending → approved → checked-in replay, declined, blank check-ins, invalid statuses, and idempotent template seeding; document the two-pass organizer workflow. Keep changes local for manual verification.
- **Completion Evidence:**Full test suite passed (392/392) using isolated output paths to avoid disrupting the running Aspire web resource; `git diff --check` passed. The attached Luma export shape was checked: 540 rows (403 pending approval, 98 approved, 39 declined; 49 approved rows have a check-in timestamp). No production export was imported into a database. Changes remain local and unpushed.

<!-- Move done tasks here -->

## [2026-05-28] Polish curation profile header
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Fix the selected profile header so the avatar and registrant identity align like the wireframe, avoiding the empty horizontal gap caused by the name wrapping below the image.
- **Acceptance:** ✅ The selected profile header now keeps the avatar and identity in a compact side-by-side grid, with the history/projection summary aligned below the identity instead of stealing horizontal space. ✅ Live Playwright inspection on Rohan Das confirmed the identity column is beside the avatar and no longer drops below it. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore -v quiet` passed (184/184).


## [2026-05-28] Polish curation attendance etiquette card
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Redesign the selected profile attendance etiquette card into a compact horizontal reliability bar aligned with the wireframe, reducing wasted space in the profile section.
- **Acceptance:** ✅ The card now shows icon, title/subtitle, reliability score, and attended count in a polished single-row layout. ✅ Live Playwright validation on Naina Patel confirmed the panel is 82px tall with a 48px horizontal bar instead of the previous stacked layout. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore -v quiet` passed (184/184).

## [2026-05-28] Stabilize curation fairness budget chips
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Make Fairness Budget chips keep consistent dimensions across registrant selection changes and remove wasted space in the top rail highlighted in the screenshot.
- **Acceptance:** ✅ Metric chips now have fixed 6.35rem x 3.85rem geometry and stable internal value/label tracks. ✅ Group spacing and topbar padding are more compact, and the reserved rail height now matches the live topbar. ✅ Live Playwright validation confirmed all 9 chips stayed 102x62 before selection and after selecting two different registrants, with no horizontal overflow and a 1px topbar/workbench gap. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore -v quiet` passed (184/184).

## [2026-05-28] Synchronize curation fairness bar deltas
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Fix Fairness Budget chip overlap/gaps and ensure selected registrant impact deltas shown in queue/profile are reflected in the top Fairness Budget chips.
- **Acceptance:** ✅ Underrep/Inclusion no longer overlap, and Diversity/Cohort Health spacing is compact with 11px group gaps. ✅ The top bar now maps `Lang`, `Edu`, and `Inclusion` impact deltas back to the corresponding budget chips and no longer suppresses projections for accepted/selected registrants. ✅ Live validation on Mira Patel showed Gender, Underrep, Geo, Lang, Edu, and Inclusion chips receiving affected state and deltas matching the Impact if Approved panel, with no horizontal overflow. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-restore -v quiet` passed (184/184).

## [2026-05-28] Reflow fairness budget to two-row layout
- **Status:** done
- **Agent/Owner:** Copilot CLI
- **Description:** Place Core chips on the first row and Diversity + Cohort Health chips on the second row, keeping full chip names visible and renaming Underrep to Access Equity.
- **Acceptance:** Core renders as row 1, Diversity and Cohort Health render as row 2, chip labels are not ellipsized (except long term replaced by Access Equity), and tests/live UI checks pass.
## [2026-10-05] Community Graph V1
- **Status:** done
- **Plan:** Inspect approved design and existing participation data; add TUnit coverage for evidence-derived graph; implement graph exploration and Passport preview using existing architecture; validate build, render tests and targeted Playwright screenshots.
- **Validation (2026-10-06):** Build passed with zero warnings/errors; 344/344 TUnit tests passed; Playwright for .NET graph flow passed against Aspire/PostgreSQL, with desktop and mobile screenshots in tests/Hackmum.Bethuya.E2E/bin/Debug/net10.0/artifacts/community-graph. Code and .NET performance reviews completed; coordinate alignment and evidence ownership findings fixed.
- **Delivery:** Authenticated /community-graph, ledger verification/target migration, evidence-driven recommendations, privacy-filtered graph and development-only fixtures. Production records require trusted verification; no automatic legacy backfill.

## [2026-10-06] Aspire Community Graph seed command
- **Status:** done
- **Plan:** Add a backend dashboard command using the existing development seed endpoint and typed Refit contract; verify command registration and execution.
- **Validation:** Registered and successfully executed seed-community-graph through the running Aspire resource command API. Build passed with zero warnings/errors; code review found no issues.

## [2026-10-06] Align Community Graph with app branding
- **Status:** done
- **Plan:** Replace screenshot-specific colors and typography with existing app theme tokens; preserve graph semantics and layout; build and capture Playwright desktop/mobile visual proof.
- **Validation:** Web build passed with zero warnings/errors. Playwright graph flow passed; captured desktop, 693x648 compact, and mobile screenshots. Replaced hard-coded screenshot palette with shared dark-gold theme tokens and inherited app typography.

## [2026-10-06] Restore accessible Community Graph category colors
- **Status:** done
- **Plan:** Restore distinct original entity colors, semantic indicators and graph selection accents while retaining Bethuya surfaces and branding; verify contrast and Playwright screenshots.
- **Validation:** Build and Playwright graph flow passed. Original six-color entity palette restored consistently across nodes, edges, filters and legend, while retaining branded surfaces. Minimum calculated contrast across background/card/hover surfaces: 6.69:1 category text and 4.72:1 edges at 80% opacity; labels, symbols and dashed recommendation links remain non-color cues. Desktop/compact/mobile screenshots refreshed.

## [2026-10-06] Graph focus navigation
- [ ] Separate selection from focus; double-click any node or use Passport action to explore its immediate ledger-backed connections, with Back navigation and preserved filters.
- [ ] Validate with TUnit render coverage and Playwright visual proof.

- Implemented graph focus navigation: single-click inspection, double-click/Passport exploration for every node kind, one-hop evidence connections, Back history, existing filters retained.
- Validation: web rebuild passed with zero warnings/errors; 5/5 TUnit render tests passed. Earlier Playwright run captured project-focus.png (visually reviewed). Full E2E rerun blocked: active Aspire instance now belongs to another worktree and lacks graph seed endpoint; did not interrupt it.

## [2026-10-06] Complete browser verification
- [ ] Start this worktree in isolation, discover its endpoints, run full graph flow including every node kind and responsive screenshots, fix failures and record evidence.

- [x] Full Playwright graph verification passed against this worktree at https://localhost:55515 (1 flow, 0 failures). Covered all seven node kinds, single-click vs double-click, keyboard Passport action, Back history, ledger proof, search/no-results/reset, discovery filters, health toggle, desktop/693px/390px layouts and no mobile page overflow. Captured all node focus screenshots and reviewed opportunity/mobile proof.

## [2026-10-07] Community Graph security and performance review
- [ ] Review authorization/privacy, verification ingestion and dev-only seeding; examine query/render bounds and report actionable findings with validation limits.

- [x] Security/performance review completed. Confirmed P2 shared-attendance evidence amplification (synthetic valid 400-entry input yields 26,080 serialized proof copies, about 19.3 MB). Authorization questions: automatic profile provisioning grants default-community access; pre-existing ingestion identity resolution is global across communities. Existing graph checks 10/10 passed; backend/web transitive vulnerability scans clean against current NuGet sources. No production code changed; load targets not benchmarked.

## [2026-10-07] Record accepted authorization decisions
- [x] User confirmed Passport creation establishes community membership and graph access without separate approval; elevated privileges remain role-based.
- [x] User confirmed global ledger identity resolution is intentional. Governance belongs at source authority, provenance, auditing and verification boundaries.
- Evidence-duplication performance finding remains open; these decisions close both authorization questions.

## [2026-10-08] Commit and push Community Graph
- [ ] Stage feature, documentation and tests; run staged code/performance reviews and checks; commit and push a codex branch. Retain acknowledged evidence-amplification finding as open.

- Pre-commit validation: 346/346 TUnit tests passed; staged code-review and .NET performance review completed with no new blockers. Prior full graph Playwright flow passed. Local Codex configuration and extracted design references excluded from commit.

## [2026-10-08] Resolve PR 64 review
- [ ] Normalize graph evidence transport with regression budget; separate discovery consent; validate verified event targets; use EventId; make seeder replay safe; narrow seed-command catch.
- [ ] Test, review staged changes, update PR description, push fixes and resolve addressed threads; document false-positive fixed-relative-path warnings.

- [x] PR64 valid findings fixed: normalized evidence IDs (dense regression under 2 MB), independent discovery consent, verified event requirements, typed EventId dictionary, transient-safe seed replay, filtered seed command exceptions. Six Path.Combine warnings rejected because appended segments are fixed relative literals or fixed test-kind suffixes.
- [x] Validation: 350/350 TUnit tests and full Playwright graph flow passed. Staged code/performance reviews found no blockers and confirmed prior P2 resolved. Explain-diff review: graph response/client, source validation, development seeding and tests; existing authorization decisions retained. API/client must deploy together for EvidenceIds contract.
## [2026-09-30] Build Homepage v3 Community Command Center
- **Status:** done
- **Agent/Owner:** Copilot Coding Agent
- **Description:** Replace the event-centric root dashboard with a role-aware organizer command center backed by deterministic rule-based intelligence behind stable shared interfaces. Preserve the current member dashboard at `/member/home`, add meaningful top-level workspace destinations, and keep the UX ready for future live intelligence providers.
- **Acceptance:** ✅ `/` answers what changed, what needs attention, and what to do next for Community Administrator, Event Organizer, Volunteer Lead, and Mentorship Lead variants. ✅ Strategic/Event mode is explainable and manually overridable without hiding critical warnings. ✅ Current dashboard remains at `/member/home`. ✅ Every exposed workspace link resolves. ✅ TUnit/bUnit, targeted Playwright, responsive visual proof, and builds pass. ⚠️ Aspire live health is blocked by a pre-existing EF pending-model migration failure; backend and migration logs were captured, and the backend-independent UI was verified through the standalone Web host.
## [2026-10-01] Fix migration startup and validate Homepage v3 through Aspire
- **Status:** done
- **Agent/Owner:** Copilot Coding Agent
- **Description:** Identify and resolve the EF pending-model migration drift that prevents `migration-service`, `backend`, and `web` from becoming healthy, then run Homepage v3 Playwright tests against the actual Aspire Web endpoint.
- **Acceptance:** ✅ Replaced the undiscoverable hand-written migration with a metadata-complete EF migration and synchronized snapshot. ✅ The migration reconciles both canonical databases without the column and databases created while the historical migration incorrectly included it. ✅ `has-pending-model-changes` reports no drift. ✅ Fresh isolated Aspire startup finishes migration and reports healthy PostgreSQL, backend, and web resources. ✅ Three targeted Playwright tests pass against the Aspire Web HTTPS endpoint, including desktop/mobile screenshots and relocated member-dashboard navigation. ✅ Full solution build passes with 0 warnings and 0 errors.

## [2026-09-21] Organizer Import Wizard UI
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Add the organizer-facing `/imports` Blazor wizard for event/source selection, CSV/XLSX upload, Dry Run preview, and commit, backed by typed Refit contracts.
- **Acceptance:** Full solution builds cleanly; import wizard bUnit render coverage passes; existing test suite remains green.

## [2026-09-21] Fix import authorization findings
- **Status:** done
- **Agent/Owner:** Copilot
- **Description:** Enforce batch/event ownership or admin access on import operations and owner/system/admin access on user template reads and clones.
- **Acceptance:** ✅ Unauthorized users cannot read, replay, preview, list, clone, or commit other users' import data/templates. ✅ Template ownership regression tests pass. ✅ `dotnet build Bethuya.slnx --no-restore -v:minimal` passes with 0 warnings/errors. ✅ `dotnet test tests\Hackmum.Bethuya.Tests\Hackmum.Bethuya.Tests.csproj --no-build -v q` passes (371/371).

- [x] Dashboard event cards show registered / pending / approved / checked-in counts for organizers (`GET /api/import/events/registration-summaries`); import template select shows the template name instead of its id.

- [x] Curation nav link appears for Admin/Curator once active registrations exceed capacity (`GET /api/curation/{eventId}/availability`); `/imports?eventId=` now counts as event context.

## 2026-09-30 — Pre-commit import performance review

- [x] Eliminate the redundant full-file upload allocation.
- [x] Avoid quadratic registration-email matching and unnecessary entity tracking.
- [x] Preserve case-insensitive registration matching with mixed-case regression coverage.
- [x] Add an indexed normalized-email lookup for community-member resolution.
- [x] Parallelize independent dashboard event and registration-summary requests.

## [2026-10-02] Homepage v3 architectural refinement — Operations vs Participation
- **Status:** done
- **Agent/Owner:** Copilot Coding Agent
- **Description:** Split the homepage into two surfaces resolved from persona claims: one shared Community Operations Command Center (Admin / Organizer / Volunteer Lead / Mentorship Lead — identical layout, role-aware content) and a Community Participation homepage (visitor onboarding and member journey). Add the People To Watch module between Community Insight and the Attention Queue, generalize Upcoming Events into Upcoming Touchpoints, add Quick Actions to the rail, and make Strategic vs Event hierarchy unmistakable.
- **Acceptance:** Operations personas share one layout with genuinely role-specific attention sets; participation personas never render snapshot, attention, review, approval, or deadline modules; People To Watch renders between insight and attention; Event mode reorders hierarchy and promotes deadlines; docs updated; bUnit/TUnit + Playwright pass; solution builds clean.
- **Evidence:** 461/461 TUnit+bUnit tests pass; solution build succeeds with 0 warnings and 0 errors; migration-service, backend, and web reached healthy state; final targeted Playwright suite passes 4/4; security and performance reviews found no actionable issues; final code-review findings were fixed and regression-tested.

## [2026-10-09] Resolve PR64 merge conflicts
- [ ] Merge latest main preserving Passport and Graph services, contracts, seed commands, schema fields and upstream enum values; test and review before pushing.

- [x] Resolved all seven merge conflicts with origin/main 53f06a1, preserving both features. Integrated Private visibility, granular consent and project-contribution compatibility. 506/506 tests passed. Independent code review cleared the privacy integration fix; performance review found no blockers. Explain-diff: merge integrates upstream Passport/import work; no new infrastructure or package choices beyond main.

## [2026-10-09] PR64 legacy ingestion review
- [ ] Preserve unverified legacy mentorship/speaking ingestion while enforcing verified graph targets; add regression tests, review, push and resolve thread.

- [x] Legacy unverified speaking/mentorship inputs preserved; verified targets and supplied-target validation retained. 507/507 tests passed, staged code/performance reviews clean. Explain-diff: two validation guards plus regression; no schema, API shape or UI change.

## [2026-10-17] Fix AppHost NuGet security restore failures
- [x] Verified advisory fixes and updated central ASP.NET Core/cryptography pins to 10.0.13, MessagePack to 3.1.12 (preserving newer main during merge), and required Extensions dependencies to 10.0.13. AppHost restore and build pass (0 warnings/errors); AppHost/backend/web/migration transitive audits report no vulnerable packages; TUnit suite passes 516/516. No audit suppressions added.

## [2026-10-17] Merge security restore fix into main
- [x] Staged code review approved; final dependency restore passes with main's MessagePack 3.1.12 preserved. Prepared for merge into local main. Earlier TUnit run passed 516/516; final rerun was blocked by running backend DLL locks.

## [2026-11-20] Track B explicit archive publication
- [x] Replace lifecycle-triggered archive writes with organizer preview/confirmation, durable outbox processing, deterministic Draft PR publication, exact-path adoption, on-demand status refresh, and safe date/path validation. Full TUnit suite passed 535/535.

## [2026-11-20] Refuse multiline YAML metadata values safely
- [x] Detect block-scalar and continued/multiline forms before replacing managed values while preserving safe simple scalar behavior.
- [x] Add focused regression tests for literal/folded block headers and related multiline forms; full TUnit project passed 551/551.

## [2026-11-20] Republish changed archive projections
- [x] Compare existing publication branch file contents directly with the current candidate so stale projections trigger an update.
- [x] Add fake GitHub regression coverage for a changed projection with an unchanged target and verify existing retry behavior.

## [2026-11-20] Bind archive publication to confirmed content
- [x] Preserve the confirmed target snapshot with the durable publication request and reject changed targets before GitHub writes.
- [x] Read preview files from one branch-ref snapshot; test changed-target refusal and retry behavior after partial publication.

## [2026-11-22] Explicitly authorized package security upgrades
- [x] Upgrade HtmlSanitizer to 11.0.26 and Aspire to 17.0.0, with required transitive minimum alignment. Preview-only Foundry/Keycloak packages remain unchanged.
- [x] Include the explicitly approved bUnit 2.15.2 compatibility migration required by HtmlSanitizer 11, preserving all existing test assertions and TUnit. Remove the obsolete NU1608 suppression.
- [x] Include the explicitly approved Aspire 17 AppHost SDK/API migration, preserving resource names, paths, launch-profile choices and existing configuration.
- [x] Use latest stable .NET 10 WebAssembly servicing packages, 10.0.15; .NET 11 packages require an excluded target-framework migration.
- [x] Normal solution restore and full Release build pass with zero warnings/errors. Release TUnit passes 605/605, zero skipped. All 17 solution projects report no vulnerable packages; no live archive writes, AppHost startup or deployment.

## [2026-11-28] Fix CI red on main and secret scan validation (issue #83)
- **Status:** done (code complete; GitHub Actions not executed locally)
- **Agent/Owner:** Claude
- **Description:** Pin the E2E job to ubuntu-24.04 (Playwright 1.60 lacks ubuntu26.04 Chromium support); replace the SQL Server service/wait/connection strings with PostgreSQL (Npgsql is the only DB provider) and set BETHUYA_BACKEND_URL/ASPIRE_BACKEND_URL for E2E; add top-level `permissions: contents: read` to ci.yml; move `secrets.GITLEAKS_LICENSE` out of step `if:` expressions into job `env:` in security-scan.yml. Out of scope (remains open in #83): azure-deploy gating and SHA-pinning of actions.
- **Acceptance:** Workflow files are valid YAML and reference no SQL Server artifacts for E2E; `secrets` is never referenced in a step `if:`; ci.yml declares least-privilege permissions. Cannot run GitHub Actions locally; verification is by reading plus YAML parse.

## [2026-11-28] Require authorization on approval API endpoints (issue #70)
- **Status:** done (Release build 0 errors/0 warnings; new tests compile but could not execute: Windows Application Control blocks TUnit.Core.dll)
- **Agent/Owner:** Claude
- **Description:** Apply explicit policies to every `/api/approvals` route instead of relying on the opt-in global fallback: read routes require `RequireOrganizerOrCurator`, approve/reject require `RequireOrganizer`.
- **Acceptance:** Endpoint tests cover anonymous (401), attendee (403) on read and mutation, curator read allowed and curator mutation forbidden, organizer read and mutation allowed (200), and no state change on denied mutations.
