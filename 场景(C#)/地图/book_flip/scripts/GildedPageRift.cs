using Controller;
using Godot;
using Scene;
using System;
using System.Threading.Tasks;

/// <summary>
/// BookFlip「开始」按钮的鎏金书缝转场。
///
/// 流程：墨潮从按钮位置涌起（cover 0→1）→ 画面完全由墨纸与中缝金线覆盖 →
/// 由 SceneManager 正常加载并显示目标场景 → 书缝从中间向两侧展开（reveal 0→1），
/// 露出目标场景的真实画面。遮罩放在独立的顶层 CanvasLayer 上，只绘制自己，
/// 不采样屏幕，因此不会和 BookFlip 的 SubViewport 页面管线冲突，也不依赖目标场景类型。
/// </summary>
public static class GildedPageRift
{
    private const string ShaderPath =
        "res://场景(C#)/地图/book_flip/effects/gilded_page_rift.gdshader";

    // 主场景里最高的是 Load(1020) 与 Des(1000)，转场必须盖住它们。
    private const int OverlayLayer = 1100;

    // 默认节奏（秒），可在开始按钮的 SubMenu 检查器「鎏金书缝转场」分组里分别修改。
    public const float DefaultCoverDuration = 1.10f;
    public const float DefaultHoldDuration = 0.30f;
    public const float DefaultRevealDuration = 1.25f;

    private static bool _running;
    private static bool _shaderWarmupStarted;

    public static bool IsRunning => _running;

    /// <summary>在 BookFlip 加载阶段同时预热目标 PackedScene 和转场着色器管线。</summary>
    public static void Prewarm(SubMenu menu, SceneTree tree)
    {
        PreloadTarget(menu);
        if (tree != null)
            WarmupShader(tree);
    }

    /// <summary>
    /// 在后台线程预先读取目标 PackedScene 及其依赖。这样点击「开始」后
    /// SubMenu.Instantiate() 里的 GD.Load 只需命中缓存，不必在金色书脊阶段
    /// 再花约 0.1 秒同步读盘，避免转场出现加载卡顿。
    /// </summary>
    public static void PreloadTarget(SubMenu menu)
    {
        if (menu == null || !GodotObject.IsInstanceValid(menu))
            return;
        string path = menu.SubScene;
        if (string.IsNullOrWhiteSpace(path))
            return;

        ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path);
        if (status == ResourceLoader.ThreadLoadStatus.Loaded
            || status == ResourceLoader.ThreadLoadStatus.InProgress)
            return;

        // 失败时由正式 JumpToSubAsync 里的 GD.Load 给出原有错误提示，这里保持静默并让流程照常。
        ResourceLoader.LoadThreadedRequest(path, string.Empty, true, ResourceLoader.CacheMode.Reuse);
    }

    /// <summary>
    /// 首次点击时才渲染转场着色器，会让显卡管线编译落在那一次点击上（实测可造成约 0.15 秒卡顿）。
    /// 这里在 BookFlip 进入场景时画一个 1×1 的透明预热片，把管线编译提前到读图阶段。
    /// </summary>
    private static async void WarmupShader(SceneTree tree)
    {
        if (_shaderWarmupStarted)
            return;
        _shaderWarmupStarted = true;
        try
        {
            Shader shader = GD.Load<Shader>(ShaderPath);
            if (shader == null)
                return;

            var layer = new CanvasLayer
            {
                Name = "GildedPageRiftWarmup",
                Layer = -4096,
                ProcessMode = Node.ProcessModeEnum.Disabled,
            };
            tree.Root.AddChild(layer);
            var probe = new ColorRect
            {
                Color = Colors.White,
                Size = new Vector2(2f, 2f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Material = new ShaderMaterial
                {
                    Shader = shader,
                    ResourceLocalToScene = true,
                },
            };
            layer.AddChild(probe);
            // cover=0/reveal=0 时着色器整片 discard，透明不可见，但仍会编译并缓存该管线。
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (GodotObject.IsInstanceValid(layer))
                layer.QueueFree();
        }
        catch (Exception e)
        {
            GD.PushWarning($"[GildedPageRift] 着色器预热失败（不影响正式转场）：{e.Message}");
        }
    }

    /// <summary>使用默认节奏播放一次完整转场。</summary>
    public static Task PlayAsync(SubMenu menu)
    {
        return PlayAsync(menu, DefaultCoverDuration, DefaultHoldDuration, DefaultRevealDuration);
    }

    /// <summary>
    /// 播放一次完整转场，并在新场景可显示后返回。仅由 BookFlip 开始按钮的
    /// SubMenu 调用，同一时刻重复触发会直接忽略。<paramref name="coverDuration"/>、
    /// <paramref name="holdDuration"/>、<paramref name="revealDuration"/> 单位为秒。
    /// </summary>
    public static async Task PlayAsync(SubMenu menu, float coverDuration, float holdDuration, float revealDuration)
    {
        if (_running || menu == null || !GodotObject.IsInstanceValid(menu))
            return;

        // Inspector 的取值范围之外也可能通过代码/场景文件传入，这里统一收敛，
        // 避免负时长或零长度 Tween 让整个转场卡在遮罩里。
        coverDuration = Mathf.Max(coverDuration, 0.05f);
        holdDuration = Mathf.Max(holdDuration, 0f);
        revealDuration = Mathf.Max(revealDuration, 0.05f);

        _running = true;
        var tree = (SceneTree)Engine.GetMainLoop();
        GildedPageRiftOverlay overlay = null;
        bool jumpAttempted = false;

        try
        {
            Shader shader = GD.Load<Shader>(ShaderPath);
            if (shader == null)
            {
                GD.PushWarning($"[GildedPageRift] 缺少着色器：{ShaderPath}，直接切换场景。");
                jumpAttempted = true;
                await SceneManager.JumpToSubAsync(menu);
                return;
            }

            overlay = new GildedPageRiftOverlay
            {
                Name = "GildedPageRift",
                Layer = OverlayLayer,
                // Root's Window is always-processing; make the overlay and its
                // tween explicitly pausable so pausing the game also pauses
                // the transition instead of letting it run out underneath.
                ProcessMode = Node.ProcessModeEnum.Pausable,
            };
            tree.Root.AddChild(overlay);

            // 全屏接收鼠标，转场期间阻止点击穿透到旧场景或刚显示的新场景。
            var sheet = new ColorRect
            {
                Name = "InkSheet",
                Color = Colors.White,
                MouseFilter = Control.MouseFilterEnum.Stop,
            };
            overlay.AddChild(sheet);
            sheet.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

            var material = new ShaderMaterial
            {
                Shader = shader,
                ResourceLocalToScene = true,
            };
            sheet.Material = material;
            overlay.BindMaterial(material);

            Vector2 viewSize = sheet.GetViewportRect().Size;
            Vector2 buttonCenter = menu.GetGlobalRect().GetCenter();
            material.SetShaderParameter("aspect_ratio",
                (float)(viewSize.X / Math.Max(viewSize.Y, 1.0f)));
            material.SetShaderParameter("focal", new Vector2(
                Mathf.Clamp(buttonCenter.X / Math.Max(viewSize.X, 1.0f), 0.04f, 0.96f),
                Mathf.Clamp(buttonCenter.Y / Math.Max(viewSize.Y, 1.0f), 0.04f, 0.96f)));
            material.SetShaderParameter("cover", 0f);
            material.SetShaderParameter("reveal", 0f);

            // 等遮罩真正进入渲染树并完成首帧布局，再开始推墨潮。
            await overlay.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

            Tween coverTween = overlay.CreateTween();
            coverTween.TweenMethod(
                    Callable.From<float>(value => material.SetShaderParameter("cover", value)),
                    0f, 1f, coverDuration)
                .SetTrans(Tween.TransitionType.Quart)
                .SetEase(Tween.EaseType.InOut);
            await overlay.ToSignal(coverTween, Tween.SignalName.Finished);

            // 墨潮已经铺满。书脊停留 + 目标场景挂树期间冻结墨纸动效：
            // 此时画面本来就只有一条静止的金色书脊，加载帧耗不会再表现为“金线呼吸卡一下”。
            overlay.SetMotionRunning(false);

            if (holdDuration > 0f)
            {
                Tween holdTween = overlay.CreateTween();
                holdTween.TweenInterval(holdDuration);
                await overlay.ToSignal(holdTween, Tween.SignalName.Finished);
            }

            // 此刻画面是不透明的墨纸，才真正实例化并显示战斗场景。
            jumpAttempted = true;
            bool jumped = await SceneManager.JumpToSubAsync(menu);

            // 场景已就绪，恢复书脊/墨纸动效，再从连续相位开始揭示，画面不会跳变。
            overlay.SetMotionRunning(true);

            // 给目标场景两个渲染帧（卡牌、按钮、Spine 等首帧布局），
            // 再让书缝展开，避免第一帧闪烁或未排版的控件露出来。
            await overlay.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            await overlay.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

            Tween revealTween = overlay.CreateTween();
            revealTween.TweenMethod(
                    Callable.From<float>(value => material.SetShaderParameter("reveal", value)),
                    0f, 1f, jumped ? revealDuration : Mathf.Min(revealDuration, 0.42f))
                .SetTrans(Tween.TransitionType.Cubic)
                .SetEase(Tween.EaseType.Out);
            await overlay.ToSignal(revealTween, Tween.SignalName.Finished);
        }
        catch (Exception e)
        {
            GD.PushError($"[GildedPageRift] 转场失败：{e}");
            // 遮罩建立前或覆盖途中出错时也不能把玩家困住，兜底执行原来的跳转。
            if (!jumpAttempted)
            {
                jumpAttempted = true;
                try
                {
                    await SceneManager.JumpToSubAsync(menu);
                }
                catch (Exception jumpError)
                {
                    GD.PushError($"[GildedPageRift] 兜底跳转失败：{jumpError}");
                }
            }
        }
        finally
        {
            if (overlay != null && GodotObject.IsInstanceValid(overlay))
                overlay.QueueFree();
            _running = false;
        }
    }
}
