# TriVoxelDestruction Architecture 2.0

> 该文档为 2.0 历史版本。最新版本请查看 `Docs/Architecture-4.0.md`。

## 1. 文档目标
- 基于当前代码现状给出完整系统结构图，而不是抽象设计稿。
- 说明每条核心链路的算法与数据边界，便于继续迭代不“回到耦合地狱”。
- 给出可扩展方向（性能、玩法、表现）与落地优先级。

## 2. 2.0 相比 1.0 的关键变化
- 输入职责拆分为“双模式”:
  - 左键: 按住挖掘（范围 + 扇形选择 + 高亮预览）。
  - 右键: 抛射爆破（抛物线预览 + 命中后爆炸范围预测高亮）。
- 破坏反馈从“即时断裂”升级为“应力波延迟传导 + 批次结算”。
- 玩家落地逻辑从早期简化控制升级为体感层:
  - Coyote Time / Jump Buffer / 可变跳。
  - 坡面切线移动与粘附，减少斜坡反向输入卡顿。
- 支撑碰撞从粗粒度重建升级为增量更新:
  - `PolygonCollider2D + CompositeCollider2D`。
  - 按脏三角局部更新，必要时再压缩重建。
- 视觉交互层新增:
  - 挖掘高亮、爆破命中预测高亮、相机抖动统一服务。

## 3. 分层与模块图

### 3.1 顶层分层
1. 交互层: `PlayerMovement2D`, `PlayerThrower`, `Projectile`
2. 编排层: `TriDestructionOrchestrator`
3. 领域服务层: Stress / DigSelect / TipCleanup / ExplosionPreview / SupportCollider
4. 数据与拓扑层: `TriVoxelMeshContext`, `TriangleCell`, `EdgeConnection`
5. 表现与观测层: `TriFractureSystem`, `CameraShake2D`

### 3.2 依赖方向
`Input -> Orchestrator -> Domain Services -> Context/Mesh -> Events -> Subscribers/Feedback`

约束:
- 上层可调用下层；下层不反向依赖上层。
- 只允许 `TriDestructionOrchestrator` 触发“破坏结算写回网格”。
- 旁路功能（HUD/支撑碰撞）通过事件订阅，不侵入主流程。

## 4. 关键模块职责

### 4.1 Orchestrator
- `Assets/Scripts/Orchestration/TriDestructionOrchestrator.cs`
- 责任:
  - 初始化配置与拓扑上下文。
  - 执行挖掘、爆炸入口。
  - 驱动应力队列消费。
  - 统一调用 `FinalizeFractureStep()` 完成一次破坏批处理。
  - 发布事件: `Initialized`, `TrianglesRemoved`, `RuntimeMeshApplied`。

### 4.2 拓扑与结构数据
- `Assets/Scripts/Core/TriVoxelMeshContext.cs`
- 责任:
  - 从三角网格构建 `cells + edges + neighbor graph`。
  - 建立 `(triA, triB) -> edgeId` 索引，支持 O(1) 级完整边查询。
  - 初始化 anchored（当前为底行锚定）。

### 4.3 断裂与碎块
- `Assets/Scripts/Systems/TriFractureSystem.cs`
- 责任:
  - 计算支撑连通域与悬空连通分量。
  - 生成碎块并从主网格退化对应三角形。
  - 通过池化减少碎块对象频繁分配。

### 4.4 应力传播
- `Assets/Scripts/Systems/TriStressPropagationService.cs`
- 责任:
  - 根据爆炸源筛选若干高权重源三角形。
  - 沿完整边 BFS 传播，按 hop 衰减与延迟执行伤害。
  - 使用 `pendingStressHits` 队列，在 `Update`/`ProcessPending` 中逐步结算。

### 4.5 挖掘选择与约束
- `Assets/Scripts/Systems/TriDigSelectionService.cs`
- 责任:
  - 在玩家范围内按距离 + 扇形方向选最优三角形。
  - 约束不可挖条件:
    - `anchored` 三角形。
    - 与 3 个完整存活邻接均相连的内部三角形。

### 4.6 爆炸预测预览
- `Assets/Scripts/Systems/TriExplosionPreviewPredictionService.cs`
- `Assets/Scripts/Systems/TriExplosionPreviewOverlayService.cs`
- 责任:
  - 依据当前参数预测可能破坏三角集合。
  - 以独立 Overlay Mesh 高亮，不修改真实结构状态。

### 4.7 支撑碰撞
- `Assets/Scripts/Systems/TriSupportColliderSubscriber.cs`
- `Assets/Scripts/Systems/TriSupportCollider2DService.cs`
- 责任:
  - 监听 `TrianglesRemoved` 标记 dirty。
  - 在 `RuntimeMeshApplied` 后增量同步 2D 支撑碰撞体。
  - 通过 Layer Matrix 只让 Player/Projectile 与支撑层交互。

## 5. 核心时序

### 5.1 启动时序
1. `TriDestructionOrchestrator.Start()`:
   - 解析配置。
   - 初始化 `TriVoxelMeshContext`。
   - 关联 `TriFractureSystem`。
2. 发布 `Initialized`。
3. 启动阶段去尖角清理。
4. `ApplyRuntimeTriangles()` 写回 Mesh/MeshCollider。
5. 发布 `RuntimeMeshApplied`。
6. 订阅器侧重建首次支撑碰撞与 HUD 状态。

### 5.2 挖掘时序（左键按住）
1. `UpdateDigTargetFromPlayer()` 计算玩家最近可挖三角。
2. 满足间隔后 `TryDigCurrentTarget()`:
   - 对目标三角所有未断边施加 `clickDamage`。
3. 进入 `FinalizeFractureStep()` 统一结算。
4. 触发 `CameraShake2D` 轻抖动反馈。

### 5.3 爆破时序（右键发射）
1. `PlayerThrower` 右键发射 `Projectile`（2D 刚体）。
2. `Projectile.OnCollisionEnter2D` 命中后调用 `ApplyExplosionAtPoint`。
3. 破坏路径:
   - Stress 开启: 入队并延迟执行。
   - Stress 关闭: 直接半径衰减伤害。
4. 每次有命中执行后进入 `FinalizeFractureStep()`。
5. 发布事件驱动支撑碰撞与 HUD 更新。

### 5.4 统一结算顺序（强约束）
`ResolveFracture -> RecordRemoved -> TipCleanup -> ApplyRuntimeTriangles -> Events`

该顺序保证:
- 支撑碰撞只在最新网格状态后同步。
- 订阅器可使用移除三角 ID 做增量更新。

## 6. 核心算法说明

### 6.1 拓扑构建
- 输入: 网格顶点与三角索引。
- 过程:
  - 为每个三角形构建 `TriangleCell`。
  - 用边键 `(min(vA,vB), max(vA,vB))` 聚合共享边。
  - 对双侧边建立邻接关系与 `incidentEdges`。
- 复杂度:
  - 时间: O(T)
  - 空间: O(T + E)

### 6.2 边强度损伤模型
- 伤害施加到三角形时，不直接删三角，而是衰减其 incident edges。
- `edge.strength <= 0` 则标记 `broken`。
- 实际坍塌由后续连通性判定触发，避免“点了就消失”的突兀感。

### 6.3 应力传播
- 先从爆炸半径内选 source triangles（按伤害排序取 top N）。
- 对每个 source 执行 BFS:
  - 深度 `d` 的伤害 = `sourceDamage * falloff^d`
  - 达到 `stressMinDamage` 以下停止扩散。
  - 仅沿 `HasIntactEdgeBetween` 为 true 的邻边传播。
- 每个命中以 `now + d * delay` 入队，形成延迟坍塌表现。

### 6.4 支撑判定与悬空分组
- 以 anchored + alive 作为 BFS 起点求 supported 集。
- 对 `alive && !supported` 三角再做连通分组，得到浮空 group。
- group 可整体或按三角拆分生成 fragment（配置项控制）。

### 6.5 去尖角清理（Tip Cleanup）
- 多轮迭代扫描:
  - 非 anchored 且高于阈值。
  - 仅有 1 个“活且通过完整边连接”的邻居。
- 满足则退化三角，减少细长挂点造成的视觉/碰撞异常。

### 6.6 挖掘目标选择
- 候选条件:
  - 存活、可挖、在半径内。
  - 可选扇形约束（鼠标方向）。
- 评分:
  - 以距离平方为基础。
  - 扇形模式下叠加角度惩罚，平衡“方向正确性”和“最近优先”。

### 6.7 右键抛射预测
- 抛物线采样:
  - `origin + v*t + 0.5*g*t^2`
- 每段用 `CircleCast/Linecast` 找最早命中。
- 命中后调用 explosion preview 仅显示可能受影响三角。
- 发射后暂时隐藏预览，销毁或超时后恢复。

## 7. 性能设计与已落地优化

### 7.1 关键优化项
- 支撑碰撞增量更新:
  - 按 dirty triangle 更新，避免每帧全量重建。
  - 用“路径塌缩 + 阈值压缩”平衡更新成本与碎片化。
- removed triangle 去重批处理:
  - `removedTrianglesBuffer + flags` 防重复广播。
- 碎块池化:
  - 预热 + 生命周期回收，减少 GC 与 Instantiate 抖动。
- HUD 延迟刷新:
  - dirty 标记 + 间隔刷新，不做每帧全量统计。

### 7.2 当前复杂度瓶颈
- 大图时，支撑 BFS 与悬空分组仍为主耗时（O(T+E) 每次结算）。
- Stress 每个 source 申请 `visited[]`，source 数量上升会放大分配成本。
- Explosion preview 目前为 CPU 预测，参数过大时会增加每帧开销。

### 7.3 下一步优化建议
1. 为 stress/preview BFS 复用数组池，移除频繁 `new bool[]`。
2. 分块拓扑（Chunk）+ 局部重算 supported/floating。
3. 引入 Job/Burst 处理连通性大批量计算。
4. 支撑碰撞按 chunk 维护多 `PolygonCollider2D`，进一步限制脏更新范围。

## 8. 创新点与差异化玩法支撑

### 8.1 结构物理体感创新
- “应力传播延迟坍塌”让破坏具备时间感与因果感。
- “可挖约束 + 内部保护”避免无脑挖空导致体验失真。

### 8.2 交互可解释性创新
- 挖掘预览直接告诉玩家“你现在会挖掉谁”。
- 爆破预览高亮将“抛物线命中点 -> 结构后果”可视化。

### 8.3 2D/2.5D 混合工程创新
- 渲染/拓扑基于三角网格，角色交互走 2D 物理支撑层。
- 在保证编辑与表现自由度的前提下，控制碰撞稳定性。

## 9. 事件契约与扩展规则

### 9.1 事件语义
- `Initialized`: 上下文完成初始化，订阅器可做首轮准备。
- `TrianglesRemoved(IReadOnlyList<int>)`: 本批次移除集合，保证去重。
- `RuntimeMeshApplied`: 网格与 MeshCollider 已完成写回。

### 9.2 扩展规则
1. 新功能优先做 service，再由 orchestrator 串接。
2. 不允许订阅器改写破坏主状态（只做旁路副作用）。
3. 所有“网格写操作”集中在 `ApplyRuntimeTriangles` 路径。
4. 参数统一进 `TriDestructionConfig` + `TriConfigProvider`。

## 10. 面向未来版本（2.x）的落地路线

### 10.1 结构数据升级
1. 在 `TriangleCell` 增加 `materialType / diggable / blastResistance`。
2. 将 anchored 从“底行判定”迁移为“显式锚固材质/区域”。

### 10.2 玩法系统升级
1. 工具体系:
   - 连续钻孔、定向爆破、支撑桩、临时绳索固定。
2. 地质体系:
   - 可塌方层、硬岩层、脆性层、含水层（影响滑落概率与阻力）。

### 10.3 表现系统升级
1. 碎块按速度/质量分级表现（材质闪烁、轨迹尾迹）。
2. 区域级相机冲击波（取代单点抖动）。
3. 可选回放系统（展示坍塌链路）。

## 11. 当前已知风险
- `TriDestructionOrchestrator` 仍是中心编排点，后续功能增长时要继续拆 service，防止回到大类。
- 支撑碰撞首次构建依赖订阅器生命周期兜底 `Update()`，可再收敛为更严格初始化顺序。
- 大规模地图下，连通性与预览预测应尽早切到分块并行方案。

## 12. 结论
2.0 已形成“可持续迭代”的基础架构:
- 核心玩法闭环完整（挖掘、爆破、坍塌、支撑、体感、反馈）。
- 算法路径清晰（拓扑、应力、连通、清理、预览）。
- 性能策略已从“全量重建”转向“增量驱动 + 池化 + 事件解耦”。

下一阶段应聚焦:
1. 结构材料系统（可挖/不可挖/抗爆等级）。
2. 大地图可扩展性能（chunk + job）。
3. 表现层升级（坍塌可读性与冲击感）。


