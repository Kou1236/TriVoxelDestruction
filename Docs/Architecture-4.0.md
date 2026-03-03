# TriVoxelDestruction Architecture 4.0

## 1. 文档目标
- 基于当前代码真实状态，给出可执行、可维护的架构说明。
- 明确运行时破坏、地形制作、Silhouette 导入三条主链路的职责边界。
- 记录当前核心算法、主要性能瓶颈和后续演进方向。

## 2. 4.0 版本变化摘要
1. `TriContourTerrainAuthoring` 改为 `partial`，拆成主文件、`MeshBuild`、`Silhouette` 三块职责。
2. `RebuildMesh` 和 `ExportToAsset` 共用 `TryBuildCurrentMeshData`，消除重复三角化与 UV 生成逻辑。
3. Silhouette 导入支持长边补点，避免直边只剩端点导致超长三角。
4. `TriContourMesher` 修正线性细分逻辑，保证轮廓角点正确保留。
5. `TriContourMesher` 不再删除共线点，直边补点可以真正参与三角化。
6. `TriAnchorClassificationService` 从“按三角最低点”改为“按底部边界边”判定，减少侧边误锚定。
7. 地形 UV 支持按原始图片坐标系反算，解决透明边距下的贴图错位。
8. `TriContourTerrainAsset` 新增 `uv` 持久化，`TriContourTerrainLoader` 优先使用资产内 UV。
9. `TriContourTerrainAuthoringEditor.SilhouetteImport` 收敛为单入口 `Import And Apply`。
10. `silhouetteSource` 可以自动同步到当前材质贴图槽，减少重复操作。
11. `TriContourTerrainAuthoringEditor` 的 Scene Debug Panel、Brush 主链路、DataSafety 都已拆到独立 partial，主编辑器文件复杂度明显下降。

## 3. 分层与依赖

### 3.1 顶层分层
1. 交互层：`PlayerMovement2D`、`PlayerThrower`、`Projectile`
2. 编排层：`TriDestructionOrchestrator`
3. 领域服务层：Stress / Dig / TipCleanup / Preview / Support / Anchor / EdgeDamage
4. 拓扑与数据层：`TriVoxelMeshContext`、`TriangleCell`、`EdgeConnection`
5. 地形制作与资源层：`TriContourTerrainAuthoring`、`TriContourMesher`、`TriContourTerrainLoader`、`TriContourTerrainAsset`
6. 表现与观察层：`TriFractureSystem`、`CameraShake2D`

### 3.2 依赖方向
`Input -> Orchestrator -> Services -> Context/Data -> Mesh Apply -> Events -> Subscribers`

约束：
- 运行时主网格写回必须经过统一编排路径。
- 服务层不依赖输入层、UI 层或编辑器层。
- Authoring 负责生成初始地形，不直接改运行时破坏状态。
- Subscriber 只消费事件做旁路同步，不拥有破坏主状态。

## 4. 关键模块职责

### 4.1 编排层
- 文件：`Assets/Scripts/Orchestration/TriDestructionOrchestrator.cs`
- 负责：配置加载、输入分发、统一结算顺序、事件发布、运行时参数桥接。

### 4.2 拓扑层
- 文件：`Assets/Scripts/Core/TriVoxelMeshContext.cs`
- 负责：从三角网格构建 `cells`、`edges`、`neighbors`、`incidentEdges`，并维护运行时拓扑缓存。

### 4.3 Anchor 分类服务
- 文件：`Assets/Scripts/Core/TriAnchorClassificationService.cs`
- 负责：根据底部边界边带标记锚定三角，并处理无锚点兜底。

### 4.4 边伤害服务
- 文件：`Assets/Scripts/Systems/TriEdgeDamageService.cs`
- 负责：对三角 incident edges 扣减强度、断边、返回破坏相关变化。

### 4.5 应力传播服务
- 文件：`Assets/Scripts/Systems/TriStressPropagationService.cs`
- 负责：从 source triangles 做 BFS 传播，生成延迟伤害队列。

### 4.6 断裂与碎片系统
- 文件：
  - `Assets/Scripts/Systems/TriFractureSystem.cs`
  - `Assets/Scripts/Systems/TriFractureSystem.Jobs.cs`
- 负责：支撑连通判定、悬空分组、碎片生成、主网格退化、Jobs/Burst 实验后端接入。

### 4.7 爆炸预测系统
- 文件：
  - `Assets/Scripts/Systems/TriExplosionPreviewPredictionService.cs`
  - `Assets/Scripts/Systems/TriExplosionPreviewOverlayService.cs`
- 负责：用 shadow state 预测受影响三角，只输出高亮，不污染真实结构状态。

### 4.8 支撑碰撞系统
- 文件：
  - `Assets/Scripts/Systems/TriSupportColliderSubscriber.cs`
  - `Assets/Scripts/Systems/TriSupportCollider2DService.cs`
  - `Assets/Scripts/Systems/TriSupportCollider2DSettings.cs`
- 负责：把存活三角同步成 2D 支撑碰撞体，并按 dirty 增量更新。

### 4.9 地形 Authoring
- 文件：
  - `Assets/Scripts/Terrain/TriContourTerrainAuthoring.cs`
  - `Assets/Scripts/Terrain/TriContourTerrainAuthoring.MeshBuild.cs`
  - `Assets/Scripts/Terrain/TriContourTerrainAuthoring.Silhouette.cs`
  - `Assets/Scripts/Terrain/TriContourMesher.cs`
- 负责：轮廓控制点、三角化、UV 生成、贴图同步、资产导出。

### 4.10 编辑器工具
- 文件：
  - `Assets/Scripts/Editor/TriContourTerrainAuthoringEditor.cs`
  - `Assets/Scripts/Editor/TriContourTerrainAuthoringEditor.Brush.cs`
  - `Assets/Scripts/Editor/TriContourTerrainAuthoringEditor.DataSafety.cs`
  - `Assets/Scripts/Editor/TriContourTerrainAuthoringEditor.ScenePanel.cs`
  - `Assets/Scripts/Editor/TriContourTerrainAuthoringEditor.PointEdit.cs`
  - `Assets/Scripts/Editor/TriContourTerrainAuthoringEditor.SilhouetteImport.cs`
- 负责：点编辑、材质画笔、Scene 浮动面板、Silhouette 导入工作流。

## 5. 核心时序

### 5.1 启动时序
1. `TriDestructionOrchestrator` 初始化配置与 `TriVoxelMeshContext`。
2. `TriAnchorClassificationService` 标记锚定三角。
3. 初始化 Fracture、Support、Preview 等运行时子系统。
4. 首次写回运行时 Mesh 与 MeshCollider。
5. 发布事件，驱动支撑碰撞和调试 HUD。

### 5.2 左键挖掘时序
1. `TriDigSelectionService` 在玩家范围内选出最优可挖目标。
2. `TriEdgeDamageService` 对边写入挖掘伤害，而不是直接删三角。
3. 进入统一结算链路。
4. 更新网格、碰撞和反馈表现。

### 5.3 右键爆破时序
1. `PlayerThrower` 做抛物线预测并寻找首个命中。
2. Preview 系统显示可能受影响三角。
3. 投射体真实命中后进入 Stress 或直接半径伤害路径。
4. 执行统一断裂结算，并同步支撑碰撞与碎片表现。

### 5.4 Silhouette 导入时序
1. 用户指定 `silhouetteSource`。
2. `Import And Apply` 先把图片同步到当前材质。
3. `TriSilhouetteContourImporter` 提取轮廓、简化、补长边点。
4. `TriContourTerrainAuthoring.RebuildMesh` 完成三角化并按图片空间生成 UV。
5. 若导出到资产，则顶点、三角、UV 一并持久化。

## 6. 核心算法

### 6.1 拓扑构建
- 使用 `(min(vA, vB), max(vA, vB))` 作为边键识别共享边。
- 为每个三角建立 `neighbors` 和 `incidentEdges`。
- 维护 pair-to-edge 查询索引。
- 复杂度：时间 O(T)，空间 O(T + E)。

### 6.2 Anchor 分类
- 先计算 `anchorBand = max(anchorBandWorld, anchorBandRatio * yRange, tolerance)`。
- 默认只看“边界边”，不是只看三角最低点。
- 一个三角成为 anchor 的条件：
  - 位于底部带附近；
  - 至少拥有一条边界边；
  - 且该边界边的最高端点仍在底部带内。
- 如果当前带宽内没有任何 anchor，则退回到最低实际边界边带做兜底。

### 6.3 边强度伤害模型
- 伤害先作用在边上。
- 当 `edge.strength <= 0` 时，边被判定为断裂。
- 三角是否脱落由后续连通性判定决定。

### 6.4 应力传播
- 从爆炸范围中选择 source triangles。
- 仅沿 intact edge 做 BFS 扩散。
- 伤害按 hop 衰减。
- 每次命中以延迟形式入队，形成层次化坍塌。

### 6.5 支撑判定与悬空分组
- 从 `alive && anchored` 开始 BFS，得到 supported 集合。
- 对 `alive && !supported` 再做分组，得到 detached groups。
- 每个 detached group 交给 FractureSystem 处理碎片和主网格退化。

### 6.6 爆炸预测
- 使用 shadow edge state 进行本次预测，不污染真实运行时数据。
- 先模拟边伤害，再求预测 supported / unsupported。
- 预测结果也会做去尖角过滤，减少高亮锯齿。
- 通过空间过滤降低大图场景的计算成本。

### 6.7 轮廓三角化
- `TriContourMesher` 先把控制点转换成 polygon。
- 线性模式会保留角点和细分点。
- 共线点被保留，保证直边补点有效。
- 开启 `useDelaunayFill` 时，先做 Delaunay 再过滤外部三角；失败则回退到耳切。

### 6.8 Silhouette 轮廓提取
- 根据 alpha threshold 构建像素 mask。
- 从 mask 外轮廓提取闭合边界。
- 先做距离简化，再对过长边段进行重采样补点。
- 最终统一 winding，再写回 controlPoints。

### 6.9 UV 映射
- 普通手工轮廓：使用 bounds-based UV。
- Silhouette 导入轮廓：按原图尺寸、`pixelsPerUnit`、`centerOnImport`、`offset` 反算 UV。
- 这样可以保证导入轮廓和显示贴图共享同一图像坐标系。

## 7. 性能与可扩展性

### 7.1 已落地优化
1. Fracture 和 Preview 链路使用 token 标记复用，减少数组清空和分配。
2. `TriFractureSystem` 已支持 `JobsBurstExperimental` 遍历后端。
3. SupportCollider 采用 dirty 增量同步，并支持大脏区直接全量重建。
4. 资产内持久化 UV，减少运行时重复重算。
5. `TriContourTerrainAuthoring` 统一建模入口，降低维护重复成本。
6. `TriContourTerrainAuthoringEditor` 的 Scene Debug Panel、Brush、DataSafety 已完成三轮拆分。

### 7.2 当前主要瓶颈
- `TriExplosionPreviewPredictionService` 在超大地图仍然偏重。
- 大块脱落时，`TriFractureSystem` 仍可能出现瞬时 spike。
- 编辑器层虽然已明显拆分，但 `TriContourTerrainAuthoringEditor.SilhouetteImport.cs` 仍然偏大，仍是下一个主要编辑器热点。
- 当前 Delaunay 填充不是约束 Delaunay，长直边仍可能生成细长三角。

### 7.3 后续优化优先级
1. 为导入轮廓增加约束边界三角化。
2. 继续把 Preview 和 Fracture 做 chunk 化和并行化。
3. 继续拆分 Editor，优先压缩 `SilhouetteImport` 文件，并继续收缩主文件中的残余公共逻辑。
4. 为关键链路补自动化回归测试或最小验证工具。

## 8. 创新点

### 8.1 结构破坏体验
- 伤害先打边，再由拓扑决定坍塌，不是“点了就消失”。
- 延迟应力传播使坍塌具有明显因果链和层次感。

### 8.2 可解释交互
- 挖掘高亮让玩家提前知道当前可挖目标。
- 爆炸预测把“命中位置”和“结构后果”联系起来。

### 8.3 2D / 2.5D 工程方案
- 结构与渲染基于三角网格。
- 玩家交互基于独立 2D 支撑碰撞层，兼顾稳定手感和结构玩法。

### 8.4 图片驱动地形工作流
- 一张图片可以同时驱动：轮廓生成、UV 对齐、材质贴图同步。
- 这使概念图到可破坏地形的链路变得直接而高效。

## 9. 文件夹与命名规范

### 9.1 当前脚本目录
- `Assets/Scripts/Config`：配置资产与参数容器
- `Assets/Scripts/Core`：基础数据结构与通用工具
- `Assets/Scripts/Systems`：运行时领域逻辑
- `Assets/Scripts/Orchestration`：编排与入口
- `Assets/Scripts/Terrain`：地形制作、三角化、加载、资源
- `Assets/Scripts/Editor`：编辑器工具
- `Assets/Scripts/Gameplay`：玩家与投射体逻辑
- `Assets/Scripts/Visual`、`Effects`、`Debug`：表现、效果、调试

### 9.2 命名规则
- `*Service`：领域逻辑，尽量无 UI 依赖
- `*System`：有状态的运行时子系统
- `*Authoring`：编辑态地形制作组件
- `*Loader`：资源到运行时对象的恢复器
- `*Subscriber`：事件驱动的旁路同步器

## 10. 扩展规则
1. 新玩法优先放进 `Systems/*Service`，再由 `Orchestrator` 编排。
2. 新材质差异优先进入材质配置或 profile，不要散落成硬编码分支。
3. 新编辑器工作流优先用新的 partial 文件扩展，不继续堆进单文件。
4. Mesh 写回保持单一入口，保证调试性和一致性。

## 11. 已知风险
- 编辑器工具链仍可继续细拆，尤其是 `SilhouetteImport`。
- Silhouette 导入目前仍以单外轮廓为主，尚未完整支持孔洞。
- 细长三角问题已缓解，但在引入约束三角化前不会彻底消失。
- 当前仍缺少完整自动化测试，主要依赖 Unity 编辑器回归验证。

## 12. 4.x 演进路线
1. 4.1：导入轮廓的约束边界三角化
2. 4.2：Preview / Fracture 的进一步 chunk 化与 Job/Burst 化
3. 4.3：Editor 的 `SilhouetteImport` 继续拆分，并尝试命令化导入流程
4. 4.4：支持多轮廓和孔洞导入

## 13. 结论
4.0 的核心不是单纯增加功能，而是把现有系统边界收紧：
- 运行时破坏链路继续保持单向依赖和统一写回。
- 地形制作链路形成了“导入轮廓 -> 对齐贴图 -> 生成 UV -> 导出资产”的闭环。
- Authoring 代码和编辑器代码都完成了新一轮解耦，后续维护成本更可控。

当前项目已经具备继续扩展玩法和编辑器的稳定基础，但下一阶段真正的工程重点仍然是：约束三角化，以及大地图下的进一步性能收敛。
