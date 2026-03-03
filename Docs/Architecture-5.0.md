# TriVoxelDestruction Architecture 5.0

## 1. 文档目标
- 基于当前代码真实状态，给出一份可执行、可维护、可继续演进的架构说明。
- 覆盖运行时破坏链路、地形制作链路、多地形批量管理与流式加载链路。
- 记录已经完成的结构优化、当前剩余瓶颈，以及后续最值得投入的方向。

## 2. 5.0 版本变化摘要
1. `TriTerrainBatchManager` 已拆分为主文件与 `Streaming` partial，批量实例管理与流式可见性逻辑分离。
2. 多地形流式加载已从“按 entry 中心点距离”升级为“按地形真实 bounds + 相机视锥 / 距离回退”判定。
3. 流式离开视野时不再销毁实例，而是隐藏复用，避免已破坏地形重新加载后被重置。
4. 流式刷新加入了本地 bounds 缓存、单次加载预算，以及单次刷新只计算一次相机 frustum planes，降低刷新卡顿。
5. `TriFractureSystem` 已拆分为主文件、`Traversal`、`Fragments.Spawn`、`Fragments.Staging`、`Fragments.Pool`、`Jobs`，连通性与碎片表现职责边界清晰。
6. `TriExplosionPreviewPredictionService` 已拆分为主文件、`Prediction`、`TipFilter`，预测主算法与去尖角后处理分离。
7. 运行时 `TriDestructionDebugHUD` 已退出主架构，不再作为运行时调试层的一部分。
8. `TriContourTerrainAuthoringEditor` 已完成多轮拆分与收敛：共享 section 渲染、共享按钮动作、共享 property 绘制、共享编辑器工具层已落地。
9. 编辑器重建调度已统一到显式模式：`Immediate`、`Deferred`、`DragDebounced`。
10. Batch 编辑器已形成“场景采集 -> 资产治理 -> 运行时生成”的闭环工作流，并支持预览、差异估计、重复项明细和反查。

## 3. 系统分层与依赖方向

### 3.1 顶层分层
1. 输入与玩家层：`PlayerMovement2D`、`PlayerThrower`、`Projectile`
2. 编排层：`TriDestructionOrchestrator`
3. 领域服务层：Stress / Dig / TipCleanup / Preview / Support / Anchor / EdgeDamage
4. 拓扑与数据层：`TriVoxelMeshContext`、`TriangleCell`、`EdgeConnection`
5. 地形制作与资源层：`TriContourTerrainAuthoring`、`TriContourMesher`、`TriContourTerrainLoader`、`TriContourTerrainAsset`
6. 多地形管理层：`TriTerrainBatchAsset`、`TriTerrainBatchManager`
7. 表现层：`TriFractureSystem`、`CameraShake2D`
8. 编辑器层：Authoring Editor、Batch Asset Editor、Batch Manager Editor

### 3.2 依赖方向
- 运行时：`Input -> Orchestrator -> Services -> Context/Data -> Mesh Apply -> Subscribers`
- 编辑器：`Authoring -> Terrain Asset -> Batch Asset -> Batch Manager -> Runtime Instances`

### 3.3 基本约束
- 运行时主网格写回由 `TriDestructionOrchestrator` 统一触发，避免多入口改写 mesh 状态。
- `TriTerrainBatchAsset` 只保存初始配置，不保存运行时破坏状态。
- `TriTerrainBatchManager` 负责实例生命周期与可见性，不直接参与破坏结算算法。
- 编辑器工具只写配置资产与 authoring 数据，不直接修改运行时实例内部状态。

## 4. 运行时主链路

### 4.1 输入与编排
- 玩家输入进入 `TriDestructionOrchestrator`。
- 编排层负责读取配置、接收挖掘/爆炸请求、统一调度服务执行顺序。
- 所有对网格结构有影响的操作最终都汇总到同一条结算路径，避免状态分叉。

### 4.2 结构破坏流程
1. 根据工具类型（挖掘 / 爆炸）生成伤害请求。
2. `TriEdgeDamageService` 对边写入伤害并决定是否断边。
3. `TriStressPropagationService` 从源三角开始做 BFS，应力沿完整边传播并形成延迟坍塌队列。
4. `TriFractureSystem` 重新判断支撑连通性，找出失去支撑的 detached groups。
5. 主网格对失稳三角做退化处理；碎片系统按阶段生成掉落碎片。
6. `TriSupportCollider2DService` 更新可站立支撑碰撞体。
7. 相关事件再通知表现层（相机抖动、音效、后续订阅者）。

### 4.3 预测链路
- `TriExplosionPreviewPredictionService` 用于右键爆炸预测。
- 预测与真实破坏共享相同的边完整性与支撑逻辑方向，尽量保证结果接近实际结算。
- 预测结果会经过 `TipFilter` 做去尖角，避免高亮内部细尖角误导玩家。

## 5. 关键数据与拓扑模型

### 5.1 `TriVoxelMeshContext`
- 从当前地形 mesh 构建：
  - `cells`
  - `edges`
  - `neighbors`
  - `incidentEdges`
- 是运行时所有拓扑判断的基础上下文。
- 负责缓存三角关系，避免服务层重复从 mesh 反推拓扑。

### 5.2 三角与边
- 三角是最小破坏与支撑判断单元。
- 边是强度、伤害、断裂、应力传播的核心介质。
- 结构稳定性不再只是看“活着的三角数量”，而是显式依赖边是否仍完整连接。

### 5.3 Anchor 规则
- `TriAnchorClassificationService` 已从“按三角最低点”改为“按底部边界边”判定。
- 只有真正落在底部锚定带内的外轮廓边，才会使三角被视为锚定。
- 这样可以减少侧边高处三角仅因连到底角而被误判为 anchor 的问题。

## 6. 核心算法

### 6.1 应力传播
- 先从爆炸半径内选出 source triangles。
- 对每个 source 执行 BFS：
  - 深度 `d` 的伤害为 `sourceDamage * falloff^d`
  - 低于最小伤害阈值即停止扩散
  - 仅沿仍完整的边传播
- 每个命中项按 `now + d * delay` 入队，形成延迟坍塌表现。

### 6.2 连通性与失稳分组
- 先从锚定三角出发做 supported flood，找出所有仍受支撑的三角。
- 再收集未被支撑覆盖且仍存活的三角，按连通块分组为 floating groups。
- 每个 detached group 会进入主网格退化与碎片生成链路。

### 6.3 碎片生成与分层掉落
- 大块 detached group 仍保留逐三角碎片视觉，不直接合并成单块。
- 生成过程按层级分阶段调度：
  - 首帧先生成一部分，保留“瞬间崩裂”的冲击感
  - 剩余部分按层级逐帧生成，降低单帧尖峰
- 同时使用全局每帧生成预算控制卡顿。

### 6.4 Job/Burst 路径
- `TriFractureSystem.Jobs.cs` 已支持扁平化邻接结构（CSR 风格）：
  - `neighborOffsets`
  - `neighbors`
  - `neighborEdgeIds`
- Job/Burst 路径可复用同一套拓扑信息做支撑传播，降低主线程遍历压力。
- 当前仍有进一步空间，例如把变更检测与归约也继续原生化。

### 6.5 去尖角与预测过滤
- 预览高亮会经过去尖角过滤，避免只靠“活邻居数量”导致误判。
- 过滤逻辑需要同时考虑边是否真实断裂，而不是只看邻居数量。

## 7. 地形制作与资源链路

### 7.1 Authoring 主体
- `TriContourTerrainAuthoring` 已拆分为：
  - 主文件
  - `MeshBuild`
  - `Silhouette`
- `RebuildMesh` 与 `ExportToAsset` 共用同一条建模数据生成链路，避免重复三角化与 UV 逻辑。

### 7.2 Silhouette 导入
- 支持从带透明底的 PNG 轮廓导入控制点。
- 导入流程包含：
  - alpha 提取
  - 轮廓追踪
  - 轮廓简化
  - 长边补点
  - 写回 `controlPoints`
  - `Import And Apply`
- 贴图 UV 支持按原始图片坐标系反算，避免透明边距下贴图错位。

### 7.3 Terrain Asset / Loader
- `TriContourTerrainAsset` 保存：
  - 顶点
  - 三角索引
  - UV
  - 材质相关配置
- `TriContourTerrainLoader` 负责把资产写回到场景实例。
- Loader 优先使用资产内 UV，避免运行时重新按 bounds 粗略重算导致贴图偏移。

## 8. 多地形批量管理与流式加载

### 8.1 `TriTerrainBatchAsset`
- 用于保存多块地形的初始布局信息。
- 每个 entry 包含：
  - `id`
  - `terrainAsset`
  - 位置 / 旋转 / 缩放
  - `materialOverride`
  - `activeOnLoad`
  - `groupTag`

### 8.2 `TriTerrainBatchManager`
- 负责批量实例化、按组加载卸载、按 `id` 查找、统一生命周期管理。
- 已支持：
  - `LoadAll`
  - `UnloadAll`
  - `LoadGroup`
  - `UnloadGroup`
  - `ReloadTerrain`
  - `SetTerrainActive`

### 8.3 流式管理
- 已支持按真实地形 bounds + 相机视锥判断加载与卸载。
- 离开视野时默认隐藏而不是销毁，因此：
  - 已破坏状态不会因为重新进入视野而被刷新
  - 刷新卡顿显著降低
- 当前是“驻留复用型流式”方案：
  - 优点：状态稳定、不卡重建
  - 代价：极远处实例仍占用一定内存
- 下一阶段可继续升级为“超远卸载 + 破坏状态快照恢复”。

## 9. 编辑器与资产工作流

### 9.1 Authoring Editor 当前结构
- `TriContourTerrainAuthoringEditor` 已拆分为：
  - 主文件
  - `SharedSections`
  - `ScenePanel`
  - `PointEdit`
  - `SilhouetteImport`
  - `Brush`
  - `Brush.Input`
  - `Brush.Preview`
  - `Brush.RegionTools`
  - `Brush.Overlay`
  - `DataSafety`

### 9.2 已落地的编辑器结构优化
1. 共享 Editor Utility 已抽出：
   - `TriEditorObjectUtility`
   - `TriTerrainBatchEditorUtility`
2. `Rebuild` / `Export` 已走共享按钮动作链路。
3. `DrawIfFound` / `DrawSceneProperty` 已收敛到共享 property 绘制入口。
4. Inspector 与 Scene 面板已升级为共享 section 渲染，而不只是共享字段列表。
5. `TriSilhouetteContourImporter` 已从 UI 文件中独立出去。
6. Brush 主链路已按输入、预览、区域工具、overlay 继续拆分。
7. 编辑器重建调度已统一为：
   - `Immediate`
   - `Deferred`
   - `DragDebounced`

### 9.3 Batch 编辑器工作流
- `TriTerrainBatchManagerEditor`：
  - 支持从 Selection / Root 收集地形
  - 支持采集前预览
  - 支持差异预估
  - 支持 `Ping` 源对象
- `TriTerrainBatchAssetEditor`：
  - 支持空项统计
  - 支持重复 `id` 检测与规范化
  - 支持重复项明细显示
  - 支持 `Reveal`
  - 支持 `Ping Asset`
  - 支持从资产反查当前场景中的匹配地形

## 10. 已落地的性能与结构优化
1. 支撑 2D 碰撞体已改为按脏区更新，并在大脏区时直接走全量重建，避免重复工作。
2. 碎片生成已加入分帧预算，避免大块坍塌时单帧生成过多碎片。
3. 流式加载已从销毁/重建改为隐藏/复用，避免状态重置与创建尖峰。
4. 流式刷新加入 bounds 缓存与单次刷新预算，减少大量 entry 场景中的周期性卡顿。
5. `TriFractureSystem` 与 `TriExplosionPreviewPredictionService` 已拆分为 partial，降低超大文件继续膨胀的风险。
6. `TriContourTerrainAuthoring` 与其 Editor 工具链已完成多轮职责拆分，结构更接近稳定维护态。

## 11. 当前主要瓶颈
1. `TriContourMesher` 仍然是地形生成链路中的热点文件，后续如果继续增强约束三角化或局部重建，它仍会膨胀。
2. `TriFractureSystem` 虽已拆分，但碎片表现、池管理和结算链路仍是运行时最重的表现热点之一。
3. Job/Burst 路径已可用，但主线程归约与部分状态同步仍有继续原生化空间。
4. 当前流式系统仍是“隐藏复用”，在超大地图下不能彻底解决远距离内存驻留问题。
5. 预测系统虽然已拆分，但在大地图场景下仍值得继续做 chunk 化候选过滤与更强的预测预算控制。

## 12. 编辑器可优化点与冗余分析

### 12.1 当前仍值得继续优化的点
1. Scene 面板状态目前仍是全局会话级，而不是按对象或按场景隔离。
2. 重建调度器虽已统一入口，但仍可继续增强：合并重复修改、区分 mesh 重建与仅材质修改、强化滑条 debounce。
3. Section 渲染还能进一步升级为元数据驱动，减少新增 section 时的手写样板代码。
4. Batch 工具还可以继续强化问题闭环：聚焦条目快速编辑、仅显示问题项过滤、更精确的场景匹配。
5. DataSafety 仍可继续接入共享工具层，保证所有写入路径的 Undo / 脏标记 / 保存行为完全一致。
6. Brush 工具仍可以加入预设、按工具记忆设置、影响范围预估、大场景可视裁剪等增强。

### 12.2 当前主要冗余来源
1. `TriContourTerrainAuthoringEditor` 虽然已共享 section 渲染，但距离“纯配置驱动”仍有最后一层手写包装代码。
2. Batch 编辑器虽然已有共享工具层，但“采集预览”和“资产治理”之间仍存在进一步联动空间。
3. 部分低风险编辑器写入路径仍可继续收敛到共享 helper，进一步减少分散调用点。

### 12.3 已落地的编辑器优化成果
1. 共享 Editor Utility 已落地。
2. 共享 section 渲染已落地。
3. `Silhouette` 导入算法与 UI 已解耦。
4. Brush 已完成继续细拆。
5. Batch 编辑器已具备预览、差异估算、重复项明细、反查、Reveal 等基础治理能力。
6. 重建调度器更新已落地：
   - Mesh 重建请求已改为显式模式：`Immediate`、`Deferred`、`DragDebounced`。
   - 点编辑、Scene 面板参数修改、挂起重建刷新，现已统一走同一条调度链路：`RequestMeshRebuild(...) -> ExecuteMeshRebuild()`。
   - 后续如果继续调整重建策略，只需要修改统一入口，不必分别改动拖点和面板参数代码路径。

### 12.4 建议的下一步编辑器优先级
1. 先做 Scene 面板状态按对象或按场景隔离。
2. 为 Batch 资产编辑加入聚焦条目与问题项过滤。
3. 继续细化重建调度器，合并重复修改并区分不同重建类型。
4. 将 section 定义进一步升级为元数据驱动。
5. 为 Brush 增加预设和更强的大场景可视化控制。
6. 最后完成 DataSafety 的低风险清理，把所有写入统一接到共享 helper。

## 13. 后续可完善与创新方向

### 13.1 玩法深度
- 把“破坏”从单一手段扩展为结构博弈：不同材质、不同工具、不同目标形成玩法分化。
- 可以继续加入：脆岩、硬岩、松土、不可挖层、不可爆层，以及更细的工具差异化。
- 目标应从“单纯挖穿”升级为“开路、制造落石、搭桥、诱发局部坍塌、避免整体失稳”。

### 13.2 力学真实性增强
- 当前项目已经具备：边强度、断边、支撑连通性、应力传播。
- 下一步最合理的方向不是直接上重型连续体仿真，而是增强结构可解释性：
  - 压力积累可视化
  - 材质导力差异强化
  - 先软化再断裂的屈服过程
  - 不同材质的裂纹倾向

### 13.3 大地图与关卡工程化
- 在现有多地形批量管理与流式系统基础上，下一步可以继续做：
  - 超远卸载 + 破坏状态快照恢复
  - 区块级存档
  - 区域触发式加载
  - 多层地图分区（地表 / 洞穴 / 深层）
  - 批量关卡校验工具

### 13.4 地图编辑器升级
- 让当前编辑器从“开发辅助工具”继续进化为“生产工具”：
  - 画笔直接刷局部强度、导力、可坍塌性、可攀附性
  - 局部重建而不是整块重建
  - 常见地形模板与 stamp 系统
  - 自动简化、自动补点、坏边纠正等轮廓后处理

### 13.5 玩家体感与登山核心
- 如果项目定位是登山游戏，玩家与地形的身体关系还值得继续强化：
  - 抓边、扒岩、悬挂
  - 滑落与坡面摩擦差异
  - 抓握稳定度或体力消耗
  - 不同材质带来的脚感差异
  - 危险地形预警

### 13.6 视觉与反馈创新
- 在现有碎裂、掉落、屏幕抖动基础上，还可以继续增强系统可读性：
  - 结构压力热区
  - 临界断裂边裂纹提示
  - 更明显的分层坍塌波前
  - 按材质区分碎裂表现
  - 参数化音效反馈

### 13.7 当前最值得优先投入的方向
1. 超远卸载 + 破坏状态快照恢复
2. 材质系统玩法化（挖掘 / 爆炸 / 导力真正分化）
3. 玩家登山交互增强（抓边、滑落、坡面差异）
4. 编辑器模板 / stamp / 局部重建
5. 结构风险可视化

### 13.8 最具辨识度的创新路线
- 结构工程感：玩家需要读结构、制造坍塌路径、利用支撑关系。
- 动态登山路线：路线不是预设好的，而是玩家通过挖掘与爆破自己塑造出来的。
- 如果这两条线继续做深，项目会明显区别于普通的挖地形或平台跳跃玩法。

## 14. 工作流化编辑器改造（已落地）
1. 主 Inspector 已从“参数堆叠”改为“创建 -> 编辑 -> 发布 -> 高级”的任务流布局。
2. `Rebuild Mesh` 已降级为“手动重建预览”，不再作为常规编辑步骤；常规轮廓编辑仍由自动重建负责。
3. `Export To Asset` 已以“保存地形资产”的语义呈现，降低新手对“重建”和“保存”的混淆。
4. 当场景中仅存在一个可用的 `TriTerrainBatchManager` 时，Inspector 会提供“保存并加入唯一批次”的快捷发布入口。
5. 新增 `GameObject/TriVoxel/Create TriGround` 菜单入口，用于一键创建可直接编辑的地形对象。

