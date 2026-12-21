# Bethuya

Community event platform for HackerspaceMumbai (.NET 10, Aspire, Blazor, TUnit).

**Principle:** AI *drafts*, humans *approve*, community *owns*.

## Domain & Security Guardrails (Irreducible Judgment)
- **Planner / Facilitator / Reporter:** Never auto-publish; outputs are drafts requiring explicit human approval.
- **Curator (PII / sensitive):**
  - Never auto-accept or auto-reject attendees; return `PendingReview` proposals with `RequiresHumanApproval = true`.
  - Never infer demographic or sensitive traits from names, emails, or free text; use only explicit, consented `InclusionSignals`.
  - Never expose PII in logs, explanations, or outputs; suppress small cohorts below `kAnonymityThreshold`.
  - Route sensitive/PII workloads only through local Foundry Local (`DataSensitivity.Sensitive`).
- **AI prompt safety:** Validate/sanitize user-supplied text before placing it into agent prompts; avoid raw string interpolation of untrusted inputs.
- **ACA secrets:** When adding `AddParameter(..., secret: true)` for Azure Container Apps, bridge secrets via Key Vault (`AddBridgedSecret`) and avoid raw boolean/unsupported literal values in Bicep environment wiring.

## UI & Persistence Judgment
- Prefer Blazor Blueprint (`BlazorBlueprint.Components`, `BlazorBlueprint.Icons.Lucide`) before custom HTML/CSS; comment custom CSS explaining what BB lacks.
- For `InteractiveServer` uploads, preload global JS in `App.razor` (and MAUI shell) rather than runtime `import()` of `_content/...` assets.
- Use `data-test` attributes for Playwright/bUnit selectors.

## Verify
- `dotnet test --project tests/Hackmum.Bethuya.Tests/Hackmum.Bethuya.Tests.csproj --no-restore -p:NuGetAudit=false -- --treenode-filter "/*/*/ClassName/*"` (TUnit uses Microsoft.Testing.Platform filters, not `--filter`).
- Mechanical rules (CPM, TUnit-only (excl. Playwright MSTest E2E), no raw `HttpClient`, EF execution strategy, RCL boundaries, auth render mode, BB `data-test` reflection, `UseSecurityDefaults`, `AppHost` ACA guards, MAUI JS preload parity, no `EnsureCreated`, Aspire hyphen rule, Refit↔route parity) are enforced by `ArchitectureConventionsTests`.
