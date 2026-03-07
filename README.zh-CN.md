[English](README.md) | 简体中文

# TriVoxel - 面向拓扑的可破坏可编辑地形系统

TriVoxel 是一个基于 Unity 的可破坏地形项目。它不是简单的像素挖洞或一次性 mesh 删除，而是把地形表示为带共享边状态的三角单元拓扑图，再用这张图统一处理破坏、支撑判定、掉落等，同时支持编辑器，传入图片可生成地形轮廓并赋予贴图，并且支持各种破坏属性材质编辑。

![TriVoxel 封面图](.github/assets/title.png)

## 编辑器工作流
TriVoxel 包含一套地形制作工作流，主入口是 `TriVoxel Editor Hub`。

![编辑器](.github/assets/editor1.png)
![编辑器](.github/assets/editor2.png)

当前编辑器能力包括：
- 创建新的 `TriGround`
- 传入图片生成地形
- 在 `Scene Edit Tool` 中拖点编辑轮廓
- 使用材质画笔刷三角 `materialId`
- 维护调色板颜色映射
- 绑定不同材质 `ID` 的玩法行为
- 发布 `terrain asset` 或 `terrain batch`
- 管理 `batch` 加载与 `streaming`

## 开始
### 环境要求
- Unity `2022.3.17f1c1`
- 项目内已包含 URP 相关依赖

### 运行方式
1. 使用 Unity `2022.3.17f1c1` 打开项目。
2. 打开 [SampleScene.unity](Assets/Scenes/SampleScene.unity)。
3. 点击 Play。

### 默认操作
- `A / D`：移动
- `Space`：跳跃
- `右键`：投掷爆炸物
- `V`：切换投掷预览
- `左键`：挖掘
- `G`: 切换挖掘预览

### 主要入口
- `Tools > TriVoxel Editor Hub`
- [SampleScene.unity](Assets/Scenes/SampleScene.unity)
- [TriDestructionConfig.asset](Assets/Configs/TriDestructionConfig.asset)
- [TriGameplayPresentationConfig.asset](Assets/Configs/TriGameplayPresentationConfig.asset)
- [TriTerrainBatch.asset](Assets/Configs/TriTerrainBatch.asset)

## 仓库结构
- [Assets/Scripts/Core](Assets/Scripts/Core)：拓扑数据与基础工具
- [Assets/Scripts/Orchestration](Assets/Scripts/Orchestration)：运行时编排入口
- [Assets/Scripts/Systems](Assets/Scripts/Systems)：fracture、stress、preview、subscriber
- [Assets/Scripts/Runtime/Application](Assets/Scripts/Runtime/Application)：拆出的运行时应用层对象
- [Assets/Scripts/Terrain](Assets/Scripts/Terrain)：地形资产、loader、batch runtime
- [Assets/Scripts/Editor](Assets/Scripts/Editor)：编辑器工具与 Hub
- [Assets/Scripts/Experimental/Volume3D](Assets/Scripts/Experimental/Volume3D)：隔离的 3D 原型链路
- [Assets/Tests](Assets/Tests)：EditMode 与 PlayMode 测试

## TODO
- 3D voxel / tetra 生成与渲染尝试
- 玩家功能（如攀爬，绳索）拓展，玩法拓展
- 美术素材资源制作中

## License
[Apache-2.0](LICENSE)
