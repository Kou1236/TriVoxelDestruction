# TriVoxelDestruction Architecture 6.0

## 1. 文档目标
- 基于当前代码实际状态，记录一份稳定、可维护、可继续演进的架构说明。
- 明确区分当前稳定主链路与最近已经回退的实验性分支。
- 说明当前大面积坍塌性能问题的真实瓶颈，以及后续正确的技术方向。

## 2. 6.0 版本摘要
1. 已移除不稳定的运行时可视 chunk 试验，项目回到稳定的单一运行时 mesh 路径。
2. `TriFractureSystem` 已清理掉废弃的“延迟主网格退化”与“unsupported label 分组聚合”实验分支。
3. 当前大面积坍塌逻辑采用粗粒度策略：把所有失去支撑的三角作为一个批次直接从主网格移除，碎片运行时链路已从主代码路径中删除。
4. `TriVoxel Editor Hub` 已成为主编辑入口，`TriContourTerrainAuthoring` Inspector 退化为高级后备面板。
5. `Scene` 面板不再承担迷你 Inspector 的职责，而是专用的 `Edit Tool`。
6. 当前尚未解决的大面积坍塌卡顿，主因已经不在碎片，而在整块地形的碰撞与支撑同步链路。

## 3. 运行时架构

### 3.1 分层
1. 玩家与输入层：`PlayerMovement2D`、`PlayerThrower`、`Projectile`
2. 编排层：`TriDestructionOrchestrator`
3. 拓扑与数据层：`TriVoxelMeshContext`、`TriangleCell`、`EdgeConnection`
4. 运行时破坏层：`TriFractureSystem`、`TriEdgeDamageService`、`TriStressPropagationService`、`TriTipCleanupService`
5. 运行时碰撞 / 支撑层：`MeshCollider`、`TriSupportColliderSubscriber`、`TriSupportCollider2DService`
6. 运行时表现层：`TriInkEdgeOutlineSubscriber`、`TriInkEdgeOutlineMeshBuilder`
7. 地形制作与资产层：`TriContourTerrainAuthoring`、`TriContourTerrainAsset`、`TriContourTerrainLoader`
8. 多地形关卡层：`TriTerrainBatchAsset`、`TriTerrainBatchManager`

### 3.2 依赖方向
- 运行时：`Input -> Orchestrator -> Fracture/Services -> Mesh Apply -> Collider/Support`
- 制作链：`Authoring -> Terrain Asset -> Batch Asset -> Batch Manager -> Runtime Instances`
- 编辑器：`Hub -> Scene Edit Tool / Config Assets / Legacy Inspector`

## 4. 当前稳定的破坏主链路

### 4.1 主流程
1. 挖掘或爆炸请求进入 `TriDestructionOrchestrator`。
2. `TriEdgeDamageService` 对边施加伤害并决定是否断裂。
3. `TriStressPropagationService` 处理可选的应力传播命中。
4. `TriFractureSystem.ResolveFracture(runtimeTriangles)` 同步执行。
5. 系统重新计算 supported 标记，并把所有 `alive && !supported` 的三角收成一个 detached 批次。
6. 这个 detached 批次会直接在运行时三角索引中退化。
7. `TriDestructionOrchestrator` 记录移除三角、执行 tip cleanup，并重新提交运行时 mesh。
8. `MeshCollider` 重绑后，`TriSupportColliderSubscriber` 在下一帧重建 2D support 碰撞体。

### 4.2 当前简化策略
- 坍塌碎片已不再属于当前运行时主链路。
- 失去支撑的三角不再做细粒度 group 级别拆分，而是按一个粗粒度批次直接移除。
- 这是当前稳定版本的主动取舍：先保证行为稳定，再保留后续重构空间。

## 5. 拓扑与数据模型

### 5.1 `TriVoxelMeshContext`
- 缓存：
  - `cells`
  - `edges`
  - `neighbors`
  - `incidentEdges`
- 是所有运行时拓扑判断的基础。
- 负责把 mesh 转成稳定的三角 / 邻接上下文，避免服务层重复反推。

### 5.2 三角与边
- 三角是最小破坏与支撑判断单元。
- 边是伤害、断裂、应力传播的核心介质。
- 稳定性判断依赖真实的 intact edge 连接关系，而不是单纯三角数量。

### 5.3 Anchor
- 当前仍采用“底部边界边”锚定，而不是“按最低顶点”锚定。
- 这样可以避免侧边高处三角仅因连到底角而被误判为锚定。

## 6. `TriFractureSystem` 结构

### 6.1 当前拆分
- `TriFractureSystem.cs`
  - 核心状态、共享缓冲、生命周期
- `TriFractureSystem.Traversal.cs`
  - supported 标记与 detached 三角收集
- `TriFractureSystem.Jobs.cs`
  - Burst / Jobs 的 supported 遍历路径

### 6.2 6.0 已完成清理
当前已从主架构中移除：
- 延迟主网格退化队列
- Pending main mesh group staging 路径
- `unsupportedGroupsByLabel` 这套按 label 聚合分组的实验链
- 曾经导致普通小爆炸延迟数帧才生效的全局预算式 fracture 求解器

### 6.3 当前取舍
`TriFractureSystem` 现在更简单也更稳定，但大面积坍塌仍然会支付这些成本：
- 整张网格的 supported 重算
- 整张运行时 mesh 的三角提交
- 整张 `MeshCollider` 的重绑
- 后续的 support collider 重建

这就是当前代码的真实状态。

## 7. 大面积坍塌性能问题

### 7.1 近期试过但已回退的方案
近期已经尝试并回退了这些方向：
- 坍塌碎片裁剪
- 视觉-only 延迟提交
- 延迟主网格退化队列
- 快速坍塌分支
- 全局多帧 fracture 求解
- 运行时 chunk 可视提交

这些方案要么引入回归、要么行为不正确、要么只是把 spike 挪到别的帧，没有形成稳定版本，因此都被撤回。

### 7.2 当前代码里的真实卡顿链
从当前实现看，“底部被大面积打穿，上方整块一起失去支撑”时，卡顿来自连续发生的一串同步重活，而不是单点算法：
1. `TriFractureSystem.ResolveFracture` 先做整张地形的 supported 重算。
2. 当配置选择 `JobsBurstExperimental` 时，会进入 Jobs 遍历路径；该路径每一轮传播都会 `Schedule(...).Complete()`，主线程仍会同步等待。
3. supported 求解结束后，还会再次遍历全部三角，把所有 `alive && !supported` 的三角收进 `detachedGroupBuffer`。
4. 这些失去支撑的三角会被逐个退化写回 `runtimeTriangles`。
5. `TriDestructionOrchestrator.FinalizeFractureStep()` 紧接着还会执行 `TriTipCleanupService.RemoveProtrudingTips`，它本身也是全图多轮扫描。
6. 然后执行 `ApplyRuntimeTriangles()`，整张 `mesh.triangles` 被重提；`MeshCollider` 重绑现已支持按间隔合并，但重绑本身仍是剩余的高成本同步点之一。
7. `TrianglesRemoved` 事件会把大批 dirty 三角交给 `TriSupportColliderSubscriber`。
8. `TriSupportCollider2DService` 会处理 `TrianglesRemoved` 带来的 dirty 队列；`SetPath` 与 `Physics2D.SyncTransforms()` 现已通过预算分帧和同步节流削峰，但总量成本仍在，极端坍塌下仍可能留下轻微尾峰。

这意味着大面积坍塌时不是“某一个函数突然变慢”，而是：
- 全图连通性判断
- 全图后处理
- 整块 3D 碰撞重建
- 下一帧整块 2D support 重建

这几段连续叠加，形成肉眼可见的 spike。

### 7.3 为什么“拆到下一帧”不能根治
把重建拆到下一帧，只会移峰，不会消峰。原因是：
1. 总工作量没有变：supported 重算、整张 mesh 提交、`MeshCollider` 重绑、support collider 重建仍然都要完整执行。
2. 当前链路里存在硬同步点：`Complete()`、`MeshCollider` cook、`Physics2D.SyncTransforms()` 都要求某一帧真正付出成本。
3. 项目里 `TriSupportColliderSubscriber` 已经是“延后到下一帧”的做法，但效果只是把 support collider 的卡顿从当前帧挪到后续帧，而不是消失。

所以“再延后一帧 / 再延后几帧 / 放到协程尾部”都不是根治方案，最多只是改变卡顿出现在哪一帧。

### 7.4 哪些方向只是伪优化
下面这些做法在当前架构下通常只会让帧图看起来分散一些，但不会真正降低大面积坍塌的峰值：
1. 把重建挪到下一帧、`LateUpdate` 或协程。
2. 先做 visual-only 表现，再晚几帧补 collider。
3. 保留单块 `TriGround`，前面做局部逻辑，最后仍然整块提交 `mesh.triangles` 并整块重绑 `MeshCollider`。
4. 继续堆 Jobs / Burst，但保留现在这种“每轮都 `Complete()` 并回到主线程检查结果”的同步传播方式。
5. 只做小幅度 GC 优化（例如减少临时 `List` 分配）而不改变处理边界。

这些方向可以减少部分抖动，但不会改变“整块地形 + 整块碰撞同步刷新”这个根因。

### 7.5 真正会降低 spike 的方向
真正有效的方向不是继续调时机，而是缩小处理边界与提交边界：
1. 运行时地形 chunk 化，让 fracture 输出 `dirty chunk`，只更新受影响 chunk 的 mesh。
2. `MeshCollider` 按 chunk 或局部单元拆分，避免单个大 collider 覆盖整块地形。
3. support collider 改成按 chunk 或按轮廓聚合维护，而不是当前“一三角一路径”的表示法。
4. supported / 失稳判定局部化，只从受损区域附近开始求解，而不是每次全图重算。
5. `TriTipCleanupService` 也改成只扫描受影响区域，而不是在大坍塌后继续做全图多轮扫描。

### 7.6 当前稳定版本的结论
- 当前代码优先保证稳定性和正确性，不再继续保留不成熟的局部更新试验。
- 大面积失稳区域采用粗粒度整批移除。
- 卡顿仍然存在，因为本质上仍然是“整块地形 + 整块碰撞”同步刷新。
- 这个问题不能靠“再延后一帧”来根治，只有重构运行时数据边界（chunk / 局部化）才可能真正降低 spike。

### 7.7 基于两类破坏对比的优化优先级
从当前代码表现看：
- 单三角或少量三角破坏时，虽然也会走 `ResolveFracture -> TipCleanup -> ApplyRuntimeTriangles -> MeshCollider Rebind` 这条统一链路，但通常只是轻载执行。
- 真正把帧时间拉爆的，是“大面积失稳后可变成本突然放大”：大量 detached 三角批量退化、`TrianglesRemoved` 数量暴涨、support collider 从增量路径切到全量重建路径。

因此如果目标是“先修坍塌性能，同时尽量不影响日常的小破坏手感”，最优先的方向不是先抠固定成本，而是先压低坍塌时暴涨的可变成本：
1. 优先处理 `TriSupportCollider2DService` 的“大 dirty burst 直接全量重建”分支。
2. 大坍塌时让 `TriTipCleanupService` 跳过、降级，或只扫描受影响区域，避免在已经发生大批量移除后再做全图多轮扫描。
3. 让 `TriFractureSystem.ResolveFracture` 尽量从受损区域附近开始求解，而不是每次都做全图 supported 重算。

如果继续往下排：
4. 重新设计 support collider 的表示法，避免当前“一三角一路径”导致大 dirty 时 `SetPath` 数量随存活三角数线性增长。
5. 最终再进入 chunk 化，把 mesh / collider 提交边界从整块 `TriGround` 缩小到局部块。

不推荐继续投入的方向：
1. 再做“延后一帧 / 延后几帧”的时机优化。
2. 再做“visual-only 先显示，物理后补”的移峰方案。
3. 在保持单块 `TriGround` 的前提下，前面做局部 patch、最后仍然整块重提 mesh 与整块重绑 `MeshCollider`。

这类方案最多改善帧图分布，不会实质降低大面积坍塌时的峰值。

### 7.8 为什么单三角连续破坏时也会偶发卡顿
当前实现里，单三角或少量三角破坏虽然通常是轻载，但并不代表成本恒定。连续破坏时仍可能出现周期性 spike，主要来自下面几类触发点：
1. `TriSupportCollider2DService` 的增量 support 更新会累计 `supportCollapsedPathCount`。当累计塌缩的 path 数达到 `supportCompactionCollapsedThreshold` 时，即使每次只删少量三角，也会触发一次 `FullRebuildSupportCollider`，形成明显的周期性卡顿。
2. `TriTipCleanupService` 每次收口都会执行全图多轮扫描；某些看似“只挖掉一个三角”的操作，实际上可能顺带清掉一串新的尖角残片，使当次的 `TrianglesRemoved` 数量突然放大。
3. `ApplyRuntimeTriangles()` 每次都会整块重提 `mesh.triangles` 并重绑 `MeshCollider`。即使单次变化很小，这条固定成本链路仍然存在，只是大多数时候还未超过肉眼可感知阈值；在某些帧与上面两类触发点叠加时，就会表现为“偶尔卡一下”。

这说明：
- 单三角破坏并不是“完全没有卡顿链路”，而是通常落在轻载区间。
- 坍塌并不是另一套独立问题，而是同一条链路在可变成本暴涨后的重载版本。

### 7.9 已落地的第一批破坏优化（当前代码）
在不引入 chunk 重构的前提下，当前代码已经落地一批低风险优化，目标是先压掉“无效重提”和“小破坏周期性 spike”：
1. `TriDestructionOrchestrator` 现在只在三角索引实际发生变化时，才执行 `mesh.triangles` 重提与 `MeshCollider` 重绑。
2. 运行时初始化阶段仍会强制触发一次 `RuntimeMeshApplied`，保证首次订阅链路稳定。
3. `TipCleanup` 已引入“局部优先”路径：当本次 fracture 移除量较小，会围绕本次移除三角及其邻域做局部迭代；超出条件时自动回退全图路径。
4. 当本次 fracture 未直接移除三角时，会尝试使用“本次受损三角（damage-touched）”作为局部种子，避免这类场景每次都走全图 `TipCleanup`。
5. 当本次 fracture 移除三角达到大批量阈值时，会自动降低 `TipCleanup` 轮次，避免大坍塌后立刻叠加高轮次扫描。
6. `TriSupportCollider2DService` 的 compaction 触发策略已调整：对“小批量连续挖掘”会延后全量重建，降低周期性尖峰；并优先走增量更新，减少不必要的即时全量重建。
7. `TriTipCleanupService` 已把高频临时集合切到线程本地复用缓冲，减少每次破坏收口阶段的瞬时分配与 GC 抖动。
8. `TriDestructionOrchestrator` 已接入“本批次是否产生新断边”的门控：若本批次只有 damage 累加但未产生新的 `edge.broken` 状态变化，会直接跳过 `ResolveFracture + TipCleanup + ApplyRuntimeTriangles`，避免无效收口链路。
9. `TriFractureSystem.ResolveFracture` 已接入“受损种子局部求解”路径：当本批受损种子规模较小时，只在种子及其断边相邻连通分量内做支撑判定；超过阈值会自动回退现有全图遍历/Jobs 路径。
10. `TriSupportCollider2DService` 的 dirty 处理已改为固定预算分帧消化（默认每次 `Rebuild` 最多处理 192 个 dirty 三角），并由 `TriSupportColliderSubscriber` 在后续帧自动续跑直到 dirty 队列清空；同时大 dirty burst 之后会抑制 compaction 全量重建，仅在小增量场景触发，避免“坍塌后首个小三角破坏触发一次全量重建”这类后置尖峰。
11. `TriFractureSystem` 的遍历后端选择已改为“仅在显式配置 `JobsBurstExperimental` 时才走 Jobs 路径”，避免大图在 `MainThread` 配置下仍被强制拉入多轮 `Schedule(...).Complete()` 同步传播。
12. `TriDestructionOrchestrator` 已接入 `MeshCollider` 重绑去抖（debounce）策略：几何更新仍即时提交到 mesh，但 `MeshCollider` 按最小间隔（默认 0.05s）延后到静止窗口重绑，并带最大延迟兜底（默认 0.2s）；同时默认关闭每次 `RecalculateBounds` 与 `sharedMesh=null` 强制清空，继续压低小幅更新时的主线程抖动。
13. 大坍塌场景下的 `TipCleanup` 已从“超过局部阈值即回退全图扫描”调整为“采样坍塌移除三角作为局部种子再清理”，尽量把坍塌首帧的后处理保持在局部边界内，继续压首帧尾部卡顿。
14. `TriSupportCollider2DService` 对 `Physics2D.SyncTransforms()` 已改为最小间隔节流（默认 0.05s）+ 挂起冲刷，不再在每次增量路径改动后立即强制同步，进一步削减坍塌首帧与后续微卡顿。
15. 当坍塌移除量达到“超大批量”阈值时，`TriDestructionOrchestrator` 会把 `TipCleanup` 延后到后续帧按低预算局部种子执行，并增加“静默窗口”门控（默认 0.12s + pending stress 清空后再执行），避免连锁阶段每帧都触发 deferred cleanup 造成连续微卡；“超大坍塌阈值”和“延后清理轮数”现已可在 `TriGameplayPresentationConfig` 调参。
16. 为进一步降低“持续小三角破坏”的周期性卡顿，新增 support rebuild 去抖参数（`supportRebuildMinInterval` / `supportRebuildMaxDelay`），并新增 `updateRuntimeMeshColliderAfterFracture` 开关（2D-only 场景可关闭运行时 `MeshCollider` 更新）。
17. `TipCleanup` 现支持短间隔合并执行：当连续小规模 fracture 发生在 `tipCleanupMinInterval` 窗口内且移除量不超过 `tipCleanupCoalesceFractureRemovedThreshold` 时，会先合并进 deferred 种子，静默后再执行一次局部清理，降低“持续破坏时每次都清理”的周期峰。
18. `TriSupportCollider2DService` 的增量处理预算与 compaction 全量重建门控已参数化：可通过 `supportDirtyProcessBudgetPerRebuild` 控制每次 dirty 消化量，并通过 `supportCompactionEnableFullRebuild` + `supportCompactionRebuildCooldown` 限制 compaction 重建频率，进一步压低持续破坏过程中的周期尖峰。
19. `MeshCollider` 的实际重绑也已接入统一帧预算（`meshColliderRebindEstimatedMs`）：在未超出 `meshColliderRebindMaxDelay` 的前提下，预算不足时会继续延后本次 rebind，避免与 fracture / support rebuild 同帧叠加。
20. `Update` 执行顺序已调整为“先处理 deferred fracture finalize，再处理 stress 命中”；并在 `deferredFractureFinalizePending` 期间暂停新一轮 stress 批处理，避免延后窗口内反复清空/重建批次造成额外抖动。
21. `deferred fracture finalize` 已增加最大延迟兜底：超过 `fractureFinalizeMaxDelay` 后会绕过 fracture 预算门控强制执行，避免预算紧张时长期饥饿导致后续一次性放大。
22. `damageTouched` 批次在 deferred finalize 期间改为“只累积不清空”，减少延后窗口内种子丢失导致的局部求解退化与额外全图回退。
23. `TriSupportColliderSubscriber` 的 support rebuild 在超出 `supportRebuildMaxDelay` 后会绕过预算门控强制执行，避免 dirty 长期挂起导致碰撞体与可见地形不同步。
24. `TriSupportCollider2DService` 对“删除三角”的增量路径已从 `CollapseSupportPath`（退化路径）改为 swap-remove 真删除，并维护 `supportPathByTriangle` / `supportTriangleByPath` 映射，降低“删三角后残留阻挡”的概率。
25. `supportDirtyProcessBudgetPerRebuild` 已支持按当帧剩余预算动态缩放：新增 `supportAdaptiveDirtyBudget` 与 `supportDirtyProcessMinBudgetPerRebuild`，在预算紧张帧自动降低 dirty 处理量，预算充足时回到配置上限，进一步拉平持续破坏时的微峰。
26. 为降低“长时间爆炸后偶发尖峰”，`TriSupportColliderSubscriber` 新增高压窗口门控：当短窗口内移除量过高或 stress 命中仍在排队时，临时关闭 support compaction 全量重建，仅保留增量路径，等窗口结束再恢复。
27. `ReportSupportRebuildElapsed` 已加入运行时 EMA 自校准（更新 `supportRebuildEstimatedMs`），减少预算估算偏差导致的偶发超预算帧。
28. 新增 `supportImmediateCollapseBatchThreshold`：当单批移除量不超过阈值时，`TriSupportColliderSubscriber` 会直接走 support 碰撞即时移除（`RemoveTrianglesImmediate` + 即时同步），减少“可见三角已消失但碰撞仍短暂存在”的延迟感；超过阈值仍沿用延后 rebuild 链路以避免大批量回归卡顿。
29. 新增“边界边墨线描边”链路：`TriInkEdgeOutlineSubscriber` 订阅 `RuntimeMeshApplied`，基于 `cells + edges` 提取“单侧存活边”（alive/dead 边界）重建描边网格，并使用 `TriInkEdgeOutlineURP` 生成带噪声羽化的钢笔质感轮廓；破坏后轮廓会随网格实时更新，不再使用“后方放大轮廓”方案。

### 7.9.1 本轮优化实测总结（坍塌 / 爆炸 / 持续破坏）
基于当前代码与近期联调结果，这一轮优化可归纳为：
- 大面积坍塌首帧卡顿已显著下降：高峰从“首帧集中爆发”转为“预算内分摊 + 最大延迟兜底”。
- 爆炸批量破坏卡顿已显著下降：support rebuild、tip cleanup、mesh collider rebind 不再固定同帧叠加。
- 持续小三角破坏的周期性卡顿已明显减少：support dirty 处理从“固定高成本触发”转为“预算缩放 + compaction 门控 + 高压窗口抑制”。
- “可见三角已消失但碰撞晚一点消失”的体感问题已收敛：小批次破坏可走 `supportImmediateCollapseBatchThreshold` 的即时碰撞移除链路。

当前这批优化的本质是“削峰填谷”，不是“总量归零”：
- 仍是单块 mesh + 单体 `MeshCollider` 架构，重负载场景仍会有轻微微卡。
- 剩余微卡主要来自同步物理更新点（`MeshCollider` cook / `Physics2D.SyncTransforms`）与局部大 batch 的预算内排队。

建议的基线调参（作为项目默认起点）：
- `supportImmediateCollapseBatchThreshold`：`10`（体感优先可调到 `12~16`；若微卡回升则回落到 `6~10`）。
- `supportRebuildMinInterval`：`0.05`；`supportRebuildMaxDelay`：`0.2`（保持“延后但不饿死”）。
- `supportAdaptiveDirtyBudget`：开启；`supportDirtyProcessMinBudgetPerRebuild` 保持中低值（如 `24`）以平滑长时破坏。
- `supportCompactionEnableFullRebuild`：开启，但结合 cooldown 与高压窗口门控，避免爆炸连锁期间触发全量重建。

这批优化的定位是“先削峰”，不是终局方案。  
最终要显著降低大面积坍塌 spike，仍需要进入 chunk / 局部化更新的架构级改造。

### 7.10 尚未实现的优化清单（截至当前）
仍未完成或仅处于过渡态的方向：
1. 运行时 chunk 化 + dirty chunk 提交边界（mesh / collider / support 一体化局部提交）。
2. `MeshCollider` 按 chunk / 局部单元拆分（当前仍是单体 collider，只做了去抖与合并重绑）。
3. support collider 表示法重做（当前仍是“一三角一路径”，尚未切到轮廓聚合或区域聚合）。
4. `TriFractureSystem` 的彻底增量连通维护（当前是局部优先 + 回退全图，不是纯增量缓存）。
5. `TriTipCleanupService` 的拓扑驱动边界清理（当前是种子局部扫描 + 合并/延后策略）。

### 7.11 统一帧预算调度（第一条）启动状态
已启动 Phase 1，并已落地到代码：
1. 新增 `Frame Budget Scheduler` 参数：`enableFrameBudgetScheduler`、`frameBudgetMs`、`tipCleanupEstimatedMs`、`supportRebuildEstimatedMs`。
2. `TipCleanup` 已接入预算门控：预算不足时并入 deferred cleanup，预算充足时执行并上报实际耗时。
3. `TriSupportColliderSubscriber` 的 support rebuild 已接入预算门控与耗时上报，预算不足时继续等待，不抢占当前帧。

已进入 Phase 2（第一阶段）：
1. 新增 `fractureResolveEstimatedMs`、`meshApplyEstimatedMs`、`meshColliderRebindEstimatedMs` 参数，并纳入统一预算估算。
2. `FinalizeFractureStep` 的 fracture 求解已接入预算门控：预算不足时进入 deferred finalize，预算充足时执行并上报实际耗时。
3. `ApplyRuntimeTriangles` 的 mesh apply 已接入预算门控：预算不足时延后到 deferred runtime apply，预算充足时再提交并上报实际耗时。
4. `FlushPendingMeshColliderRebind` 的 collider 重绑已接入预算门控与耗时上报：预算不足时继续等待，超出 `meshColliderRebindMaxDelay` 时强制执行兜底。
5. deferred finalize 已接入“先执行旧 pending、再处理新 stress 命中”的顺序与最大延迟兜底，降低延后窗口内的抖动与饥饿风险。
6. `damageTouched` 在 deferred finalize 期间改为累积模式，避免延后窗口里反复清空造成局部求解种子退化。
7. support rebuild 的 dirty 处理预算已接入自适应缩放：`BuildSupportColliderSettings` 会根据 `TriFrameBudgetScheduler.GetSpentMs()` 计算当帧可用 budget，并在 `[supportDirtyProcessMinBudgetPerRebuild, supportDirtyProcessBudgetPerRebuild]` 内动态取值。
8. support rebuild 耗时估算已接入运行时 EMA 校准，持续逼近真实 rebuild 成本，改善预算门控稳定性。

当前阶段的定位是“把持续破坏时的中小峰进一步拉平”。  
后续若要继续推进统一预算调度，将进入 Phase 2（下一阶段）：引入分步骤任务化执行（例如 fracture、tip cleanup、mesh apply 的可中断子步骤）。

## 8. 地形制作与资源链路

### 8.1 `TriContourTerrainAuthoring`
- 保存可编辑轮廓点与 authoring 参数。
- 负责在编辑器里重建地形几何。
- 负责导出 `TriContourTerrainAsset`。
- 保留图片驱动的制作流程（`silhouetteSource`）与图片 UV 导出。
- 运行时材质同步优先级：若存在 `TriContourTerrainLoader.terrainAsset`，优先使用 `terrainAsset.silhouetteTexture`，避免批量实例在激活时被空 `silhouetteSource` 回写为纯色。

### 8.2 `TriContourTerrainAsset`
当前保存：
- vertices
- triangles
- uv
- control points
- triangle material IDs
- palette 数据
- 纹理引用（用于运行时恢复贴图显示）

### 8.3 `TriContourTerrainLoader`
- 把资产几何应用到运行时实例。
- 使用 `MaterialPropertyBlock` 恢复当前地形贴图。
- 运行时同时回写实例材质 `_BaseMap/_UseBaseMap` 作为兜底，避免后续属性块被重置时退化为纯色。
- 不直接污染共用材质球。

## 9. 多地形与流式

### 9.1 `TriTerrainBatchAsset`
- 保存每块地形的资源引用、变换、材质覆盖与分组元数据。

### 9.2 `TriTerrainBatchManager`
- 根据 batch asset 实例化运行时 `TriGround`。
- 管理流式显示与启动预加载。
- 支持整批预加载与附近预热两种启动策略。
- 贴图恢复顺序约束：`materialOverride` 必须先于 `TriContourTerrainLoader.ApplyTerrain()` 应用，确保 `ApplyTerrain()` 写入的 `MaterialPropertyBlock(_BaseMap/_UseBaseMap)` 落在最终材质上；否则会出现“几何已更新但运行时仍纯色”。

### 9.3 当前限制
即使流式管理已经优化，单个已加载 `TriGround` 内部发生的大面积坍塌，瓶颈仍然是该地形自己的整块 mesh / collider 更新路径。
流式系统能降低实例切换成本，但不能解决单块大地形内部的整块重建卡顿。

## 10. 编辑器架构（代码层面摘要）

### 10.1 主入口
- `TriVoxel Editor Hub` 是当前主工作台。
- 面向用户的主流程都应从这里进入：
  - `Config`
  - `Terrain`
  - `Rules`
  - `Presentation`
  - `Level`

### 10.2 后备入口
- `TriContourTerrainAuthoring` Inspector 现在是 legacy advanced fallback。
- 它不应再被视为主要工作流界面。

### 10.3 Scene 编辑
- `Scene` 面板当前是专用 `Edit Tool`。
- 默认关闭。
- 由 Hub 或场景快捷键打开。
- 只负责轮廓、画笔与调色板的直接编辑。

## 11. 当前仍值得继续整理的结构点
1. `TriVoxelEditorHubWindow.cs` 已成为新的编辑器热点，应按页面拆分。
2. `TriDestructionOrchestrator` 仍然同时承担 fracture 收尾与 mesh 提交；如果未来重新进入 chunk 化，这里应再次按提交职责拆分。

## 12. 下一步建议
编辑器下一步最值得做的是拆分 `TriVoxelEditorHubWindow.cs`，因为它已成为当前最明确的维护热点。
