using Godot;
using System;

/// <summary>
/// Refined iridescent-foil reveal for 战斗准备菜单.
///
/// NOTE: file/class name are legacy and kept so existing references
/// (BookFlipStage._readyPage, PlayReadyPageIntro, CloseClicked,
/// IntroFinished/OutroFinished) stay valid.
///
/// The menu never scales or slides: reveal is a crisp right-to-left hologram
/// wipe. Each revealed pixel is the original full-size UI at full opacity; the
/// narrow prism-foil blade and its light threads travel across and expose more
/// of it. Outro wipes left-to-right back into the screen's right edge and hides.
/// No alpha fade / blur is applied to the revealed UI. The right edge never
/// leaves the screen. A very subtle idle foil glint stays in the shader at rest.
/// </summary>
[GlobalClass]
public partial class ReadyPageHologram : Control
{
    [Signal]
    public delegate void IntroFinishedEventHandler();

    [Signal]
    public delegate void OutroFinishedEventHandler();

    [Export(PropertyHint.Range, "0.25,1.5,0.01")]
    public float IntroDuration { get; set; } = 0.56f;

    [Export(PropertyHint.Range, "0.2,1.0,0.01")]
    public float OutroDuration { get; set; } = 0.32f;

    /// <summary>Strength of the very slow pearl glint while resting.</summary>
    [Export(PropertyHint.Range, "0.0,0.2,0.005")]
    public float IdleSheenStrength { get; set; } = 0.09f;

    public bool IsIntroPlaying { get; private set; }
    public bool IsOutroPlaying { get; private set; }
    public bool IsTransitioning => IsIntroPlaying || IsOutroPlaying;

    private CanvasGroup _contentGroup;
    private ShaderMaterial _surface;
    private Tween _menuTween;
    private TextureButton _backButton;
    private GpuParticles2D _edgeDust;
    private GpuParticles2D _edgeGlints;
    private float _edgeLeftX;

    // Must match the front_x mapping in ready_page_holo.gdshader.
    private const float SweepFrontStart = 1.05f;
    private const float SweepFrontEnd = 0.25f;

    // Plain C# event; kept exactly as the close-X users in BookFlipStage expect.
    public event Action CloseClicked;

    public override void _Ready()
    {
        _contentGroup = GetNodeOrNull<CanvasGroup>("HoloContent");
        _surface = _contentGroup?.Material as ShaderMaterial;
        Control cardPanel = GetNodeOrNull<Control>("HoloContent/背景底版");
        _edgeLeftX = cardPanel != null ? cardPanel.GetGlobalRect().Position.X : Size.X * 0.323f;
        _edgeDust = GetParent().GetNodeOrNull<GpuParticles2D>("ReadyPageEdgeDust");
        _edgeGlints = GetParent().GetNodeOrNull<GpuParticles2D>("ReadyPageEdgeGlints");
        if (_edgeDust != null)
            _edgeDust.Emitting = false;
        if (_edgeGlints != null)
        {
            _edgeGlints.Emitting = false;
            // Tiny procedural four-point sparkle; generated here so it needs no
            // extra imported art asset. It is reused by every particle.
            _edgeGlints.Texture = BuildSparkTexture();
        }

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
        SetEffect("holo_amount", 0f);
        SetEffect("sweep", 1f);
        SetEffect("idle_strength", IdleSheenStrength);
        SetEffect("halftone_strength", 0.16f);
        SetEffect("halftone_density", 115f);
        if (_surface != null)
            _surface.SetShaderParameter("ink_color", new Color(0.045f, 0.060f, 0.105f));
        ApplySweep(1f);
    }

    private static ImageTexture BuildSparkTexture()
    {
        const int size = 32;
        float half = (size - 1) * 0.5f;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - half) / half;
                float dy = Mathf.Abs(y - half) / half;
                float radial = Mathf.Sqrt(dx * dx + dy * dy);
                float glow = Mathf.Exp(-radial * radial * 5.0f) * 0.16f;
                float horizontal = Mathf.Pow(Mathf.Max(0f, 1f - dy * 9f), 2.0f)
                    * Mathf.Max(0f, 1f - dx);
                float vertical = Mathf.Pow(Mathf.Max(0f, 1f - dx * 9f), 2.0f)
                    * Mathf.Max(0f, 1f - dy);
                float core = Mathf.Max(0f, 1f - radial * 3.2f);
                float solid = Mathf.Max(core * 0.65f, Mathf.Max(horizontal, vertical));
                image.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp(Mathf.Max(glow, solid), 0f, 1f)));
            }
        }
        return ImageTexture.CreateFromImage(image);
    }

    private void UpdatePivot()
    {
        // Screen-right edge, vertically centred. Width contracts toward this
        // edge, so the panel's right border never leaves the screen.
        PivotOffset = new Vector2(Size.X, Size.Y * 0.5f);
    }

    private void SetEffect(string parameter, float value)
    {
        if (_surface != null)
            _surface.SetShaderParameter(parameter, value);
    }

    private void ApplySweep(float value)
    {
        SetEffect("sweep", value);
        float frontX = Mathf.Lerp(SweepFrontStart, SweepFrontEnd, value) * Size.X;
        Vector2 edgePosition = new(Mathf.Clamp(frontX, _edgeLeftX, Size.X), Size.Y * 0.5f);
        if (_edgeDust != null)
            _edgeDust.Position = edgePosition;
        if (_edgeGlints != null)
            _edgeGlints.Position = edgePosition;
    }

    private void SetEdgeParticles(bool emitting)
    {
        if (_edgeDust != null)
        {
            if (emitting)
                _edgeDust.Restart();
            _edgeDust.Emitting = emitting;
        }
        if (_edgeGlints != null)
        {
            if (emitting)
                _edgeGlints.Restart();
            _edgeGlints.Emitting = emitting;
        }
    }

    private void KillTweens()
    {
        if (_menuTween != null && _menuTween.IsValid())
            _menuTween.Kill();
        _menuTween = null;
    }

    /// <summary>
    /// Crisp right-to-left hologram wipe: the full-width panel is revealed by a
    /// prism-foil blade moving from the fixed right edge toward the left.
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
        Scale = Vector2.One;
        SetEffect("holo_amount", 1f);
        ApplySweep(0f);
        SetEdgeParticles(true);

        float sweepDuration = Mathf.Max(IntroDuration, 0.05f);
        _menuTween = CreateTween();
        _menuTween.TweenMethod(Callable.From<float>(value => ApplySweep(value)), 0f, 1f, sweepDuration)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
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
        SetEffect("holo_amount", 0f);
        ApplySweep(1f);
        SetEdgeParticles(false);
        EmitSignal(SignalName.IntroFinished);
    }

    /// <summary>
    /// Reverse the hologram wipe: the prism blade travels rightward, sharply
    /// erasing the panel from the left until it vanishes at the right edge.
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
        SetEffect("holo_amount", 1f);
        ApplySweep(1f);
        SetEdgeParticles(true);

        float sweepDuration = Mathf.Max(OutroDuration, 0.05f);
        _menuTween = CreateTween();
        _menuTween.TweenMethod(Callable.From<float>(value => ApplySweep(value)), 1f, 0f, sweepDuration)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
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
        SetEffect("holo_amount", 0f);
        SetEdgeParticles(false);
        ApplySweep(1f);
        EmitSignal(SignalName.OutroFinished);
    }
}
