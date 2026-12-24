using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Warm parchment-edge reveal + ancient-gold rune imprint for 战斗准备菜单.
///
/// NOTE: file/class name are legacy and kept so existing references
/// (BookFlipStage._readyPage, PlayReadyPageIntro, CloseClicked,
/// IntroFinished/OutroFinished) stay valid.
///
/// First the paper wipes in from right to left exactly as before. Only the
/// level name and its description (HoloContent/背景底版/IntroduceLabel/Title and
/// Detail) are hidden in the source UI during that reveal and drawn by one
/// dedicated CanvasGroup per line. rune_text_imprint.gdshader writes both lines
/// at the same time from left to right, with a narrow molten-gold leading edge, a soft thin aura and
/// sparse rising glints, then settles back to their untouched original colours.
/// The overlay uses the same paper edge as the main sheet. On completion the
/// source labels are shown again and the overlays are hidden, so the resting UI
/// is identical to the pre-effect layout and all other captions appear normally.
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
    private Shader _runeTextShader;
    private bool _edgeParticlesEmitting;
    private readonly List<RuneTextRun> _runeTexts = new();

    // Must match the front_x mapping in ready_page_holo.gdshader.
    private const float SweepFrontStart = 1.05f;
    private const float SweepFrontEnd = 0.25f;

    private sealed class RuneTextSpec
    {
        public string Path { get; }
        public string OverlayName { get; }
        public float Start { get; }
        public float End { get; }
        public float Seed { get; }

        public RuneTextSpec(string path, string overlayName, float start, float end, float seed)
        {
            Path = path;
            OverlayName = overlayName;
            Start = start;
            End = end;
            Seed = seed;
        }
    }

    private sealed class RuneTextRun
    {
        public Label Source { get; }
        public CanvasGroup Overlay { get; }
        public ShaderMaterial Material { get; }
        public float Start { get; }
        public float End { get; }
        public float Seed { get; }

        public RuneTextRun(Label source, CanvasGroup overlay, ShaderMaterial material,
            float start, float end, float seed)
        {
            Source = source;
            Overlay = overlay;
            Material = material;
            Start = start;
            End = end;
            Seed = seed;
        }
    }

    // 只给关卡名和关卡说明加印记：两行同时从左到右落印，避免先后接力拖慢
    // 入场。所有秒数均从 PlayIntro() 开始计时，总时长 0.66s。
    private static readonly RuneTextSpec[] RuneTextSpecs =
    {
        new("HoloContent/背景底版/IntroduceLabel/Title", "IntroText_Level", 0.18f, 0.66f, 0.31f),
        new("HoloContent/背景底版/IntroduceLabel/Detail", "IntroText_Detail", 0.18f, 0.66f, 0.73f),
    };

    private const string RuneTextShaderPath =
        "res://场景(C#)/地图/PrepareOrder/rune_text_imprint.gdshader";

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

        _runeTextShader = GD.Load<Shader>(RuneTextShaderPath);
        BuildRuneTextOverlays();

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
        if (_surface != null)
        {
            _surface.SetShaderParameter("ink_color", new Color(0.24f, 0.145f, 0.075f));
            _surface.SetShaderParameter("gold_color", new Color(1.0f, 0.87f, 0.59f));
        }
        ApplySweep(1f);
    }

    private void BuildRuneTextOverlays()
    {
        if (_runeTextShader == null)
        {
            GD.PushWarning($"缺少文字印记着色器：{RuneTextShaderPath}");
            return;
        }

        foreach (RuneTextSpec spec in RuneTextSpecs)
        {
            Label source = GetNodeOrNull<Label>(spec.Path);
            if (source == null)
            {
                GD.PushWarning($"战斗准备菜单缺少文字节点：{spec.Path}");
                continue;
            }

            // Duplicate the finished Label so fonts, outline, alignment and size
            // are identical. The original is hidden only while its overlay runs.
            Label clone = (Label)source.Duplicate();
            clone.Name = "ImprintLabel";
            clone.Owner = null;
            clone.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
            clone.Position = Vector2.Zero;
            clone.Size = source.Size;
            clone.PivotOffset = Vector2.Zero;
            clone.Rotation = 0f;
            clone.Scale = Vector2.One;
            clone.Visible = true;
            clone.MouseFilter = Control.MouseFilterEnum.Ignore;

            var material = new ShaderMaterial
            {
                Shader = _runeTextShader,
                ResourceLocalToScene = true,
            };
            material.SetShaderParameter("imprint", 0f);
            material.SetShaderParameter("sweep", 1f);
            material.SetShaderParameter("ancient_gold", new Color(1f, 0.70f, 0.27f));
            material.SetShaderParameter("molten_gold", new Color(1f, 0.91f, 0.66f));
            material.SetShaderParameter("ember", new Color(0.84f, 0.38f, 0.09f));
            material.SetShaderParameter("glow_strength", 1f);

            var overlay = new CanvasGroup
            {
                Name = spec.OverlayName,
                FitMargin = 24f,
                ClearMargin = 8f,
                Material = material,
            };
            AddChild(overlay);
            overlay.AddChild(clone);
            overlay.Visible = false;

            _runeTexts.Add(new RuneTextRun(
                source, overlay, material, spec.Start, spec.End, spec.Seed));
        }
    }

    private void UpdateRuneTextLayout()
    {
        Transform2D menuInverse = GetGlobalTransformWithCanvas().AffineInverse();
        Vector2 viewSize = GetViewportRect().Size;
        foreach (RuneTextRun run in _runeTexts)
        {
            // The overlay CanvasGroup is a sibling of HoloContent. Its transform
            // mirrors the source Label's global transform, so scaled button text
            // lands on exactly the same pixels without inheriting UI scaling.
            run.Overlay.Transform = menuInverse * run.Source.GetGlobalTransformWithCanvas();
            run.Material.SetShaderParameter("seed", run.Seed);
            run.Material.SetShaderParameter("ink_rect", BuildInkRect(run.Source, viewSize));
        }
    }

    private static Vector4 BuildInkRect(Label label, Vector2 viewSize)
    {
        Font font = label.GetThemeFont("font");
        int fontSize = label.GetThemeFontSize("font_size");
        // Title ends with a newline in the scene; measure only the visible line,
        // otherwise the ink rect is one empty line too tall and the diagonal
        // reveal is stretched below the actual glyphs.
        string displayText = label.Text.TrimEnd();
        Vector2 textSize = font.GetStringSize(displayText, HorizontalAlignment.Left, -1, fontSize);
        Vector2 spare = label.Size - textSize;
        float alignX = label.HorizontalAlignment switch
        {
            HorizontalAlignment.Center => 0.5f,
            HorizontalAlignment.Right => 1f,
            _ => 0f,
        };
        float alignY = label.VerticalAlignment switch
        {
            VerticalAlignment.Center => 0.5f,
            VerticalAlignment.Bottom => 1f,
            _ => 0f,
        };

        Vector2 textOrigin = new Vector2(spare.X * alignX, spare.Y * alignY);
        const float pad = 1f;
        Transform2D xform = label.GetGlobalTransformWithCanvas();
        Vector2 topLeft = xform * (textOrigin - new Vector2(pad, pad));
        Vector2 bottomRight = xform * (textOrigin + textSize + new Vector2(pad, pad));
        Vector2 screenSize = bottomRight - topLeft;
        return new Vector4(
            topLeft.X / viewSize.X,
            topLeft.Y / viewSize.Y,
            screenSize.X / viewSize.X,
            screenSize.Y / viewSize.Y);
    }

    private void SetRuneOverlaysVisible(bool visible)
    {
        foreach (RuneTextRun run in _runeTexts)
            run.Overlay.Visible = visible;
    }

    private void SetSourceTextVisible(bool visible)
    {
        foreach (RuneTextRun run in _runeTexts)
            run.Source.Visible = visible;
    }

    private float GetRuneIntroEndTime()
    {
        float end = 0f;
        foreach (RuneTextRun run in _runeTexts)
            end = Mathf.Max(end, run.End);
        return end;
    }

    private void ApplyIntroTime(float elapsed)
    {
        float sweepTime = Mathf.Max(IntroDuration, 0.05f);
        float sweepProgress = Mathf.Clamp(elapsed / sweepTime, 0f, 1f);
        float sweepValue = 0.5f - 0.5f * Mathf.Cos(sweepProgress * Mathf.Pi);
        ApplySweep(sweepValue);

        if (sweepProgress >= 1f && _edgeParticlesEmitting)
            SetEdgeParticles(false);

        foreach (RuneTextRun run in _runeTexts)
        {
            float duration = Mathf.Max(run.End - run.Start, 0.01f);
            float t = Mathf.Clamp((elapsed - run.Start) / duration, 0f, 1f);
            float eased = t * t * (3f - 2f * t);
            run.Material.SetShaderParameter("imprint", eased);
            run.Material.SetShaderParameter("sweep", sweepValue);
        }
    }

    private void FinishIntroVisuals()
    {
        Position = Vector2.Zero;
        Rotation = 0f;
        Scale = Vector2.One;
        SetEffect("holo_amount", 0f);
        ApplySweep(1f);
        foreach (RuneTextRun run in _runeTexts)
        {
            run.Material.SetShaderParameter("imprint", 1f);
            run.Material.SetShaderParameter("sweep", 1f);
        }
        SetEdgeParticles(false);
        SetRuneOverlaysVisible(false);
        SetSourceTextVisible(true);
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
        foreach (RuneTextRun run in _runeTexts)
            run.Material.SetShaderParameter("sweep", value);
        float frontX = Mathf.Lerp(SweepFrontStart, SweepFrontEnd, value) * Size.X;
        Vector2 edgePosition = new(Mathf.Clamp(frontX, _edgeLeftX, Size.X), Size.Y * 0.5f);
        if (_edgeDust != null)
            _edgeDust.Position = edgePosition;
        if (_edgeGlints != null)
            _edgeGlints.Position = edgePosition;
    }

    private void SetEdgeParticles(bool emitting)
    {
        _edgeParticlesEmitting = emitting;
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
    /// Reveal the parchment from right to left, then magically imprint the level
    /// name and its description. IntroFinished fires after both phases finish.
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
        UpdateRuneTextLayout();
        foreach (RuneTextRun run in _runeTexts)
        {
            run.Material.SetShaderParameter("imprint", 0f);
            run.Material.SetShaderParameter("sweep", 0f);
        }
        SetRuneOverlaysVisible(true);
        SetSourceTextVisible(false);
        SetEffect("holo_amount", 1f);
        ApplySweep(0f);
        SetEdgeParticles(true);

        float totalDuration = Mathf.Max(Mathf.Max(IntroDuration, 0.05f), GetRuneIntroEndTime());
        ApplyIntroTime(0f);
        _menuTween = CreateTween();
        _menuTween.TweenMethod(
                Callable.From<float>(value => ApplyIntroTime(value * totalDuration)),
                0f, 1f, totalDuration)
            .SetTrans(Tween.TransitionType.Linear);
        _menuTween.Finished += OnIntroTweenFinished;
    }

    private void OnIntroTweenFinished()
    {
        if (!IsIntroPlaying)
            return;
        IsIntroPlaying = false;
        FinishIntroVisuals();
        EmitSignal(SignalName.IntroFinished);
    }

    /// <summary>
    /// Reverse the parchment wipe. The glyph overlays are removed up front so
    /// the untouched source text leaves together with the sheet.
    /// </summary>
    public void PlayOutro()
    {
        if (!Visible && !IsTransitioning)
        {
            SetRuneOverlaysVisible(false);
            SetSourceTextVisible(true);
            EmitSignal(SignalName.OutroFinished);
            return;
        }

        KillTweens();
        IsIntroPlaying = false;
        IsOutroPlaying = true;
        SetRuneOverlaysVisible(false);
        SetSourceTextVisible(true);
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
        SetRuneOverlaysVisible(false);
        SetSourceTextVisible(true);
        ApplySweep(1f);
        EmitSignal(SignalName.OutroFinished);
    }
}
