# Civitas Feature Specifications (Spec-Kit)

**Civitas** uses lightweight **Spec-Kit** artifacts under `specs/` to specify, plan, and verify major feature epics (such as `#10`, `#11`, `#12`, `#13`, and `#14`) before implementation begins.

## When to Create a Spec

- **Required:** Multi-slice feature epics (`#10`, `#11`, `#12`, `#13`, `#14`), cross-cutting simulation mechanics, persistence/savegame schemas, or `F1`–`F7` command ledger workflows.
- **Not required:** Small documentation edits, CI/tooling hygiene chores, or single-concern bug fixes tracked directly in a GitHub issue.

## Directory Layout & Required Files

Create one directory per feature epic using a 3-digit prefix and lowercase ASCII kebab-case slug (`^\d{3}-[a-z0-9]+(?:-[a-z0-9]+)*$`):

```text
specs/<NNN>-<slug>/
  spec.md    # Requirements, gameplay/simulation rules, invariants, **GitHub Issue:** #N
  plan.md    # Architecture & layering plan, affected projects, validation strategy
  tasks.md   # Ordered implementation and verification tasks (- [ ] T001 ...)
```

### Minimum Contract

1. **`spec.md`** — Declares a structured `**GitHub Issue:** #<N>` (or full GitHub issue URL) line, states deterministic/architecture invariants, and defines observable acceptance criteria (invariants and acceptance quality are verified during Tri-Family design review).
2. **`plan.md`** — Declares the matching `**GitHub Issue:** #<N>` line, confirms `Civitas.Core` zero-NuGet purity and Pointy-Top hex rules ([ADR-0001](../docs/adr/0001-hex-topology-and-headless-dotnet-core.md)), and lists required build/test gates.
3. **`tasks.md`** — Contains ordered `- [ ] TNNN` tasks including explicit automated verification tasks (`dotnet test`, unit tests, architecture tests, or `--headless-check`).

## Automated Verification

Run the governance check locally and in CI:

```powershell
./scripts/Test-SpecKitGovernance.ps1
```

The script passes cleanly when no feature directories exist yet (only `specs/README.md`) and enforces directory naming, required files, matching structured issue metadata, and automated test tasks as soon as any `specs/<NNN>-<slug>/` folder is added.

## Related Documents

- [Agent Workflow & Governance](../AGENTS.md)
- [Game Vision & Technical Architecture](../docs/game-vision.md)
- [ADR Index](../docs/adr/README.md)
