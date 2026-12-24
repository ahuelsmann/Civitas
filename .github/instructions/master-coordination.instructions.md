---
description: 'Master coordination, isolated worktree discipline, SwarmBus locking, Tri-Family review gates, and AGENTSflow v4.5.0 System Audit governance.'
applyTo: 'AGENTS.md,.github/instructions/**,specs/**'
---

# Master Coordination (`AGENTSflow v4.5.0`)

[AGENTS.md](../../AGENTS.md) defines the shared working agreement and Tri-Family delivery gates. This guide defines operational slice coordination, path locking, and the `Plan -> Implement -> Review -> Audit` lifecycle for **Civitas**.

## Isolated Worktree & SwarmBus Lock Rules

- **Never Edit Root `main`:** Every code, CI, or documentation slice runs in a dedicated Git worktree outside the primary checkout (e.g., `artifacts/worktrees/<slug>` or an adjacent `Civitas-wt/<slug>` directory) on a dedicated task branch.
- **Acquire `SwarmBus` Path Locks First:** Before editing any repository file, claim affected repository-relative path globs via `mobai-swarm-bus` (`bus_locks`, `workspace_id: "civitas"`). Never start parallel edits inside an area locked by another active slice.
- **Keep `Civitas.Core` Pure & `nuget.org` Strict:** `src/Civitas.Core` stays at `0` external NuGet packages (`net10.0`), and `nuget.config` remains strictly pinned to `nuget.org`.
- **Clean Integration & Lock Release:** Sync task branches by merging current `origin/main` (never force-push a shared branch or rewrite `main`). Once all local checks and required Tri-Family reviews pass, the designated integrator lands a clean fast-forward onto `main`, removes the temporary worktree and local branch, and releases all `bus_locks`.

## Delivery Lifecycle: `Plan -> Implement -> Review -> Audit`

1. **Plan:** For major feature epics (`#10`–`#14`), create `specs/<NNN>-<slug>/{spec.md,plan.md,tasks.md}` per [specs/README.md](../../specs/README.md). Keep each execution slice small (`~25` files max, one coherent concern).
2. **Implement:** Write deterministic code and tests in the isolated worktree. Verify locally with:
   - `./scripts/Test-LineEndings.ps1`
   - `./scripts/Test-DocumentationLinks.ps1`
   - `./scripts/Test-SpecKitGovernance.ps1`
   - `dotnet format whitespace --folder . --verify-no-changes`
   - `dotnet build Civitas.slnx -c Release` (`0` warnings, `0` errors)
   - `dotnet test Civitas.slnx -c Release --no-build --logger trx --results-directory artifacts/test-results`
   - `./scripts/Test-TestRunResults.ps1 -Path artifacts/test-results -MinimumPassed 25 -MinimumFiles 2`
3. **Review:** Before moving a graphics, UI, or 3D slice to **In review**, record the rendered near and far images
   required by the [visual review gate](../../AGENTS.md#visual-review-gate). Route changes through independent cross-family review (`P1` Anthropic, `P2` OpenAI/Codex, `P3` Google/Antigravity) according to slice risk class (`H`, `M`, `L`) in [AGENTS.md](../../AGENTS.md), honoring the `Max-Round-Breaker (N = 3)`.
4. **Audit:** Run the cold-eye `system-auditor` gate on `main` whenever a mandatory trigger fires.

## System Audit (`system-auditor`, Cold-Eye / Zero-Diff)

The `system-auditor` runs strictly **read-only and zero-diff** against `main`. It never edits code inside an audit pass; any finding is queued as a targeted follow-up slice through the standard delivery flow.

### Four Audit Axes

| Axis | Primary Profile | Scope |
| --- | --- | --- |
| 1. Live Runtime & Real-Data Probe | `P2` | Verify Release/Debug builds, TRX test-result guards (`Test-TestRunResults.ps1`), and non-destructive headless checks (`--headless-check`) on `main`. |
| 2. Cross-Slice & Contract Invariants | `P1` | Audit `Civitas.Core` zero-NuGet purity, Pointy-Top hex math, cylindrical wrap bounds, `MapScale`, deterministic integer arithmetic, and enum/contract consistency. |
| 3. Holistic Product & UI/UX Walkthrough | `P3` | Verify alignment with [docs/game-vision.md](../../docs/game-vision.md), dual orthographic camera (`90°` 2D <-> `32°` 2.5D), `F1`–`F7` ledgers, and user-facing docs. |
| 4. Governance, Spec-Kit & Board Drift | Shared | Validate `specs/`, `Test-SpecKitGovernance.ps1`, `Test-DocumentationLinks.ps1`, `Test-LineEndings.ps1`, `bus_locks`, and GitHub issue state. |

### Mandatory Triggers & Stamping

Trigger a `system-auditor` pass when any of the following occurs:

1. **Multi-slice closure or release cut:** Completing a multi-slice feature epic (`#10`–`#14`) or preparing a release tag.
2. **Global contract, config, or enum addition:** Changing `Civitas.slnx`, `Directory.Build.props`, `Directory.Packages.props`, `nuget.config`, `.github/workflows/`, or cross-slice domain enums/contracts.
3. **Periodic cadence:** Due at `8` merged commits on `main` since the last recorded `last_audit_sha` (and overdue for `>= 8` merged commits), keeping audit intervals `<= 8` commits.

Upon starting an audit, publish `lifecycle_phase: "auditing"` via `bus_project_sync`. Upon `PASS`, stamp `last_audit_sha` and `last_audit_at_utc` via `bus_project_sync`.
