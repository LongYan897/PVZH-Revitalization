# book_flip · 可移植书本翻页模块

这是整个翻书功能唯一需要复制的文件夹。它包含场景、脚本、着色器、原始页面、字体、效果和示例页面，**不依赖外部的 tests、tools、preview 或 Project Settings 脚本**。

## 移植到另一个 Godot 项目

1. 把整个 `book_flip/` 文件夹复制到目标 Godot 项目的**根目录**（让它成为 `res://book_flip/`，请保留这个名字，内部 `res://book_flip/...` 引用依赖它）。
2. 在目标项目中把 `res://book_flip/book_flip.tscn` 设为主场景，或把该场景实例化到你的场景里并铺满画面。无需安装插件、autoload 或复制其他文件。
3. 目标项目建议设置（编辑器 → 项目设置）：
   - 显示 → 窗口 → 大小 → 视口宽度：`1920`，视口高度：`1080`
   - 显示 → 窗口 → 拉伸 → 模式：`canvas_items`；宽高比：`keep`
   - 这样书本会自动按 16:9 设计尺寸铺满游戏画面，并随窗口缩放；不同宽高比只会在游戏窗口内留边。
4. 本模块**不会把操作系统窗口切到全屏**。它只负责让书在 1920×1080 游戏画面里接近满屏显示；要不要把 OS 窗口全屏是目标项目自己的窗口设置。
5. 如果目标项目已有不同的画面缩放方案，也可以保留自己的 Project Settings，只要确保实例化的书本场景最终被缩放/裁切到合适的 16:9 区域。

> 当前 demo 的 `project.godot` 采用 1920×1080 设计分辨率、默认 1600×900 可缩放窗口；复制 `book_flip/` 后目标项目推荐同样设置。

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

## 布局速查

- `scripts/book_stage.gd` 的 `DISPLAY_W=840`、`DISPLAY_H=945`、`BOOK_CENTER=(960,490.5)`、`CAMERA_DISTANCE=10000` 决定书在游戏画面里的大小、位置和立体透视。
- `book_flip.tscn` 的 `BookBase.position`、按钮位置，以及 `book_flip/assets/book/book_base.png` 需要与这些数值保持一致。
- `book_base.png`、桌面背景和 `assets/book/layout.json` 由 demo 根目录的 `tools/build_assets.py` 生成；只修改页面内容时不需要重新生成它们。
- 纸张弯曲、颜色、队列等可调导出参数都仍然在 `BookFlip` 根节点的检查器里。

许可：字体为 Noto Serif SC（SIL OFL 1.1，见 `assets/fonts/OFL.txt`）；页面/书封画面来自本示例提供的素材。
