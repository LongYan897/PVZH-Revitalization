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

## 战斗准备菜单：轻柔的右侧锚定出场/离场

`UI/战斗准备菜单` 挂的是 `场景(C#)/地图/PrepareOrder/ReadyPageHologram.cs`。文件名/类名是为了兼容现有引用而保留的；当前视觉是**配合弱 UI 与左侧淡化渐变的轻柔展开**，不再是全息，也不再是强冲击的漫画速度线。

- `HoloContent`（CanvasGroup）的 `ready_page_holo.gdshader` 保留全部原色、原有面板和左侧渐变，只叠一层很淡的中性 Ben-Day 网点；没有黄色高光、青色荧光、扫描线、色散或闪光。
- `book_flip.tscn` 已移除 `ReadyPageBeams` 黄色速度线节点及其材质引用，原来的 `ready_page_beam.gdshader` 也已删除。
- 出场约 **0.42 秒**：`PivotOffset=(1280,360)` 固定在屏幕右边缘中心；只让 `scale.x` 从 `StartWidthScale=0.90` 平滑舒展到 `1.0`，`scale.y` 始终为 `1.0`，没有位移、没有旋转、没有回弹过冲。同时 `fade` 从 0 柔和升到 1。菜单右边缘全程锚在屏幕右缘（实测面板 `right` 始终为 1279，不出现右侧空缺）。
- 离场约 **0.24 秒**：在同一个右边缘枢轴上，`scale.x` 柔和收窄回 0.90，同时淡出，随后自动 `Hide()`；同样没有位移或旋转。结束后尺寸、旋转与 shader fade 都恢复到可供下次使用的状态。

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

可调导出参数：`IntroDuration`、`OutroDuration`、`StartWidthScale`。动画中途再次调用会取消旧 Tween，重新从当前目标状态过渡。

## 布局速查

- `scripts/BookFlipStage.cs` 的 `DisplayW=840`、`DisplayH=945`、`BookCenter=(960,490.5)`、`CameraDistance=10000` 决定书在游戏画面里的大小、位置和立体透视。
- `book_flip.tscn` 的 `BookFlip` 静态缩放 `(0.6666667,0.6666667)`、`BookBase` 位置 `(12,-48)`/缩放 `(0.5,0.5)`、按钮容器缩放 `(0.6666667,0.6666667)`，以及 `assets/book/book_base.png` 需要与这些数值保持一致。
- `book_base.png`、桌面背景和 `assets/book/layout.json` 由 demo 根目录的 `tools/build_assets.py` 生成；只修改页面内容时不需要重新生成它们。
- 纸张弯曲、颜色、队列等可调导出参数都仍然在 `BookFlip` 根节点的检查器里。

许可：字体为 Noto Serif SC（SIL OFL 1.1，见 `assets/fonts/OFL.txt`）；页面/书封画面来自本示例提供的素材。
