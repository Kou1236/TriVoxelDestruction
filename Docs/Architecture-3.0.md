# TriVoxelDestruction Architecture 3.0

## 1. 文档目标
- 基于当前代码真实状态，给出可执行、可维护的架构说明。
- 清晰定义模块职责、依赖方向、核心算法和性能策略。
- 为后续玩法扩展与工程扩展提供统一规范。

## 2. 3.0 版本变化摘要
1. `Anchor` 判定从 `TriVoxelMeshContext` 抽离为 `TriAnchorClassificationService`。
2. 边伤害写入从编排器抽离为 `TriEdgeDamageService`。
3. 应力传播队列与 BFS 标记做了内存复用优化。
4. 爆炸预测从 O(n^2) 排序改为 O(n log n)，并优化标记数组复用。
5. 预览网格渲染改为缓存复用，减少每帧分配。
6. 目录结构完成规范化：`Core/Systems/Orchestration/Gameplay/...`。

## 3. 分层与依赖

### 3.1 顶层分层
1. 交互层：`PlayerMovement2D`, `PlayerThrower`, `Projectile`
2. 编排层：`TriDestructionOrchestrator`
3. 领域服务层：Stress / Dig / TipCleanup / Preview / Support / Anchor / EdgeDamage
4. 数据拓扑层：`TriVoxelMeshContext`, `TriangleCell`, `EdgeConnection`
5. 表现观测层：`TriFractureSystem`, `CameraShake2D`

### 3.2 依赖方向
`Input -> Orchestrator -> Services -> Context/Data -> Mesh Apply -> Events -> Subscribers`

约束：
- 只有编排层执行网格写回。
- 服务层不反向依赖输入层和表现层。
- 订阅器只做旁路效果，不改破坏主状态。

## 4. 关键模块职责

### 4.1 编排层
- 文件：`Assets/Scripts/Orchestration/TriDestructionOrchestrator.cs`
- 负责：初始化、输入链路串接、统一结算、事件发布。

### 4.2 拓扑层
- 文件：`Assets/Scripts/Core/TriVoxelMeshContext.cs`
- 负责：从三角网格构建 cells/edges/neighbors 和完整边查询索引。

### 4.3 Anchor 分类服务
- 文件：`Assets/Scripts/Core/TriAnchorClassificationService.cs`
- 负责：底部带状锚定、边界约束、无锚点兜底。

### 4.4 边伤害服务
- 文件：`Assets/Scripts/Systems/TriEdgeDamageService.cs`
- 负责：对 incident edges 扣强度并判定断边。

### 4.5 断裂系统
- 文件：`Assets/Scripts/Systems/TriFractureSystem.cs`
- 负责：支撑连通、悬空分组、碎块生成与池化。

### 4.6 应力传播
- 文件：`Assets/Scripts/Systems/TriStressPropagationService.cs`
- 负责：source 选择、BFS 传播、延迟命中入队。

### 4.7 爆炸预测与高亮
- 文件：
  - `Assets/Scripts/Systems/TriExplosionPreviewPredictionService.cs`
  - `Assets/Scripts/Systems/TriExplosionPreviewOverlayService.cs`
- 负责：预测受影响三角 + 仅渲染高亮（不改真实状态）。

### 4.8 支撑碰撞增量同步
- 文件：
  - `Assets/Scripts/Systems/TriSupportColliderSubscriber.cs`
  - `Assets/Scripts/Systems/TriSupportCollider2DService.cs`
- 负责：监听移除三角、按 dirty 同步 2D 支撑碰撞体。

## 5. 核心时序

### 5.1 启动时序
1. 编排器初始化配置与上下文。
2. 初始化断裂系统与订阅关系。
3. 启动去尖角清理。
4. `ApplyRuntimeTriangles` 写回 Mesh / MeshCollider。
5. 发布 `RuntimeMeshApplied`，驱动支撑碰撞与 HUD。

### 5.2 挖掘时序（左键按住）
1. 选出范围内最优可挖三角。
2. 通过 `TriEdgeDamageService` 施加挖掘伤害。
3. 执行统一结算。
4. 触发挖掘相机抖动。

### 5.3 抛射爆破时序（右键）
1. 抛物线采样 + 段碰撞预测命中点。
2. 显示“可能受影响三角”高亮。
3. 投射体真实碰撞后进入爆破。
4. Stress 开启：延迟队列；关闭：直接半径伤害。
5. 命中后执行统一结算与网格写回。

### 5.4 统一结算顺序（强约束）
`ResolveFracture -> RecordRemoved -> TipCleanup -> ApplyRuntimeTriangles -> Events`

## 6. 核心算法说明

### 6.1 拓扑构建
- 用边键 `(min(vA,vB), max(vA,vB))` 聚合共享边。
- 构建 `neighbors`、`incidentEdges`、`(triA,triB)->edgeId`。
- 复杂度：时间 O(T)，空间 O(T+E)。

### 6.2 Anchor 分类
- `minY <= globalMinY + band` 判定进入锚定带。
- `band = max(anchorBandWorld, anchorBandRatio * yRange, tolerance)`。
- 可选必须接触边界边。
- 若无锚点，回退到最小带宽兜底。

### 6.3 边强度损伤模型
- 伤害先作用到边，而不是直接删三角。
- `edge.strength <= 0` 时断边。
- 真实坍塌交给连通性判定触发。

### 6.4 应力传播
- source：爆炸半径内按伤害排序取 top N。
- BFS：只沿完整边传播。
- 深度伤害：`sourceDamage * falloff^depth`。
- 低于 `stressMinDamage` 终止扩散。
- 命中入队时间：`now + depth * stressDelayPerHop`。

### 6.5 支撑判定与悬空分组
- 从 `alive && anchored` 做 BFS 得到 supported。
- 对 `alive && !supported` 再做连通分组得到 floating groups。
- group 可整体或拆三角生成碎块。

### 6.6 去尖角清理
- 迭代扫描非锚定三角。
- 仅保留 1 个“完整边连通活邻居”的尖角被退化。

### 6.7 挖掘目标选择
- 条件：存活、可挖、在范围内。
- 可选扇形方向约束。
- 评分：距离优先 + 角度惩罚。

### 6.8 右键抛射预测
- 抛物线采样：`origin + v*t + 0.5*g*t^2`
- 每段 `CircleCast/Linecast` 找最早命中。
- 命中后预测仅高亮可能受影响三角。
- 发射后临时隐藏，销毁或超时恢复预览。

## 7. 性能优化与瓶颈

### 7.1 已落地优化
1. Stress BFS 标记 token 复用，减少分配。
2. pending 命中单次压缩，避免多次 `RemoveAt`。
3. 预测源排序 O(n^2) -> O(n log n)。
4. 预测标记 token 复用，减少全数组清空。
5. 预览网格顶点/索引缓存复用，降低 GC。

### 7.2 当前瓶颈
- 大地图时支撑连通与悬空分组仍是主要 CPU 开销。
- 预览全图扫描在高三角数场景仍昂贵。
- 支撑碰撞在大脏区下会触发较重重建。

### 7.3 下一步优化建议
1. 连通性分块（Chunk）+ 局部重算。
2. 高频 BFS 迁移 Job/Burst。
3. 预览候选引入空间索引（网格桶/四叉树）。
4. 支撑碰撞按 chunk 维护多个 collider。

## 8. 创新点与差异化

### 8.1 结构物理体验创新
- “延迟应力传播”带来坍塌因果链，而非点击即消失。
- “边强度退化”支持渐进式破坏与材料系统扩展。

### 8.2 交互可解释性创新
- 挖掘高亮让玩家明确当前可挖目标。
- 爆破预测把“弹道命中 -> 结构后果”可视化。

### 8.3 2D/2.5D 工程创新
- 拓扑与破坏逻辑走三角网格。
- 玩家交互走 2D 支撑碰撞层，保证稳定手感。

### 8.4 可扩展性创新
- Anchor / Damage / Stress / Preview 均服务化。
- 可平滑扩展到“不可挖层、抗爆层、脆性层”等材质系统。

## 9. 事件契约与扩展规则

### 9.1 事件语义
- `Initialized`：上下文可用。
- `TrianglesRemoved`：本批次移除三角集合（去重后）。
- `RuntimeMeshApplied`：网格与碰撞体写回完成。

### 9.2 扩展规则
1. 新逻辑优先落在 `Systems/*Service`。
2. 订阅器不允许改破坏主状态。
3. 网格写操作统一走编排器结算路径。
4. 参数统一进入 `TriDestructionConfig`。

## 10. 已知风险
- 编排器仍较重，后续应继续按用例拆分。
- 大规模地形仍需分块并行方案。
- 预测是高质量近似，不是逐边精确模拟。

## 11. 3.x 演进路线
1. 3.1：连通性分块 + 预览空间索引。
2. 3.2：材质/地质参数化（diggable、blastResistance、fractureBias）。
3. 3.3：Job/Burst 化关键连通与预测路径。

## 12. 结论
3.0 已形成“可持续迭代”的工程底座：
- 结构清晰、依赖单向、职责边界明确。
- 关键热路径完成一轮有效性能收敛。
- 玩法创新方向与工程演进路径已统一。
