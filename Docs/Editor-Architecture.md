# TriVoxelDestruction 编辑器架构

## 1. 核心目标
当前编辑器遵循一个明确原则：
- `TriVoxel Editor Hub` 是主工作台。
- `TriContourTerrainAuthoring` Inspector 是高级后备面板。
- `Scene` 面板是专用的直接编辑工具，而不是第二个完整 Inspector。

整体流程是任务驱动的：
1. 配置编辑器表面
2. 创建或选中地形
3. 直接编辑地形
4. 发布到资源或关卡批次

## 2. 主要入口

### 2.1 `TriVoxel Editor Hub`
Hub 是主入口，用户应优先从这里工作。

当前页面：
1. `Config`
2. `Terrain`
3. `Rules`
4. `Presentation`
5. `Level`

### 2.2 `Scene Edit Tool`
`Scene` 面板现在是轻量的直接编辑工具。

它的定位是：
- 默认关闭
- 由 Hub 打开/关闭
- 专注于直接地形编辑

它不负责发布、不负责配置资产检查、也不负责关卡批次管理。

### 2.3 Legacy Inspector
`TriContourTerrainAuthoring` Inspector 仍然存在，但它只是高级后备面板。
它已经不再是主工作流入口。

## 3. Hub 结构

### 3.1 `Config`
用途：
- 全局 UI 语言切换
- Hub / Scene 共用文案控制
- 使用引导

当前内容：
- 语言切换（`English / Chinese`）
- `How To Use` 步骤卡片

### 3.2 `Terrain`
用途：
- 主地形工作台
- 当前最核心的 authoring 与发布页面

当前内容：
1. `Create`
- `Create New TriGround`
- 显示当前新地形将创建到哪个父节点

2. `Current Terrain`
- 工作流状态摘要
- 当前选中地形摘要
- `Setup`：
  - `Export Asset`
  - `Open Rules`
  - `Open Presentation`
  - `Create and Assign Export Asset`
- `Image`：
  - `Image Source`
  - `Image Import Settings`
  - `Generate Terrain From Current Image`
- 直接编辑入口：
  - 打开 / 关闭 `Scene Edit Tool`

3. `Publish`
- 一个主动作：
  - `Publish Terrain`
- 如果场景里存在 `TriTerrainBatchManager`，则显示 batch 目标选择

4. `Utilities`
- 默认折叠
- 只放维护类辅助工具

### 3.3 `Rules`
用途：
- 检查并快速编辑当前 `TriDestructionConfig`

当前内容：
- 当前规则配置上下文
- 当前地形使用到的 `materialId` 摘要
- material profile 摘要
- 当前用到的 material profile 快速编辑
- `Select Config` / `Ping Config`

### 3.4 `Presentation`
用途：
- 检查并快速编辑当前 `TriGameplayPresentationConfig`

当前内容：
- 当前表现配置上下文
- 预览相关摘要
- 镜头抖动摘要
- support 表现摘要
- 高频表现参数快速编辑
- `Select Config` / `Ping Config`

### 3.5 `Level`
用途：
- 关卡批次与流式管理

当前内容：
- 当前 `TriTerrainBatchManager` 摘要
- 绑定项：
  - `batchAsset`
  - `terrainPrefab`
  - `terrainRoot`
- 流式参数
- 运行时动作：
  - `Load All`
  - `Unload All`
  - `Refresh Streaming Now`

## 4. Scene Edit Tool 结构

`Scene` 面板已经不再是 mini-Hub，而是专用编辑工具。

### 4.1 行为
- 默认关闭
- 由 Hub 按需打开
- 使用共享 UI 配置做中英文切换
- 是一个偏窄、纵向的直接编辑面板

### 4.2 顶部结构
顶部工具栏只保留三项：
1. `Contour`
2. `Material Brush`
3. `Palette`

每一项只负责一类直接编辑任务。

### 4.3 `Contour`
只负责地形形状相关的直接编辑：
- 基础轮廓参数
- 点编辑说明
- 轮廓进阶参数
- 三角化参数
- 控制点列表

这一页服务于：
- 加点
- 删点
- 拖点
- 调整轮廓

### 4.4 `Material Brush`
只负责材质画笔相关的直接编辑：
- 基础画笔参数
- 画笔快捷键说明
- 画笔进阶参数

这一页服务于场景内的实时材质刷涂。

### 4.5 `Palette`
只负责调色板编辑：
- `materialId -> color` 映射
- palette 维护操作
- 提示真正的玩法属性在 `TriDestructionConfig.materialProfiles` 中配置
- 可快速定位当前 destruction config

## 5. 共享 UI 与本地化

### 5.1 共享 UI 配置
`TriVoxelEditorUiConfig` 负责：
- 当前语言
- Hub 文案
- Scene 面板文案
- 操作引导文本

### 5.2 生效范围
语言切换会影响：
- Hub 标题
- Hub 页签
- 主要区块标题
- Scene Edit Tool 标题
- Scene 顶部分栏
- 主要共享编辑标签与提示

也就是说，Hub 与 Scene 使用同一套语言源。

## 6. 当前编辑器职责划分

### 6.1 Hub 的职责
- 高层工作流
- 资源 / 配置跳转
- 发布动作
- batch 与流式管理
- 语言和使用指引

### 6.2 Scene Tool 的职责
- 直接轮廓编辑
- 直接画笔编辑
- 调色板编辑

### 6.3 Legacy Inspector 的职责
- 兜底访问完整组件状态
- 高级调试
- 极低频的底层手动修正

## 7. 当前已知的结构问题
1. `TriVoxelEditorHubWindow.cs` 仍然过大，应该继续按页面拆分。
2. Hub 与 Scene 的职责边界已经清楚，但 Hub 目前仍集中在一个文件里，维护压力偏高。
3. Legacy Inspector 仍然存在，因此项目当前仍有三套编辑入口；这本身是有意保留，但要求 Hub 必须持续保持权威性。

## 8. 当前推荐使用方式

### 8.1 正常工作流
1. 打开 `TriVoxel Editor Hub`
2. 在 `Terrain` 页完成创建、选择、图片生成与准备
3. 需要直接编辑时，打开 `Scene Edit Tool`
4. 回到 `Terrain` 页完成发布
5. 按需进入 `Rules`、`Presentation`、`Level`

### 8.2 何时使用 Legacy Inspector
只有在下面这些情况，才建议使用旧 Inspector：
- Hub 里还没有暴露某个低层字段
- 需要做组件级调试
- 需要执行明确不属于正常工作流的维护操作

## 9. 下一步编辑器重构优先级
1. 先把 `TriVoxelEditorHubWindow.cs` 按页面拆成 partial（`Config / Terrain / Rules / Presentation / Level`）。
2. 新增 UI 时，继续保持 Hub 与 Scene 通过 `TriVoxelEditorUiConfig` 完全同步。
3. 继续把低频底层动作从 Legacy Inspector 移出，保证 Hub 始终是清晰的主入口。
