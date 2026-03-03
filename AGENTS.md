# AGENTS.md

## 1. Purpose
- This file defines repository-wide rules for coding agents working in `TriVoxelDestruction`.
- Use this file together with project code and docs. Do not rely on one doc version in isolation.

## 2. Source-Of-Truth Order
1. Explicit user request in current task.
2. Current code behavior in `Assets/Scripts/**`.
3. Structural constraints in `Docs/Project-Structure.md`.
4. Current runtime architecture and performance status in `Docs/Architecture-6.0.md`.
5. Current editor workflow in `Docs/Editor-Architecture.md`.
6. Historical architecture docs (`Architecture-5.0.md`, `Architecture-4.0.md`, `Architecture-3.0.md`, `Architecture.md`) for rationale and evolution context only.

If docs conflict with current code:
- Treat code as runtime truth.
- Update the relevant doc in the same task when behavior is intentionally changed.

## 3. Project Baseline
- Unity: `2022.3.17f1c1`
- Render pipeline: `URP 14`
- Main scene currently present: `Assets/Scenes/SampleScene.unity`
- Core prefabs currently present:
  - `Assets/Prefabs/TriGround.prefab`
  - `Assets/Prefabs/projectile.prefab`
- Core runtime config assets:
  - `Assets/Configs/TriDestructionConfig.asset`
  - `Assets/Configs/TriGameplayPresentationConfig.asset`
  - `Assets/Configs/TriTerrainBatch.asset`

## 4. Codebase Map (Current)
- Runtime domains:
  - `Assets/Scripts/Core`
  - `Assets/Scripts/Orchestration`
  - `Assets/Scripts/Systems`
  - `Assets/Scripts/Gameplay`
  - `Assets/Scripts/Terrain`
  - `Assets/Scripts/Generation`
  - `Assets/Scripts/Effects`
  - `Assets/Scripts/Visual`
  - `Assets/Scripts/Debug`
  - `Assets/Scripts/Config`
- Editor tooling:
  - `Assets/Scripts/Editor`
- Assets and settings:
  - `Assets/Configs`
  - `Assets/Prefabs`
  - `Assets/Scenes`
  - `Assets/Settings`

## 5. Editable Scope
- Preferred edit targets:
  - `Assets/Scripts/**`
  - `Assets/Configs/**`
  - `Docs/**`
- Never edit generated/runtime folders:
  - `Library/**`
  - `Temp/**`
  - `Logs/**`
  - `UserSettings/**`

## 6. Runtime Invariants
1. Keep mesh write-back centralized in orchestrator flow:
   - `TriDestructionOrchestrator.FinalizeFractureStep() -> ApplyRuntimeTriangles()`
2. Keep side systems event-driven through orchestrator events:
   - `TrianglesRemoved`
   - `RuntimeMeshApplied`
3. Keep support collider updates through subscriber/service path:
   - `TriSupportColliderSubscriber`
   - `TriSupportCollider2DService`
4. Do not reintroduce deprecated visual-only delayed fracture commit behavior unless explicitly requested.
5. Preserve the distinction between:
   - single-triangle repeated destruction behavior
   - large-collapse behavior

## 7. Performance Guidance
- Treat these as hotspot areas:
  - `Assets/Scripts/Systems/TriFractureSystem*.cs`
  - `Assets/Scripts/Orchestration/TriDestructionOrchestrator*.cs`
  - `Assets/Scripts/Systems/TriSupportCollider2DService.cs`
  - `Assets/Scripts/Systems/TriTipCleanupService.cs`
  - `Assets/Scripts/Core/TriMeshColliderUtil.cs`
- Avoid spike-shifting-only changes (move to later frame/coroutine) unless explicitly requested.
- Prefer reducing work size or update boundary (region/chunk), not only rescheduling.
- When changing hotspot code, always state:
  - fixed-cost impact (always-on path)
  - variable-cost impact (collapse-amplified path)
  - impact on single-triangle destruction
  - impact on large-collapse spikes

## 8. Terrain Batch And Streaming Rules
1. `TriTerrainBatchAsset` stores startup placement/config metadata, not live runtime destruction state.
2. `TriTerrainBatchManager` manages lifecycle/visibility/loading; it must not own destruction algorithm state.
3. Streaming changes must preserve state continuity expectations for already-instantiated runtime terrains.

## 9. Editor Workflow Rules
1. `TriVoxel Editor Hub` is the primary editor entry.
2. `Scene Edit Tool` is direct-edit tool, not a second full inspector.
3. `TriContourTerrainAuthoring` inspector remains advanced fallback; do not silently make it primary workflow again.
4. When changing editor UX flow:
   - update `Docs/Editor-Architecture.md`
   - keep Hub/Scene role boundaries explicit

## 10. Config And Serialization Rules
1. `TriDestructionConfig` is the main runtime tuning contract.
2. Keep config assets aligned with code fields; remove stale serialized leftovers when encountered.
3. Keep config fallback behavior explicit in `TriConfigProvider`; avoid hidden implicit defaults.
4. Do not silently change gameplay-critical default values without documenting impact.

## 11. Naming And Layout Rules
- Follow `Docs/Project-Structure.md`:
  - class name must match file name
  - `*Service` for stateless algorithms
  - `*System` for stateful runtime subsystems
  - `*Subscriber` for event bridges
- Keep `.meta` integrity during move/rename operations.
- Do not place runtime `.asset` files under runtime script folders.

## 12. Historical Docs Usage
- Use older architecture docs for:
  - why a design existed
  - what was tried and reverted
  - migration context
- Do not implement old behavior solely because it appears in historical docs.
- If reviving an old idea, explicitly confirm against current code and `Architecture-6.0.md`.

## 13. Validation Checklist
1. Ensure Unity compile has no new errors.
2. Run play-mode sanity checks for both:
   - repeated single-triangle destruction
   - large bottom-cut collapse scenario
3. Verify no regression in:
   - runtime mesh/collider update behavior
   - player support collider behavior
   - batch/streaming behavior if touched
4. Update docs in same task when behavior/flow/constraints changed:
   - runtime changes -> `Docs/Architecture-6.0.md`
   - editor flow changes -> `Docs/Editor-Architecture.md`
   - layout/naming rule changes -> `Docs/Project-Structure.md`

## 14. Change Reporting Requirements
- For non-trivial tasks, report:
1. files changed
2. behavioral impact
3. risks and tradeoffs
4. what was not verified

