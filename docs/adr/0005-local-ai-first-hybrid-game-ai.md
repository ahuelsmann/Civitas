# ADR-0005: Local AI First — Hybrid Game AI, World Storytelling & `Nucleora.AI.Abstractions` Boundary

- **Status:** Accepted *(Architecture Spike; implementation slices deferred to M4 / post-Steam baseline)*
- **Date:** 2026-12-15
- **Tracking Issue:** [#64](https://github.com/ahuelsmann/Civitas/issues/64)
- **Related Issues & ADRs:** [Steam Support (#1)](https://github.com/ahuelsmann/Civitas/issues/1), [Domain Event Bus & Chronicle (#46)](https://github.com/ahuelsmann/Civitas/issues/46), [ADR-0001](0001-hex-topology-and-headless-dotnet-core.md), [ADR-0003](0003-godot4-dotnet-client-engine.md), [ADR-0004](ADR-0004-layered-solution-architecture.md), `AGENTSflow ADR-0005 (Nucleora)`

## Context

**Civitas** is an offline-capable, turn-based 4X grand strategy game targeting Windows Desktop and Steam ([`#1`](https://github.com/ahuelsmann/Civitas/issues/1)) built on a strict three-layer .NET 10 architecture ([ADR-0004](ADR-0004-layered-solution-architecture.md)):

- `Civitas.Core` (`net10.0`, `0` NuGet packages) owns deterministic Pointy-Top hex simulation, `PlanetMapGenerator` (row-level `Parallel.For` in Q30 fixed-point arithmetic), `DeterministicAiEngine` (`ExplorationPlanner`, `ExpansionAndEconomyPlanner`, `BorderAndDefensePlanner`, `DiplomacyPlanner`), and `IDomainEvent` emission.
- `Civitas.Application` (`net10.0`) owns Godot-free presenters, `CampaignEventLogService` (`#46`), `ILocalizationService` (`en-US` / `de-DE`), `UserSettingsService`, and async campaign generation/save services.
- `Civitas.Client` (`Godot.NET.Sdk/4.7.2`) owns Vulkan Forward+ 3D/2D rendering, `MultiScaleCameraRig`, and `CivitasClientCompositionRoot`.

Spike `#64` evaluates how **Local AI First** (small quantized open-weights LLMs running locally with zero mandatory internet, zero API keys, and zero per-token costs) can enrich **Civitas**—and align with the shared modular framework **`Nucleora`** (`Nucleora.AI.Abstractions`) alongside `MONEYflow` (`ILlmClient`) and `AGENTSflow`—without violating deterministic gameplay, frame-time budgets, or offline playability.

---

## Decision

### 1. Strict Hybrid Boundary: Deterministic Core vs. Optional Local AI

1. **`Civitas.Core` Remains 100% Deterministic (`0` NuGet, `0` LLM Calls):**
   - Savegames, replays, world-seed terrain/planet generation (`PlanetMapGenerator`, `GalaxyGenerator`), combat resolution, border rules, economy yields, and `DeterministicAiEngine` turn decisions MUST remain pure, deterministic integer/fixed-point C#.
   - `CoreDependencyBoundaryTests` continues to enforce zero NuGet packages and zero external dependencies in `Civitas.Core`.
2. **Optional, Asynchronous, Fail-Closed Enhancement in `Civitas.Application`:**
   - Local AI operates strictly above `Civitas.Core` through an application-layer port (`ICivitasAiAdvisor`) backed by a provider-agnostic `Nucleora.AI.Abstractions` contract (`ILlmClient`).
   - Every AI call is **asynchronous (`Task` + `CancellationToken` + strict timeout)**, **non-blocking** (never invoked inside Godot `_Process` or synchronous `EndTurn` simulation steps), and **fail-closed**:
     - If no local runtime is installed, unreachable, timed out, or emits invalid JSON, **Civitas** falls back transparently and instantaneously to deterministic `ILocalizationService` templates and pure `DeterministicAiEngine` utility scoring.
     - **Civitas** MUST remain 100% feature-complete and playable offline with zero local LLM runtime installed.
3. **Structured Advisory Output Mapped Only onto Deterministic Core Types:**
   - Any strategic or world-generation suggestion from an LLM MUST be returned as schema-validated JSON and validated/mapped onto existing strongly typed `Civitas.Core` primitives (`AiStrategyProfile`, `AiActionKind`, `DiplomaticStance`, `BorderCrossingRegime`, `PlanetDescriptor`, `PlanetArchetypeDefinition`) before touching game state. Raw LLM text never mutates rules or bypasses `GameContentCatalogValidator`.

```text
+-----------------------------------------------------------------------------+
| Civitas.Client (Godot 4.7.2, Vulkan Forward+)                               |
|  - Pure DI: CivitasClientCompositionRoot                                    |
|  - 60 FPS frame loop: NEVER awaits LLM calls synchronously                  |
|  - Consumes cached/async flavor & advisory DTOs on main-thread dispatch     |
+--------------------------------------+--------------------------------------+
                                       |
                                       v
+-----------------------------------------------------------------------------+
| Civitas.Application (Engine-Free, Async, Fail-Closed)                       |
|  - ICivitasAiAdvisor (DiplomacyFlavor, ChronicleSummary, WorldLore,         |
|    StrategicGoalHint) -> instant deterministic template fallback on miss    |
|  - CampaignEventLogService (#46), ILocalizationService (DE/EN)              |
|  - Consumes Nucleora.AI.Abstractions (ILlmClient)                           |
+------------------+-----------------------------------+----------------------+
                   |                                   |
                   v                                   v
+----------------------------------+   +--------------------------------------+
| Civitas.Core (0 NuGet, 0 LLM)    |   | Civitas.AI.* (Opt-In Provider Pkg)   |
|  - DeterministicAiEngine         |   |  - OllamaHttpLlmClient (Default)     |
|  - PlanetMapGenerator (Parallel) |   |  - OnnxGenAiLlmClient (Phase 2 opt.) |
|  - IDomainEvent / Save Checksums |   |  - Wired in CompositionRoot only     |
+----------------------------------+   +--------------------------------------+
```

---

### 2. High-Value Use Cases vs. Explicit Non-Goals

| Category | Scope in Civitas | Concrete Mechanism |
| --- | --- | --- |
| **High-Value #1: Diplomatic Personality & Negotiation Flavor** | Institutional state dispatches, treaty proposals, border-crossing notices, espionage/intel dossiers (`F6` / `F7`) | `DiplomacyPlanner` determines exact `DiplomaticStance`, `BorderCrossingRegime`, and `AiStrategyProfile`; `ICivitasAiAdvisor` optionally enriches the dispatch prose in `en-US`/`de-DE` while preserving exact numeric/treaty facts. |
| **High-Value #2: Procedural Lore & Campaign Chronicle (`#46`)** | Turn-end chronicle recaps, "Last Session Briefing" on save reload (`docs/game-vision.md`), milestone flavor around `CampaignEventLogService` | `CampaignEventLogService` drains deterministic `IDomainEvent` records first; an async background task optionally summarizes recent turns into narrative briefing text (cached per turn/save). |
| **High-Value #3: Hybrid World & Anomaly Lore (Metadata Only)** | Star system/planet names, `PlanetDescriptor` histories, `AncientRuins` / `AncientTreasure` discovery flavor, optional pre-generation campaign theme JSON | LLM proposes high-level creative tags/archetype weights (`PlanetArchetypeDefinition` hints + lore strings) before `PlanetMapGenerator.GenerateParallel` runs; procedural Q30 noise + `Parallel.For` generates 100% of geometry, rivers, biomes, and deposits. |
| **High-Value #4: Strategic AI-Opponent Goal Hints** | High-level multi-turn posture shifts (`AiStrategyProfile`: `Expansionist`, `Mercantile`, `Fortress`, `Scientific`) or advisory priority weights | Background advisor evaluates a fog-filtered `RivalNationLedgerSnapshot` once every `N` turns and outputs constrained JSON (`profile`, `focusScale`, `diplomaticTone`), which deterministic planners apply within bounded integer clamps. |
| **Non-Goal: Per-Frame Pathfinding / Unit Micro** | Hex `A*` / `HPA*`, unit movement, fog visibility checks | Strictly deterministic C# in `Civitas.Core` (`<1 ms`). |
| **Non-Goal: Tactical Combat Math & Economy Rules** | Combat damage, yield formulas, resource stockpiles, tech/law unlocks | Strictly deterministic integer math in `Civitas.Core`; never delegated to probabilistic models. |
| **Non-Goal: Raw Terrain / Mesh / Texture Generation** | Heightfields, `ContinuousTerrainMeshBuilder`, `PbrTerrainTextureFactory`, `PlanetMapGenerator` | Stay pure C# `Parallel.For` (`~167 ms` full 23-system preload, `~26 ms` `160×128` parallel planet generation per [Galaxy Benchmark](../benchmarks/galaxy-preload-vs-ondemand.md)). |
| **Non-Goal: Mandatory Cloud APIs** | OpenAI / Anthropic / Gemini SaaS endpoints | **Excluded as a requirement.** Optional BYO-key cloud endpoint via `OpenAiCompatibleLlmClient` may only exist as an opt-in user setting (`UserSettings`), never required for gameplay or Steam certification. |

---

### 3. Local Runtime & Model Evaluation (Windows Desktop + Steam `#1`)

#### A. Runtime Comparison

| Criterion | **Ollama** (`127.0.0.1:11434`, OpenAI-compatible HTTP) | **ONNX Runtime GenAI + DirectML** (In-process Windows GPU/NPU) | **llama.cpp / LLamaSharp** (In-process C# P/Invoke) |
| --- | --- | --- | --- |
| **Steam Depot Bloat** | **Zero** (`0 MB` in base depot; user installs Ollama + picks models independently) | **High** (`~150–300 MB` native DLLs + `1.5–5 GB` ONNX weights if bundled) | **Medium–High** (`~50–150 MB` CUDA/Vulkan/CPU native backends + GGUF weights) |
| **Install & Update Friction** | User-managed local daemon (`ollama pull ...`); Civitas auto-detects `127.0.0.1:11434/v1` | Zero external daemon once packaged; requires DirectML-compatible ONNX model conversion | Zero external daemon; requires maintaining native backend matrix (AVX2/Vulkan/CUDA) |
| **VRAM / Process Isolation** | **Isolated OS process** — crash or OOM in LLM inference cannot crash the Godot process; OS unloads model when idle | Shares GPU DirectML heap and process address space with Godot Vulkan Forward+ | Shares process address space; Vulkan compute can contend with Godot's Vulkan renderer |
| **Structured JSON Reliability** | Native `response_format` / `format: "json"` schema support across Qwen/Phi/Gemma | Supported via logits guidance, requires manual template wiring | Grammar-constrained GBNF decoding (`llama.cpp`) |
| **Recommended Role** | **Primary / Phase 1 Default** (zero bundling risk, immediate `Nucleora.AI.Abstractions` reuse) | **Optional Phase 2 In-Process Windows Provider** (for Steam Workshop / optional DLC weights) | **Deferred / Not Recommended Initially** (redundant if Ollama + ONNX GenAI cover user & bundled paths) |

#### B. Candidate Models, Commercial Licensing & Hardware Budgets

Baseline hardware observed in [Galaxy Preload vs. On-Demand Benchmark](../benchmarks/galaxy-preload-vs-ondemand.md): **AMD Radeon 860M** (integrated GPU sharing unified system RAM; active Vulkan Forward+ `160×128` scene already consumes **`~1.31 GB` `VideoMem`** and **`~27.7 ms` `ProcessFrame`** during transitions) alongside `16 GB+` discrete GPU desktops.

| Model Tier (Quantized Q4_K_M) | Example Models | License (Steam Commercial OK?) | Typical Disk / RAM+VRAM | Target Hardware Profile |
| --- | --- | --- | --- | --- |
| **Ultra-Light (`1.5B–4B`)** | `Qwen2.5-3B-Instruct`, `Phi-4-mini` (`3.8B`), `Gemma 3 4B` | **Qwen 2.5 (Apache-2.0)** / **Phi-4-mini (MIT)** — clean commercial Steam use; **Gemma** requires Gemma Terms of Use attribution & prohibited-use compliance check | `~1.8–2.8 GB` RAM/VRAM | **iGPU / 8 GB VRAM / 16 GB System RAM** (e.g., Radeon 860M alongside `~1.3 GB` Godot scene VRAM) |
| **Standard (`7B–9B`)** | `Qwen2.5-7B-Instruct`, `Qwen3-8B` | **Apache-2.0** (clean commercial use, zero royalty/MAU caps) | `~4.8–6.2 GB` VRAM | **Discrete 12–16 GB+ VRAM GPUs** (e.g., RTX 4070 / RX 7800 XT) |

- **Licensing Policy:** Only **permissive OSI licenses (`MIT`, `Apache-2.0`)** qualify for any future optional Steam DLC or auto-suggested preset without legal review; models with MAU/revenue thresholds or custom behavioral licenses (e.g., Llama Community License, Gemma ToS) remain user-selected BYO models in Ollama only.

#### C. Latency & Frame-Time Guardrails

- **Godot Render Loop (`60 FPS` = `16.67 ms` frame budget):** **Zero** synchronous waits on `ICivitasAiAdvisor`. All inference runs on background `Task.Run` / `HttpClient` async I/O with a `CancellationToken` linked to campaign unload / exit.
- **Background Turn / Advisor Budget:**
  - **Advisory / Lore Tasks:** Target **`<= 500 ms`** soft budget for short structured JSON hints (`<= 128` output tokens) on GPU, or background asynchronous completion (`1–3 s` soft timeout) for non-critical Chronicle/Lore text that updates the UI via dispatcher event once ready.
  - **Hard Timeout & Circuit Breaker:** Every local AI request enforces an explicit timeout (`2,500 ms` default, configurable in `UserSettings`) and a consecutive-failure circuit breaker (after `2` timeouts/connection failures, silence background retries for `N` turns and serve deterministic templates immediately without polling overhead).
- **Pre-Generation / Steam `#1` Compliance:** Never ship multi-gigabyte model weights inside the base `Civitas` Steam depot. Keep base install `< 500 MB`, auto-probe `http://127.0.0.1:11434` only when the user enables **Local AI Enhancement** in Settings, and keep AI strictly opt-in / graceful-fallback.

---

### 4. Integration Path with `Nucleora.AI.Abstractions`

Per `AGENTSflow ADR-0005`, the shared 5th repository **`Nucleora`** (`C:\Repo\ahuelsmann\Nucleora`, MIT-licensed) already delivers `Nucleora.Configuration` (`0.1.0`, zero external dependencies) and designates **`Nucleora.AI.Abstractions`** as the thin cross-repo AI contract shared by `MONEYflow` (`MONEYflow.DecisionSwarm.ILlmClient`) and `Civitas` (kept strictly separate from `AGENTSflow`'s CLI `IAgentTurnAdapter`).

1. **Contract Shape (`Nucleora.AI.Abstractions`, `net10.0`, zero heavy dependencies):**
   - Minimal structured-JSON completion contract generalizing `MONEYflow`'s `ILlmClient`:
     - `ILlmClient.CompleteJsonAsync(LlmCompletionRequest request, CancellationToken cancellationToken)` -> `Task<LlmCompletionResult>`
     - `LlmCompletionRequest(ModelId, SystemPrompt, UserPrompt, Temperature, MaxOutputTokens, JsonSchema?, SchemaName?)`
     - `LlmCompletionResult(Json, PromptTokens, CompletionTokens, TotalTokens, Model)`
     - `ILlmHealthCheck` / `ProbeAvailabilityAsync(CancellationToken)` for fast non-blocking `127.0.0.1:11434` readiness detection.
2. **Civitas Application Port (`Civitas.Application/AI/`):**
   - `ICivitasAiAdvisor` exposes domain-specific, fail-closed methods returning immutable records (`DiplomaticFlavorResult`, `ChronicleBriefingResult`, `WorldLoreSeedResult`, `StrategicPostureHint?`).
   - `NullCivitasAiAdvisor` (deterministic pass-through) is registered by default when Local AI is disabled or offline.
   - `NucleoraCivitasAiAdvisor` adapts `ILlmClient` + `ILocalizationService` + strict `System.Text.Json` schema parsing, clamping outputs and falling back on any `OperationCanceledException` / `LlmException` / malformed JSON.
3. **Architecture Gate Preservation (`ApplicationLayerBoundaryTests`):**
   - `Civitas.Core` stays **0 NuGet packages**.
   - `Civitas.Application` currently enforces zero `PackageReference`s in `ApplicationLayerBoundaryTests`; when `Nucleora.AI.Abstractions` (pure `net10.0` abstractions, 0 transitive bloat) is adopted, either allowlist `Nucleora.*` explicitly in `ApplicationLayerBoundaryTests` or host concrete provider packages (`OllamaHttpLlmClient`, optional `OnnxGenAiLlmClient`) in a dedicated `Civitas.AI.Local` assembly wired solely inside `CivitasClientCompositionRoot`.

---

## Consequences

- **Positive:**
  - Zero risk to `Civitas.Core` determinism, `>= 98%` line / `>= 94%` branch coverage, Stryker mutation score, savegame checksums, or `60 FPS` Godot frame pacing.
  - Players with zero AI tools installed get a complete, fast, offline-first 4X experience with deterministic localization templates; players running Ollama + a `3B–8B` open-weights model gain rich procedural lore, diplomatic prose, and session briefings for free.
  - Single thin contract (`Nucleora.AI.Abstractions`) eliminates duplicated OpenAI-compatible HTTP JSON plumbing between `Civitas` and `MONEYflow`.
- **Trade-offs & Deferred Follow-Up Slices (Not Executed in This Spike):**
  - Concrete `Nucleora.AI.Abstractions` NuGet packaging (`Nucleora`), `OllamaHttpLlmClient` implementation, `UserSettings` AI toggle fields, and live Radeon 860M + discrete GPU latency/VRAM benchmark runs remain separate future M4 implementation slices once prioritized alongside Steam Support (`#1`).
  - Prompt engineering and JSON schema validation must enforce strict length/character limits so LLM flavor never overflows `CommandLedgerHud` tables or `ContextCard` bounds.
