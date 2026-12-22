using Controller;
using Godot;
using Pack;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Card;

[GlobalClass]
public partial class CardDesPanel : Panel
{
    private static readonly PackedScene Scene =
        "res://场景(C#)/卡牌描述.tscn".Load<PackedScene>();

    private static readonly List<CardDesPanel> OpenPanels = new();

    private const float PanelScale = 0.8f;

    private SpecLabel _rtl;
    private Control _blocker;
    private bool _closing;

    public override void _Ready()
    {
        _rtl = GetNode<SpecLabel>("Control/RichTextLabel");
        _blocker = GetNode<Control>("Control");

        MouseFilter = MouseFilterEnum.Ignore;
        _blocker.MouseFilter = MouseFilterEnum.Ignore;

        _rtl.ExtraSize = 12f;
        _rtl.FitContent = true;
        _rtl.ScrollActive = false;

        Scale = Vector2.Zero;
        Modulate = new Color(1, 1, 1, 0);

        OpenPanels.Add(this);
        ZIndex = 2048 + OpenPanels.Count - 1;
    }

    public override void _Input(InputEvent @event)
    {
        if (_closing) return;
        if (@event is not InputEventMouseButton mb || !mb.Pressed) return;
        if (OpenPanels[^1] != this) return;

        Vector2 mousePos = GetGlobalMousePosition();

        Rect2 panelRect = new Rect2(GlobalPosition, Size * Scale);
        if (panelRect.HasPoint(mousePos)) return;

        Rect2 rtlRect = new Rect2(_rtl.GlobalPosition, _rtl.Size * _rtl.Scale);
        if (rtlRect.HasPoint(mousePos)) return;

        GetViewport().SetInputAsHandled();
        Close();
    }

    private const float MaxTextWidth = 400f;
    private const float PadX = 20f;
    private const float PadY = 16f;

    private async Task FitToContent()
    {
        _blocker.AnchorLeft = 0;
        _blocker.AnchorTop = 0;
        _blocker.AnchorRight = 1;
        _blocker.AnchorBottom = 1;
        _blocker.OffsetLeft = 0;
        _blocker.OffsetTop = 0;
        _blocker.OffsetRight = 0;
        _blocker.OffsetBottom = 0;
        _blocker.Position = Vector2.Zero;

        _rtl.AnchorLeft = 0;
        _rtl.AnchorTop = 0;
        _rtl.AnchorRight = 0;
        _rtl.AnchorBottom = 0;

        _rtl.FitContent = true;
        _rtl.ScrollActive = false;

        _rtl.Position = new Vector2(PadX, PadY);
        _rtl.Size = new Vector2(MaxTextWidth, 0);

        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        float h = _rtl.GetContentHeight();
        if (h <= 0f) h = _rtl.Size.Y;

        _rtl.Position = new Vector2(PadX, PadY);
        _rtl.Size = new Vector2(MaxTextWidth, h);

        Size = new Vector2(MaxTextWidth + PadX * 2f, h + PadY * 2f);
    }

    private void PlayOpen()
    {
        var tween = CreateTween();
        tween.SetParallel(true);
        tween.SetTrans(Tween.TransitionType.Back);
        tween.SetEase(Tween.EaseType.Out);

        tween.TweenProperty(this, "scale", new Vector2(PanelScale, PanelScale), 0.35f);
        tween.TweenProperty(this, "modulate", new Color(1, 1, 1, 1), 0.2f);
    }

    private void Close()
    {
        if (_closing) return;
        _closing = true;

        OpenPanels.Remove(this);

        var tween = CreateTween();
        tween.SetParallel(true);
        tween.SetTrans(Tween.TransitionType.Back);
        tween.SetEase(Tween.EaseType.In);

        tween.TweenProperty(this, "scale", Vector2.Zero, 0.25f);
        tween.TweenProperty(this, "modulate", new Color(1, 1, 1, 0), 0.2f);

        tween.Finished += QueueFree;
    }

    public async Task SetContent(string desc)
    {
        await _rtl.SetContentAsync(desc);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await FitToContent();
    }

    public static async void ShowAt(string desc, Vector2 globalPos)
    {
        var panel = Scene.Instantiate<CardDesPanel>();
        Main.DesLayer.AddChild(panel);

        await panel.SetContent(desc);
        panel.PositionPanelAbove(globalPos);
        panel.PlayOpen();
    }

    private void PositionPanelAbove(Vector2 globalPos)
    {
        CallDeferred(nameof(DoPosition), globalPos);
    }

    private void DoPosition(Vector2 globalPos)
    {
        Vector2 size = Size * PanelScale;
        Vector2 pos = globalPos - new Vector2(size.X / 2f, size.Y + 30f);
        Position = pos;

        var viewport = GetViewportRect().Size;
        if (Position.X < 0) Position = new Vector2(0, Position.Y);
        if (Position.X + size.X > viewport.X)
            Position = new Vector2(viewport.X - size.X, Position.Y);
        if (Position.Y < 0) Position = new Vector2(Position.X, 0);
    }
}