# Civitas agent instructions

These instructions govern human-first, AI-assisted engineering in **Civitas**. Read only the task-relevant entries in the [instruction index](.github/instructions/instructions-index.md) alongside [docs/game-vision.md](docs/game-vision.md) and the [ADR index](docs/adr/README.md).

## Working agreement

- **Human-First Principle:** The human maintainer owns product vision, gameplay rules, material architecture trade-offs, scope priorities, licensing, publication, and any decision that incurs external cost.
- **Slice Discipline:** Keep each slice focused on one coherent concern, at most ~25 files, on a dedicated branch inside an isolated Git worktree under `artifacts/worktrees/<slug>`.
- **Never Edit the Primary Checkout as a Slice Writer:** Coordinate path locks via SwarmBus (`workspace_id: civitas`) before editing. Never commit directly to `main`.
- **Development-Phase Compatibility Rule:** During the development phase, save-game backward compatibility is not required; change generation and save formats freely and regenerate samples/tests.
- **Conventional Commits:** Write clear English [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/) referencing the tracking GitHub issue (`(#N)`).
- **Evidence-Based Handoffs:** Report exact commands run, Debug/Release build and test results, and any remaining gates.

## Smart-Council & Iterative Tri-Family delivery

Substantive product, gameplay mechanics, UI/UX, and architecture questions default to **Smart-Council** across the three Frontier Families (**Anthropic / P1**, **OpenAI / P2**, **Google / P3**). Operational execution slices use the solo writer lane while honoring Tri-Family review gates by slice class:

| Class | Scope | Gate |
| --- | --- | --- |
| **H** | Persistence/savegame schemas, deterministic simulation core invariants, security boundaries | Design Go + unanimous Tri-Family `PASS` |
| **M** | Gameplay mechanics, world/hex systems, MonoGame rendering, `F1`–`F7` ledgers | Design Go (or approved issue spec) + unanimous Tri-Family `PASS` |
| **L** | Documentation, ADRs, comments, or `<=3`-file non-behavioral fixes | Single-family fast path with independent verification |

### Max-Round-Breaker (`N = 3`)
1. **Plan -> Implement -> Review (Round `1..3`):** Fix review findings only while fewer than `3` review rounds have executed and a specific finding has fewer than `2` failed fix attempts.
2. **Hard Escalation:** If Round `3` completes with unresolved findings (or the same finding fails twice), stop automated churn immediately and escalate to the human maintainer with the exact revision, attempted fixes, and options.

## Repository map

| Path | Responsibility |
| --- | --- |
| [`Civitas.slnx`](Civitas.slnx) | Root Visual Studio `.NET 10` solution |
| [`src/Civitas.Core`](src/Civitas.Core) | Engine-free simulation core, Pointy-Top hex topology, edge masks, chunk dimensions |
| [`src/Civitas.Client`](src/Civitas.Client) | MonoGame `DesktopGL` client, dual orthographic camera (`90°` 2D <-> `32°` 2.5D), input & UI |
| [`tests/Civitas.Core.Tests`](tests/Civitas.Core.Tests) | Deterministic unit tests for simulation and hex geometry |
| [`tests/Civitas.Architecture.Tests`](tests/Civitas.Architecture.Tests) | Dependency-boundary tests guarding `Civitas.Core` purity |
| [`docs/`](docs) | [Game Vision](docs/game-vision.md) and [Architecture Decision Records](docs/adr/README.md) |

## Architecture & determinism rules

- **Strict `Civitas.Core` Purity:** `Civitas.Core` targets plain `net10.0` with **zero** external NuGet dependencies and **zero** references to `MonoGame*`, UI frameworks, or `Civitas.Client` ([ADR-0001](docs/adr/0001-hex-topology-and-headless-dotnet-core.md)).
- **Pointy-Top Hexes Directly:** Use `HexCoord`, `HexDirection`, `HexEdgeMask`, and `HexMapDimensions` directly. Do not introduce `IMapTopology` or square-grid abstractions.
- **Deterministic Simulation:** Simulation state transitions in `Civitas.Core` must use deterministic integer arithmetic and explicit seeded RNG—never `DateTime.Now`, unseeded `Random.Shared`, or platform-dependent floating-point side effects.
- **Zero-Warning Quality Bar:** `Release` builds enforce `AnalysisMode=All`, `EnforceCodeStyleInBuild=true`, `TreatWarningsAsErrors=true`, and `NuGetAuditMode=all`. Write clean, idiomatic C# rather than suppressing analyzer rules.

## Visual-Gate (Binding for Visual, 3D, UI, Planet & Star-System Changes)

Every visual, 3D, UI, planet, or star-system change must pass this mandatory Visual-Gate before moving to `In Review`:

- **Real Rendered Godot In-Game Screenshots Required:** No visual/3D/UI issue may move to `In Review` without **real rendered Godot in-game screenshots** (both **close-up** and **overview**) inspected with critical player-eye vision and shared with the Maintainer.
- **Green Tests & Headless Exit 0 Are Not Enough:** Passing unit/architecture tests and `godot_console --headless ... --quit` (`Exit 0`) verify compilation and scene bootstrap only—they are **never** sufficient proof of visual quality, framing, lighting, materials, or UI legibility.
- **No Untextured C# Primitive Placeholders ("Chess-Pawn" Ban):** Visible 3D props, units, wonders, structures, and orbital planet/moon spheres must use textured meshes and PBR assets (`GLB`/textured materials) rather than bare untextured C# primitive stacks (`CylinderMesh`/`SphereMesh`/`BoxMesh`).
- **Gameplay Plausibility Check:** Visuals and spawned content must match world/biome physics and game rules (e.g., gas giants must not spawn terrestrial ox-cart settlers; orbital/surface props must match their host body and terrain).

## Build & validation gates

Run all checks from the repository/worktree root before handoff:

```powershell
dotnet build Civitas.slnx -c Debug
dotnet test Civitas.slnx -c Debug --no-build
dotnet build Civitas.slnx -c Release
dotnet test Civitas.slnx -c Release --no-build
dotnet run --project src/Civitas.Client/Civitas.Client.csproj -c Release --no-build -- --headless-check
./scripts/test-mutation-diff.ps1
git diff --check
```

### Relative Markdown link verification

Verify that every relative link in tracked and untracked Markdown files resolves cleanly:

```powershell
foreach ($file in (git ls-files --cached --others --exclude-standard -- '*.md')) {
  if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { continue }
  $html = (ConvertFrom-Markdown -LiteralPath $file).Html
  foreach ($match in [regex]::Matches($html, '(?i)\b(?:href|src)="([^"]+)"')) {
    $url = [System.Net.WebUtility]::HtmlDecode($match.Groups[1].Value)
    if ($url -match '^(?:[a-z][a-z0-9+.-]*:|/|#|\?)') { continue }
    $target = [uri]::UnescapeDataString(($url -split '[?#]', 2)[0])
    $directory = Split-Path -Parent (Get-Item -LiteralPath $file).FullName
    if (-not (Test-Path -LiteralPath (Join-Path $directory $target))) {
      throw "Broken relative link in ${file}: $url"
    }
  }
}
```
