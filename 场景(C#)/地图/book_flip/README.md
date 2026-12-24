# book_flip · 可移植书本翻页模块

翻书功能文件夹，包含场景、C# 脚本、着色器、原始页面、字体、效果和示例页面。三个运行脚本已经全部统一为 C#：`scripts/BookFlipStage.cs`、`scripts/PageContainer.cs`、`scripts/SpreadPage.cs`，没有 `.gd` 运行脚本。当前项目里它位于 `res://场景(C#)/地图/book_flip/`，场景内资源引用已按这个位置改好。

## 当前项目：固定适配 1280×720

- 本项目窗口固定为 1280×720。`book_flip.tscn` 的 `BookFlip` 根节点在场景里静态设置 `scale = (0.6666667, 0.6666667)`、`position = (0,0)`；内部仍用 1920×1080 设计绘图纸，显示到屏幕正好是 1280×720。
- **已删除运行时自适应代码**：`BookFlipStage.cs` 不再有 `FitToViewport`、`ViewportFill`、`ApplyViewportFit`，也不监听视口尺寸变化。在编辑器里改 `BookFlip` 的 scale/position 不会再被运行时覆盖。
- UI 的 CanvasLayer 不做整体缩放：翻页按钮容器 `UI/Buttons` 在场景里静态缩放为 `(0.6666667,0.6666667)`、左上角 `(462,660)`，实际按钮大小 168×54，底部停在 y=714。
- `UI/战斗准备菜单` 也放在不缩放的 CanvasLayer 下，去掉 `top_level` 后直接使用自身全屏锚点，运行时实际 rect 为 `(0,0,1280,720)`、scale=(1,1)。不再需要 `_readyPage.Scale = 1/_uiLayer.Scale.X` 或修改 `_readyPage.GlobalPosition` 的补偿代码。
- 如果以后要换分辨率，直接修改场景里的静态缩放/布局，不再依赖代码自动适配。

## 回到编辑器修改页面

在 `book_flip.tscn` 里，`PageContainer` 是运行前的 1920×1080 编辑工作区（放在书画面右侧 x=2200 处，不遮挡书）。它下面直接放着可编辑页面子场景：

- `pages/spread_01.tscn` —— 湖上营地
- `pages/spread_02.tscn` —— 进阶群岛
- `pages/spread_03.tscn` —— 熔炉要塞

打开任一页面场景，直接编辑：

- `PageArt`（TextureRect）：换成 1920×1080 的完整对开图；
- `PageFrame`（TextureRect）：外框，可换图或隐藏；
- `EffectLayer`（Control）：直接添加 Label、TextureRect、自定义 Control、粒子、AnimationPlayer 等。所有内容都会随纸页弯折、翻面和明暗。

也可以在主场景的 `PageContainer` 下右键页面实例 → **Editable Children** 原地编辑。添加一组页面只需在 `PageContainer` 下再放一个 `SpreadPage` 场景实例；**场景树顺序就是书页顺序**，第 4 个页面会自动生成 8 页、3 张翻动纸。

运行时 `PageContainer` 自动隐藏，并按顺序把页面节点搬进 1920×1080 的 SubViewport；书页着色器自动取左半/右半作为两页，无需离线拆图。

可选示例特效：`effects/soft_page_glint.tscn`，拖进某页的 `EffectLayer` 即可（默认未启用）。

## 页面点击

- `ForwardPageInput=true` 时，停稳状态下书页上的鼠标事件会按页面局部坐标（1920×1080）转发到对应 SubViewport。页面里的 `LevelPoint`（Area2D `HitBox`）和 Control 按钮都能收到点击；C# `HitBox.InputEvent += ...` 不需要改。翻页动画进行中不转发；全屏装饰 Control 请设 `MouseFilter = Ignore`，避免盖住 Area2D。
- 缩放是根节点场景自带的静态 scale，点击换算用 `MakeInputLocal` 会自动考虑这个 scale，所以 1280×720 下点击坐标仍然正确。

## 战斗准备菜单：羊皮纸作战简报 + 暖色纸边刷写

`UI/战斗准备菜单` 挂的是 `场景(C#)/地图/PrepareOrder/ReadyPageHologram.cs`。文件名/类名是为了兼容现有引用而保留的；当前右侧已经统一改为**与手绘地图同一世界观的实物纸张**，不再是科技蓝面板/棱彩全息。

- 新增 `PrepareOrder/ready_page_paper.png`（865×720，带 `.import`）作为 `背景底版/PaperBackdrop`：暖羊皮纸、左侧毛边与淡出、纸纤维与折痕、右侧深棕皮革装订线 + 金线缝线 + 黄铜铆钉、右上/右下黄铜包角、标题下双墨线和小菱形、左下暗红火漆印（叶片纹）。`背景底版` 与 `ReadyPanel` 的原深蓝 StyleBox 已换成 `StyleBoxEmpty`，不再显示蓝色圆角面板。
- 文案与局部：标题改为深墨色“出征准备”；`VS` 和返回叉号改为暖墨/浅金；两侧空白牌槽加了暖色罩染；绿色“开始”按钮压成偏橄榄的实物绿，文字改暖米白；Hero/Enemy 周围原本发白的 `GPUParticles2D` 已隐藏。Hero/Enemy 圆形头像、卡牌与 StartButton 的位置/点击逻辑不变。
- `ready_page_holo.gdshader` 现在是**纸边揭示**：不改变原色，不采用青蓝全息色或整屏淡入；根据 `sweep/front_x` 做硬边遮罩（约4px抗锯齿），边界带幅度更大的纸张毛边起伏。已揭开一侧靠近边缘依次叠有深墨色撕边（约15px宽）、奶白高光细线、约43px宽的暖金压线、沿纸边流动的金色细闪，以及约100px宽的深纸卷阴影；没有 alpha 淡入、模糊、扫描线或冷色色散。菜单始终 `scale=1`、`position=0`、`rotation=0`。
- 出场约 **0.56 秒**、离场约 **0.32 秒**：沿用 `sweep 0→1 / 1→0` 的右→左揭示、左→右擦除。右边缘始终锚定屏幕右缘。
- **边界 GPU 粒子**：`book_flip.tscn` 的 `UI` 下仍是 `ReadyPageEdgeDust`（76粒、0.95s、`圆形渐变粒子.png`）和 `ReadyPageEdgeGlints`（40粒、0.70s、运行时四角星贴图），颜色已从青蓝/兰紫改为暖米白→金→焦糖色、亮度和尺度都比之前提高；`z_index=12/13`，只在入离场时发射，`ApplySweep` 让发射器实时贴住纸边，`local_coords=false` 留下短尾迹并自然散掉。没有冷色全息光。

玩法逻辑调用：

```csharp
// BookFlipStage 里的便捷入口：
PlayReadyPageIntro();   // 自动 Show() 并播放出场
PlayReadyPageOutro();   // 播放离场，结束后自动 Hide()
bool busy = IsReadyPageTransitioning;

// 或者直接操作菜单节点：
_readyPage.PlayIntro();
_readyPage.PlayOutro();
```

当前 `BookFlipStage` 已把 `LevelPoint.Clicked` 绑到 `OnLevelPointClicked()`，并在关卡点被点时调用 `PlayReadyPageIntro()`；菜单的 `返回按钮X` 会触发 `CloseClicked` 然后 `PlayOutro()`。`ReadyPageHologram` 也仍然提供 `[Signal] IntroFinished` / `OutroFinished`。

可调导出参数：`IntroDuration`、`OutroDuration`。纸边墨线/金边强度在 `ready_page_holo.gdshader` 里调整。动画中途再次调用会取消旧 Tween，重新从当前目标状态过渡。

## 点击「开始」后的鎏金书缝转场

`战斗准备菜单.tscn` 的 `HoloContent/背景底版/StartButton/SubMenu` 现在勾选了 `UseGildedPageRift`，三段时长也在检查器里开放为可直接修改的导出属性。点击绿色「开始」后不再瞬间切到战斗场景，而是走完整的「墨潮覆盖 → 书缝展开」转场，目标仍是原来的 `res://场景(C#)/战斗场景.tscn`。

**流程**

1. `SubMenu.Enter()` 先播放原有的 0.2 秒按钮缩放，再把 `RiftCoverDuration`、`RiftHoldDuration`、`RiftRevealDuration` 传给 `GildedPageRift.PlayAsync(menu, cover, hold, reveal)`。
2. `cover` 用 **1.10 秒**（默认值）的 Quartic InOut 从 0 推到 1：墨潮从开始按钮的屏幕中心涌出，带金色毛边、余烬和纸纤维暗纹，直到整个 1280×720 画面被墨纸盖住。
3. 保持 `RiftHoldDuration`（默认 **0.30 秒**，可设为 0），画面中央只剩一条定住的金色书脊（中缝）。从墨潮铺满起，`GildedPageRiftOverlay` 会暂停着色器的 `motion_time`；接着调用 `SceneManager.JumpToSubAsync(menu)`，让目标战斗场景照常实例化、执行 `_Load()`、变为可见。加载帧耗全部发生在这段完全静止的金线画面里，不会表现为书脊动效“卡一下”。
4. 目标就绪后恢复 `motion_time`，再等两个渲染帧，`reveal` 用 **1.25 秒**（默认值）的 Cubic EaseOut 从 0 推到 1：书缝从中间竖向裂开，再向两侧展开，金边退到屏幕边缘后自动回收遮罩。
5. `finally` 中 `QueueFree()` 顶层遮罩。若着色器缺失或转场途中异常，会兜底直接执行原来的 `JumpToSubAsync`，不会把玩家困在墨纸里。

默认三段合计 `2.65 秒`，加上原有按钮回弹和战斗场景加载，点击后约 `3 秒` 完成；以检查器里的实际值为准，想更慢只需把对应数值调大。

**为什么之前点击会卡一下（已处理）**

实测卡顿不是按钮事件本身，而是两个只在点击后才发生的同步主线程开销：

- 切到战斗场景时，`SubMenu.Instantiate()` 的 `GD.Load<PackedScene>` + `PackedScene.Instantiate()` 约 **0.11 秒**，随后 `%UponScene.AddChild(scene)` 触发节点 `_Ready`、`_Load` 和 `Prepare()` 又有约 **0.11 秒**；两者落在同一帧，形成约 **0.27 秒**的长帧。现在 `GildedPageRift.Prewarm` 在 `BookFlipStage._Ready` 和打开准备菜单时调用 `ResourceLoader.LoadThreadedRequest` 后台预读同一个 `SubScene`，点击后 `Instantiate` 实测降到约 **0.003 秒**；剩余的 `AddChild` 约 **0.11 秒**（含本机调度实测约 0.15 秒长帧）仍由目标场景自身决定，但它发生在 `motion_time` 冻结的墨纸/金线阶段，视觉上完全静止，恢复后从同一相位继续揭示。
- 新着色器管线的首次编译也会落在第一次绘制遮罩的那一帧（首次实测约 **0.15 秒**）。`Prewarm` 还会在 BookFlip 读图阶段用一块 2×2 透明 `ColorRect` 预热 `gilded_page_rift.gdshader` 的渲染管线，因此第一次点击时不再编译着色器。

如果仍然觉得书脊停留太久，可在检查器把 `RiftHoldDuration` 调小（例如 `0.0`）；`cover` 和 `reveal` 两段慢动作不会受影响。

**为什么适配转换后的场景**

- 遮罩是运行时在根节点下创建的独立 `CanvasLayer`（`Layer = 1100`，高于 `Load=1020`、`Des=1000`、`Animators=120`、`Cards=95`），只画一张全屏 `ColorRect`，**不采样屏幕纹理**，因此不需要 `BackBufferCopy`，也不会与 BookFlip 的 `PageContainer/SubViewport` 管线形成反馈或串帧。
- 遮罩 `MouseFilter = Stop`，转场中点击不会穿透到旧书页或刚出现的「开战吧！」；重复点击由 `SubMenu._entering` 和 `GildedPageRift._running` 双重拦截。遮罩 `ProcessMode = Pausable`，游戏暂停时转场也暂停。
- 目标按钮的 `SubScene`、`ShowLoading=false`、`IsConstant=true`、`IsPersistNess=true` 都没有改。`SceneManager.JumpToSub` 仍保留原签名，内部改为 `JumpToSubAsync`；菜单栈、返回按钮、旧 `BookFlip` 留在 `Scene/SubScene` 的行为全部沿用原逻辑。
- 墨潮起点由 `StartButton/SubMenu.GetGlobalRect().GetCenter()` 自动换算（1280×720 下约为 `focal=(0.7105, 0.9028)`）；遮罩宽高比也取自实际视口，不写死屏幕像素来画遮罩。
- 配色只使用 BookFlip 的墨青、羊皮纸棕与古金，不引入冷色全息或科技蓝；书缝的竖向金线直接呼应书脊位置，展开时露出的是战斗场景的实时画面，而不是对战斗背景的复制或预烘焙截图。

**文件与调节**

- **在 Godot 检查器改时间**：选中 `战斗准备菜单.tscn` 里的 `HoloContent/背景底版/StartButton/SubMenu`，在「鎏金书缝转场」分组中修改 `RiftCoverDuration`（墨潮覆盖，默认 1.10 秒）、`RiftHoldDuration`（中缝停留，默认 0.30 秒，可设为 0）、`RiftRevealDuration`（书缝展开，默认 1.25 秒）。数值以场景当前保存的检查器值为准（任何不等于默认值的项目会写进 `.tscn`），保存场景即可生效，无需改 C# 或着色器。
- `effects/gilded_page_rift.gdshader`：`cover`、`reveal`、`focal`、`aspect_ratio`、`cover_radius` 以及 `ink_deep`、`ink_soft`、`parchment`、`gilt`、`gilt_hot`、`ember` 都在文件顶部有默认值和中文/英文注释，直接在着色器里改默认值即可调整风格。
- `scripts/GildedPageRift.cs`：保存默认值 `DefaultCoverDuration=1.10`、`DefaultHoldDuration=0.30`、`DefaultRevealDuration=1.25`、遮罩层级 `OverlayLayer=1100`，并负责 `Prewarm()`（后台读目标 PackedScene + 预热 shader 管线）；也可从代码直接调用 `GildedPageRift.PlayAsync(menu, cover, hold, reveal)` 覆盖三段时长。
- `scripts/GildedPageRiftOverlay.cs`：独立的 `CanvasLayer` 子类，每帧把帧间隔累加进着色器 uniform `motion_time`，通过 `SetMotionRunning(false/true)` 在“满屏墨纸 → 目标挂树”阶段冻结并恢复动画；不会破坏 Tween 相位。
- `scripts/BookFlipStage.cs`：在 `_Ready()` 与 `PlayReadyPageIntro()` 里调用 `GildedPageRift.Prewarm(...)`，让预读和着色器预热尽量早发生，并跟随 `SubMenu.SubScene` 自动更新，不写死目标场景路径。
- `脚本(C#)/场景/子场景/SubMenu.cs` 增加 `[Export] UseGildedPageRift`、三段 `[Export] Rift*Duration` 和 `_entering` 重入保护；`脚本(C#)/游戏控制/SceneManager.cs` 增加可等待的 `JumpToSubAsync`，原 `JumpToSub` 继续作为 `async void` 包装供全项目使用；`BattleSubMenuScene.cs` 未改动。
- 已验证：`dotnet build` 0 警告 0 错误；实际运行主场景 → 从「植物任务」进入 C# 版 BookFlip → 打开出征准备 → 点击「开始」→ 目标节点变为「战斗场景」，全流程 19 项断言通过（含三段时长读取断言），遮罩无残留，旧 BookFlip 留在返回栈。另以 144 Hz 实机逐帧计时验证：首次预热后点击起播无长帧，`PackedScene.Instantiate` 约 2–3 ms；剩余约 0.15 秒的 `AddChild` 长帧发生在已冻结动效的金线阶段，前后 `motion_time` 相同，画面无动画停顿。

## 布局速查

- `scripts/BookFlipStage.cs` 的 `DisplayW=840`、`DisplayH=945`、`BookCenter=(960,490.5)`、`CameraDistance=10000` 决定书在游戏画面里的大小、位置和立体透视。
- `book_flip.tscn` 的 `BookFlip` 静态缩放 `(0.6666667,0.6666667)`、`BookBase` 位置 `(12,-48)`/缩放 `(0.5,0.5)`、按钮容器缩放 `(0.6666667,0.6666667)`，以及 `assets/book/book_base.png` 需要与这些数值保持一致。
- `book_base.png`、桌面背景和 `assets/book/layout.json` 由 demo 根目录的 `tools/build_assets.py` 生成；只修改页面内容时不需要重新生成它们。
- 纸张弯曲、颜色、队列等可调导出参数都仍然在 `BookFlip` 根节点的检查器里。

许可：字体为 Noto Serif SC（SIL OFL 1.1，见 `assets/fonts/OFL.txt`）；页面/书封画面来自本示例提供的素材。
