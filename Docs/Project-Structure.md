# Project Structure & Naming Conventions

## 1. Runtime Code Layout
- `Assets/Scripts/Core`: domain data structures and pure utilities.
- `Assets/Scripts/Orchestration`: gameplay orchestration entry points.
- `Assets/Scripts/Systems`: domain services and algorithms.
- `Assets/Scripts/Gameplay`: player and interaction runtime behavior.
- `Assets/Scripts/Terrain`: terrain authoring/generation runtime.
- `Assets/Scripts/Generation`: procedural grid generators.
- `Assets/Scripts/Effects`: reusable runtime feedback (camera shake, etc.).
- `Assets/Scripts/Debug`: gizmos and debug HUD.
- `Assets/Scripts/Editor`: editor-only tooling.
- `Assets/Scripts/Config`: config script definitions (`ScriptableObject` types).

## 2. Asset Layout
- `Assets/Configs`: runtime configuration assets (`.asset`) only.
- `Assets/Prefabs`: prefab assets.
- `Assets/Scenes`: scene assets.
- `Assets/Settings`: render pipeline and global project settings assets.

## 3. Naming Rules
1. Class name must match file name.
2. `*Service` for stateless/algorithmic domain services.
3. `*System` for stateful runtime subsystems.
4. `*Subscriber` for event bridge components.
5. Debug-only scripts end with `Debug*` or live under `Debug/`.
6. Assets must avoid numeric suffixes like `_1`; use semantic names (`Default`, `Sample`, `HardRock`, etc.).

## 4. Stability Rules
1. Keep `.meta` files with moves/renames to preserve GUIDs.
2. Do not place `.asset` files under runtime script folders.
3. Any orchestrated mesh write must go through the destruction orchestrator path.
