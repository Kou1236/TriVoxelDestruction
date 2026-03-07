English | [简体中文](README.zh-CN.md)

# TriVoxel - Topology-Aware Destructible Editable Terrain System

TriVoxel is a Unity destructible terrain project. Instead of using simple pixel digging or one-off mesh deletion, it represents terrain as a triangle-cell topology graph with shared-edge state, then uses that graph to drive destruction, support resolution, falling chunks, and editor workflows. It also supports image-driven terrain contour generation, runtime texture assignment, and material-based destruction rule editing.

![TriVoxel](.github/assets/title.png)

## Editor Workflow
TriVoxel includes a terrain authoring workflow centered around the `TriVoxel Editor Hub`.

![Editor](.github/assets/editor1.png)
![Editor](.github/assets/editor2.png)

Current editor-side capabilities:
- Create new `TriGround` terrain objects
- Generate terrain from input images
- Edit contour points in the `Scene Edit Tool`
- Paint triangle `materialId`s with brush tools
- Maintain palette color mappings
- Bind gameplay behavior to different material `ID`s
- Publish `terrain asset`s or `terrain batch` entries
- Manage `batch` loading and `streaming`

## Getting Started
### Requirements
- Unity `2022.3.17f1c1`
- URP dependencies already included in the project manifest

### Run
1. Open the project in Unity `2022.3.17f1c1`.
2. Open [SampleScene.unity](Assets/Scenes/SampleScene.unity).
3. Press Play.

### Default Controls
- `A / D`: move
- `Space`: jump
- `Right Mouse`: throw projectile
- `V`: toggle throw preview
- `Left Mouse`: dig
- `G`: toggle dig preview

### Main Entry Points
- `Tools > TriVoxel Editor Hub`
- [SampleScene.unity](Assets/Scenes/SampleScene.unity)
- [TriDestructionConfig.asset](Assets/Configs/TriDestructionConfig.asset)
- [TriGameplayPresentationConfig.asset](Assets/Configs/TriGameplayPresentationConfig.asset)
- [TriTerrainBatch.asset](Assets/Configs/TriTerrainBatch.asset)

## Repository Layout
- [Assets/Scripts/Core](Assets/Scripts/Core): topology data and utilities
- [Assets/Scripts/Orchestration](Assets/Scripts/Orchestration): runtime orchestration entry points
- [Assets/Scripts/Systems](Assets/Scripts/Systems): fracture, stress, preview, and subscriber systems
- [Assets/Scripts/Runtime/Application](Assets/Scripts/Runtime/Application): extracted runtime application-layer objects
- [Assets/Scripts/Terrain](Assets/Scripts/Terrain): terrain assets, loaders, and batch runtime
- [Assets/Scripts/Editor](Assets/Scripts/Editor): editor tools and Hub
- [Assets/Scripts/Experimental/Volume3D](Assets/Scripts/Experimental/Volume3D): isolated 3D prototype pipeline
- [Assets/Tests](Assets/Tests): EditMode and PlayMode tests

## TODO
- More 3D voxel / tetra generation and rendering experiments
- More player features, such as climbing, rope systems, and gameplay extensions
- Art assets and presentation polish are still in progress

## License
[Apache-2.0](LICENSE)
