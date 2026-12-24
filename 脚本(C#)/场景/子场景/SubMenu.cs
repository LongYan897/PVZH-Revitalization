using Controller;
using Godot;
namespace Scene;

[GlobalClass]
public partial class SubMenu : Control
{
    [Export]
    public string SubScene { get; set; }
    /// <summary>
    /// 打开这个菜单时是否显示加载界面。<br/>
    /// </summary>
    [Export]
    public bool ShowLoading { get; set; } = true;
    /// <summary>
    /// 是否控制中心为 0.5,0.5
    /// </summary>
    [Export]
    public bool CenterPivot { get; set; } = false;
    /// <summary>
    /// 是否是常驻按钮(不会取消可以点按)
    /// </summary>
    [Export]
    public bool IsConstant { get; set; } = false;
    /// <summary>
    /// 是否点击后只保留好友和设置按钮
    /// </summary>
    [Export]
    public bool IsPersistNess { get; set; } = false;
    /// <summary>
    /// 是否打开其他同层级的SubMenu
    /// </summary>
    [Export]
    public bool IsSameSub { get; set; } = false;
    /// <summary>
    /// BookFlip 的「开始」按钮：先完整播放鎏金书缝转场，再加载目标场景，
    /// 等目标场景可显示后从书缝中揭开它。其它菜单保持原来的直接跳转。
    /// </summary>
    [ExportGroup("鎏金书缝转场")]
    [Export]
    public bool UseGildedPageRift { get; set; } = false;
    /// <summary>墨潮从按钮涌出到完全盖住画面的秒数。</summary>
    [Export(PropertyHint.Range, "0.10,5.00,0.01")]
    public float RiftCoverDuration { get; set; } = GildedPageRift.DefaultCoverDuration;
    /// <summary>墨纸盖住后、加载目标场景前，中央金色书脊停留的秒数；0 表示不停留。</summary>
    [Export(PropertyHint.Range, "0.00,3.00,0.01")]
    public float RiftHoldDuration { get; set; } = GildedPageRift.DefaultHoldDuration;
    /// <summary>目标场景就绪后，书缝向两侧展开并露出画面的秒数。</summary>
    [Export(PropertyHint.Range, "0.10,5.00,0.01")]
    public float RiftRevealDuration { get; set; } = GildedPageRift.DefaultRevealDuration;
    private SubMenuScene SubmenuScene;
    private float InitScale;
    public void ResetPress() => canPress = true;
    public object Payload { get; set; }
    public SubMenuScene GetScene() => SubmenuScene;

    public sealed override void _Ready()
    {
        if (PivotOffset == Vector2.Zero && PivotOffsetRatio == Vector2.Zero && CenterPivot)
            PivotOffsetRatio = new Vector2(0.5f, 0.5f);
        InitScale = Scale.X;
        GetNode<Button>("Button").Pressed += Enter;
        GetNode<Button>("Button").MouseDefaultCursorShape = CursorShape.PointingHand;
        ReadyField();
    }
    public sealed override void _EnterTree()
    {
        SceneManager.Register(this);
    }
    protected virtual void ReadyField()
    { }
    public void Function(bool enable)
    {
        GetNode<Button>("Button").MouseFilter = enable ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
    }
    private bool _entering;
    private async void Enter()
    {
        if (!canPress || _entering) return;
        _entering = true;
        try
        {
            if (!IsConstant)
                canPress = false;
            Tween tween = CreateTween();
            tween.TweenProperty(this, "scale", (InitScale - 0.05f) * new Vector2(1, 1), 0.1f);
            tween.TweenProperty(this, "scale", InitScale * new Vector2(1, 1), 0.1f);
            await ToSignal(tween, Tween.SignalName.Finished);
            EnterField();
            if (UseGildedPageRift)
                await GildedPageRift.PlayAsync(
                    this, RiftCoverDuration, RiftHoldDuration, RiftRevealDuration);
            else
                SceneManager.JumpToSub(this);
        }
        finally
        {
            _entering = false;
        }
    }
    protected virtual void EnterField()
    { }
    public sealed override void _ExitTree()
    {
        SceneManager.Unregister(this);
    }

    private bool canPress = true;
    public SubMenuScene Instantiate()
    {
        SubmenuScene = null;
        if (string.IsNullOrWhiteSpace(SubScene))
        {
            GD.PushError($"[SubMenu] {Name} 没有设置 SubScene");
            return null;
        }
        PackedScene packed = GD.Load<PackedScene>(SubScene);
        if (packed == null)
        {
            GD.PushError($"[SubMenu] 加载子场景失败：{SubScene}");
            return null;
        }
        Node node = packed.Instantiate();
        if (node is SubMenuScene scene)
        {
            SubmenuScene = scene;
            return scene;
        }
        GD.PushError($"[SubMenu] {SubScene} 的根节点不是 SubMenuScene（请在根节点挂继承 SubMenuScene 的脚本）");
        node.Free();
        return null;
    }
    public void FreeScene()
    {
        if (SubmenuScene != null && GodotObject.IsInstanceValid(SubmenuScene))
        {
            SubmenuScene.IsOpening = false;
            SubmenuScene.QueueFree();
        }
        SubmenuScene = null;
    }

    public void Destory()
    {
        SubmenuScene.IsOpening = false;
        Visible = true;
        canPress = true;
        Tween tween = CreateTween();
        tween.TweenProperty(this, "scale", (InitScale + 0.05f) * new Vector2(1, 1), 0.15f);
        tween.TweenProperty(this, "scale", InitScale * new Vector2(1, 1), 0.1f);
        FreeScene();
    }
    public void Reparent(Node node)
    {
        SubmenuScene.Reparent(node);
    }
}
