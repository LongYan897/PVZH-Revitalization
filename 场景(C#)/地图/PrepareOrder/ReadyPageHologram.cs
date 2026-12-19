using Godot;
using System;

/// <summary>
/// Gentle right-anchored reveal for 战斗准备菜单.
///
/// NOTE: file/class name are legacy and intentionally kept so existing
/// references (BookFlipStage._readyPage, PlayReadyPageIntro, CloseClicked,
/// IntroFinished/OutroFinished) stay valid. The visual is no longer a hologram
/// or a forceful comic impact.
///
/// The right edge stays locked to the screen edge during the whole transition
/// (pivot = right centre), so no empty strip appears on the right. The menu
/// only unfolds horizontally from slightly narrower to its normal width with a
/// soft fade, and on exit softly narrows back and fades. No translation, no
/// rotation, no bounce and no coloured light. This respects the muted UI and
/// its fade gradient on the left.
/// </summary>
[GlobalClass]
public partial class ReadyPageHologram : Control
{
    [Signal]
    public delegate void IntroFinishedEventHandler();

    [Signal]
    public delegate void OutroFinishedEventHandler();

    [Export(PropertyHint.Range, "0.2,1.2,0.01")]
    public float IntroDuration { get; set; } = 0.42f;

    [Export(PropertyHint.Range, "0.15,0.8,0.01")]
    public float OutroDuration { get; set; } = 0.24f;

    /// <summary>
    /// Initial horizontal scale around the fixed right-edge pivot. 0.90 means
    /// the menu starts 10% narrower, revealing leftward into its full width.
    /// Vertical scale stays exactly 1.0 so top/bottom never open a gap either.
    /// </summary>
    [Export(PropertyHint.Range, "0.78,1.0,0.005")]
    public float StartWidthScale { get; set; } = 0.90f;

    public bool IsIntroPlaying { get; private set; }
    public bool IsOutroPlaying { get; private set; }
    public bool IsTransitioning => IsIntroPlaying || IsOutroPlaying;

    private CanvasGroup _contentGroup;
    private ShaderMaterial _surface;
    private Tween _menuTween;
    private TextureButton _backButton;

    // Plain C# event; kept exactly as the close-X users in BookFlipStage expect.
    public event Action CloseClicked;

    public override void _Ready()
    {
        _contentGroup = GetNodeOrNull<CanvasGroup>("HoloContent");
        _surface = _contentGroup?.Material as ShaderMaterial;

        _backButton = GetNode<TextureButton>("HoloContent/背景底版/返回按钮X");
        _backButton.Pressed += () =>
        {
            CloseClicked?.Invoke();
            PlayOutro();
        };

        Resized += UpdatePivot;
        UpdatePivot();

        // ShaderMaterial does not expose source defaults through
        // get_shader_parameter in this CanvasGroup setup; assign them clearly.
        SetEffect("fade", 1f);
        SetEffect("halftone_strength", 0.24f);
        SetEffect("halftone_density", 115f);
        if (_surface != null)
            _surface.SetShaderParameter("ink_color", new Color(0.045f, 0.060f, 0.105f));
    }

    private void UpdatePivot()
    {
        // Screen-right edge, vertically centred. Width contracts toward this
        // edge, so the panel's right border never leaves the screen and the
        // left fade gradient simply flows open.
        PivotOffset = new Vector2(Size.X, Size.Y * 0.5f);
    }

    private void SetEffect(string parameter, float value)
    {
        if (_surface != null)
            _surface.SetShaderParameter(parameter, value);
    }

    private void KillTweens()
    {
        if (_menuTween != null && _menuTween.IsValid())
            _menuTween.Kill();
        _menuTween = null;
    }

    /// <summary>
    /// Gentle horizontal unfold anchored at the right edge. No slide, no tilt,
    /// no overshoot, no light burst.
    /// </summary>
    public void PlayIntro()
    {
        KillTweens();
        IsIntroPlaying = true;
        IsOutroPlaying = false;
        Show();
        UpdatePivot();

        Position = Vector2.Zero;
        Rotation = 0f;
        Scale = new Vector2(StartWidthScale, 1f);
        SetEffect("fade", 0f);

        float glideDuration = Mathf.Max(IntroDuration * 0.90f, 0.05f);
        _menuTween = CreateTween();
        _menuTween.SetParallel(true);
        _menuTween.TweenMethod(Callable.From<float>(value => SetEffect("fade", value)), 0f, 1f, IntroDuration)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        _menuTween.TweenProperty(this, "scale", Vector2.One, glideDuration)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _menuTween.Finished += OnIntroTweenFinished;
    }

    private void OnIntroTweenFinished()
    {
        if (!IsIntroPlaying)
            return;
        IsIntroPlaying = false;
        Position = Vector2.Zero;
        Rotation = 0f;
        Scale = Vector2.One;
        SetEffect("fade", 1f);
        EmitSignal(SignalName.IntroFinished);
    }

    /// <summary>
    /// Softly narrow back toward the anchored right edge and fade out.
    /// </summary>
    public void PlayOutro()
    {
        if (!Visible && !IsTransitioning)
        {
            EmitSignal(SignalName.OutroFinished);
            return;
        }

        KillTweens();
        IsIntroPlaying = false;
        IsOutroPlaying = true;

        float glideDuration = Mathf.Max(OutroDuration * 0.90f, 0.05f);
        _menuTween = CreateTween();
        _menuTween.SetParallel(true);
        _menuTween.TweenProperty(this, "scale", new Vector2(StartWidthScale, 1f), glideDuration)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        float fadeDuration = Mathf.Max(OutroDuration * 0.82f, 0.05f);
        _menuTween.TweenMethod(Callable.From<float>(value => SetEffect("fade", value)), 1f, 0f, fadeDuration)
            .SetDelay(Mathf.Max(OutroDuration * 0.14f, 0.02f)).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        _menuTween.Finished += OnOutroTweenFinished;
    }

    private void OnOutroTweenFinished()
    {
        if (!IsOutroPlaying)
            return;
        IsOutroPlaying = false;
        Hide();
        Position = Vector2.Zero;
        Rotation = 0f;
        Scale = Vector2.One;
        SetEffect("fade", 1f);
        EmitSignal(SignalName.OutroFinished);
    }
}
