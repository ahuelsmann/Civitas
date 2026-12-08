# Feature Specification: Mutually Exclusive Culture/Laws Forks & Cross-Tree Progression

**GitHub Issue:** #12
**Status:** Implemented

## Overview

Civitas models civilization progression across three orthogonal trees (`Technology`, `Culture`, `Laws`) spanning two initial vertical-slice eras (`Ancient` and `Space`):

- **Open `Technology` tree:** Technologies do not mutually exclude one another by default, but can require or be forbidden by `Culture` and `Laws` nodes.
- **Mutually Exclusive `Culture` & `Laws` Forks:** Choosing one branch in an `ExclusiveBranchGroupId` / `ExcludesNodeIds` fork permanently locks competing branches in that fork.
- **Bidirectional Cross-Tree Enforcement:** A cross-tree `ForbiddenByNodeIds` constraint between two nodes prevents unlocking either node once the other is already unlocked, ensuring constraints cannot be bypassed by reversing unlock order.
- **Pre-Commitment Preview & `F6` Trees Ledger:** `ProgressionDecisionPreview` and the Godot 4.7.2 `F6` Trees Ledger expose status badges (`UNLOCKED`, `AVAILABLE`, `LOCKED · PREREQ`, `LOCKED · CREDITS`, `FORBIDDEN · BRANCH`, `FORBIDDEN · CROSS-TREE`), direct branch locks, cross-tree prohibitions, and conditional vs immediate cross-tree unlocks before commitment.

## Invariants

1. `Civitas.Core.Progression` targets `net10.0` with zero engine, UI, or external NuGet dependencies (`ADR-0001`).
2. `ProgressionGraph` strictly validates duplicate IDs, null/whitespace inputs, self-references, unknown node references, same-tree/cross-tree constraint separation, symmetry/consistency of `ExclusiveBranchGroupId` and `ExcludesNodeIds`, acyclic prerequisites, and non-contradictory transitive prerequisite closures.
3. `ProgressionState.TryUnlock` never unlocks or deducts credits for any node whose evaluated status is not `Available`.
4. `PlanetTurnSession` owns `Progression` backed by `Stockpile` credits and exposes `TryUnlockProgressionNode(string nodeId)`.

## Acceptance Criteria

- Curated Ancient + Space Age catalog (`DefaultProgressionCatalog`) covers `Technology`, `Culture`, and `Laws` with Ancient and Space exclusive forks plus cross-tree constraints.
- `ProgressionDecisionPreview` distinguishes `DirectBranchLocks`, `CrossTreeForbiddenNodes`, `CrossTreeUnlockedNodes` (all other prerequisites met), and `CrossTreeConditionalNodes` (still missing other prerequisites).
- `F6` Trees Ledger in `CommandLedgerHud` groups nodes by Tree and Era, displays status badges and direct/cross-tree impacts, and lets the player unlock `Available` nodes using treasury Credits.
