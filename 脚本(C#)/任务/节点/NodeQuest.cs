using Godot;
using Logger;
using Pack;
using Play;
using Scene;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Quest;

[GlobalClass]
public partial class NodeQuest : Control
{
    private const string ProgressGrayShaderPath = "res://素材/着色器/任务灰化.gdshader";

    private static readonly PackedScene Scene = "res://场景(C#)/任务便签.tscn".Load<PackedScene>();
    private static readonly Dictionary<Quest, NodeQuest> instances = new();
    private static readonly Shader ProgressGrayShader =
        ResourceLoader.Exists(ProgressGrayShaderPath) ? ProgressGrayShaderPath.Load<Shader>() : null;

    public Quest QuestModel { get; private set; }
    private ShaderMaterial _progressMaterial;
    private Material _originalBgMaterial;

    private Quest _lastQuest;
    private Texture2D _originalBg3Texture;
    private bool _bg3Captured;
    private bool _iconOriginalVisible = true;
    private bool _iconCaptured;
    private Quest _boundWaitQuest;
    private bool _claiming;
    private bool _complete => QuestModel != null && QuestModel.IsCompleted;

    public static NodeQuest Create(Quest quest, bool isDeny)
    {
        var node = Scene.Instantiate<NodeQuest>();
        node.QuestModel = quest;
        node.Follow(quest, isDeny);
        instances[quest] = node;
        return node;
    }

    public override void _Ready()
    {
        GetNode<InputNineRect>("%操作").Input += (InputEvent @event) => NodeQuestInput(QuestModel.IsAccepted);
        ProcessMode = ProcessModeEnum.Always;
    }

    public static NodeQuest GetNode(Quest quest)
    {
        return instances.TryGetValue(quest, out var quest1) ? quest1 : null;
    }

    private bool isFlying = false;
    private async void NodeQuestInput(bool add)
    {
        if (isFlying) return;
        if (add && QuestManager.Accepted.Count >= 5) return;
        isFlying = true;
        try
        {
            if (!add)
            {
                GetNode<InputNineRect>("%操作").SelfModulate = new("ff1a1a");
                GetNode<Sprite2D>("%操作图标").Texture = "res://素材/ui/界面ui/deny.png".Load<Texture2D>();
            }
            else
            {
                GetNode<InputNineRect>("%操作").SelfModulate = new("08ff00");
                GetNode<Sprite2D>("%操作图标").Texture = "res://素材/ui/界面ui/confirm.png".Load<Texture2D>();
            }

            var center = GetNode<InputNineRect>("%操作");
            if (center.PivotOffset == Vector2.Zero)
                center.PivotOffset = center.Size / 2f;
            Tween tween = CreateTween();
            Tween tween1 = CreateTween();
            tween.SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(center, "scale", new Vector2(0.92f, 0.92f), 0.12f);
            tween.SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(center, "scale", new Vector2(1f, 1f), 0.18f);
            var preColor = center.SelfModulate;
            tween1.SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tween1.TweenProperty(center, "self_modulate", Colors.White, 0.12f);
            tween1.SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tween1.TweenProperty(center, "self_modulate", preColor, 0.18f);
            await PlayerQuestSubScene.GetQuest(QuestModel);
        }
        finally
        {
            isFlying = false;
        }
    }

    private void Follow(Quest quest, bool add)
    {
        var mainIcon = GetNode<TextureRect>("%主图标");
        var icon = GetNode<Sprite2D>("%图标");

        if (add)
        {
            GetNode<InputNineRect>("%操作").SelfModulate = new("ff1a1a");
            GetNode<Sprite2D>("%操作图标").Texture = "res://素材/ui/界面ui/deny.png".Load<Texture2D>();
        }
        else
        {
            GetNode<InputNineRect>("%操作").SelfModulate = new("08ff00");
            GetNode<Sprite2D>("%操作图标").Texture = "res://素材/ui/界面ui/confirm.png".Load<Texture2D>();
        }

        if (quest.Type == QuestType.Hero && quest is HeroQuest heroQuest)
        {
            mainIcon.Texture = heroQuest.Hero.Data.IconPath.Load<Texture2D>();
            mainIcon.Position = new Vector2(0, 2.0f);
            mainIcon.Scale = new Vector2(0.9f, 0.9f);
            icon.Visible = false;
        }
        else
        {
            mainIcon.Texture = quest.Rank();
            mainIcon.Position = new Vector2(33.0f, 20.0f);
            mainIcon.Scale = new Vector2(0.75f, 0.75f);
            icon.Texture = quest.Face();
            icon.Visible = true;
        }

        GetNode<Label>("%标题").Text = quest.Title;
        var frame = quest.Frame();
        GetNode<Sprite2D>("%背景").Texture = frame;
        GetNode<Sprite2D>("%背景2").Texture = frame;
        GetNode<Button>("%Button").Pressed += () => NodeQuestPressed(quest);

        ApplyProgress(quest);
        _lastQuest = quest;
        RefreshWaitState(quest);
    }

    private void ApplyProgress(Quest quest)
    {
        var progressPanel = GetNode<Panel>("%进度");
        if (quest.Type == QuestType.Event && ProgressGrayShader != null)
        {
            progressPanel.Visible = false;
            SetGrayProgress(quest.Progress);
        }
        else
        {
            progressPanel.Visible = true;
            progressPanel.Size = quest.Progress * new Vector2(470, 39);
            ClearGrayProgress();
        }
    }

    private void OnProgressChanged(Quest quest, float progress)
    {
        if (quest.Type == QuestType.Event && ProgressGrayShader != null)
            SetGrayProgress(progress);
        else
            GetNode<Panel>("%进度").Size = progress * new Vector2(470, 39);

        if (quest.State == QuestState.Accepted && quest.IsCompleted)
            QuestManager.CheckCompleted();
    }

    private void SetGrayProgress(float progress)
    {
        var bg = GetNode<Sprite2D>("%背景");
        if (_progressMaterial == null)
        {
            if (_originalBgMaterial == null)
                _originalBgMaterial = bg.Material;
            _progressMaterial = new ShaderMaterial { Shader = ProgressGrayShader };
            bg.Material = _progressMaterial;
        }
        _progressMaterial.SetShaderParameter("progress", Mathf.Clamp(progress, 0f, 1f));
    }

    private void ClearGrayProgress()
    {
        var bg = GetNode<Sprite2D>("%背景");
        if (_progressMaterial != null && bg.Material == _progressMaterial)
            bg.Material = _originalBgMaterial;
        _progressMaterial = null;
    }

    public override void _Process(double delta)
    {
        if (_lastQuest == null) return;
        RefreshWaitState(_lastQuest);
    }

    private void RefreshWaitState(Quest quest)
    {
        var remain = QuestRefreshService.GetRemaining(quest);
        bool completed = quest.State == QuestState.Completed;
        bool claimed = quest.HasClaimed;
        bool waiting = completed
                    && claimed
                    && remain is System.TimeSpan t && t > System.TimeSpan.Zero;

        var waitNode = GetNodeOrNull<CanvasItem>("%等待中");
        if (waitNode != null) waitNode.Visible = waiting;

        var completedNode = GetNodeOrNull<CanvasItem>("%已完成");
        if (completedNode != null) completedNode.Visible = completed && !waiting;

        var op = GetNodeOrNull<Control>("%操作");
        if (op != null) op.Visible = !completed;

        var icon = GetNodeOrNull<Sprite2D>("%图标");
        if (icon != null)
        {
            if (completed)
            {
                if (!_iconCaptured) { _iconOriginalVisible = icon.Visible; _iconCaptured = true; }
                icon.Visible = false;
            }
            else if (_iconCaptured)
            {
                icon.Visible = _iconOriginalVisible;
                _iconCaptured = false;
            }
        }

        if (waitNode != null)
        {
            var timeLabel = waitNode.GetNodeOrNull<Pack.TimeLabel>("时间");
            if (timeLabel != null)
            {
                if (waiting && remain is System.TimeSpan t3)
                {
                    if (_boundWaitQuest != quest)
                    {
                        timeLabel.SetRemaining((int)t3.TotalSeconds);
                        _boundWaitQuest = quest;
                    }
                }
                else
                {
                    if (timeLabel.IsRunning) timeLabel.Stop();
                    _boundWaitQuest = null;
                }
            }
        }

        var bg3 = GetNodeOrNull<Sprite2D>("%背景3");
        if (bg3 != null)
        {
            if (waiting)
            {
                if (!_bg3Captured) { _originalBg3Texture = bg3.Texture; _bg3Captured = true; }
                bg3.Texture = GetNode<Sprite2D>("%背景").Texture;
            }
            else if (_bg3Captured)
            {
                bg3.Texture = _originalBg3Texture;
                _bg3Captured = false;
            }
        }
    }

    public override void _EnterTree()
    {
        if (QuestModel != null)
            QuestModel.ProgressChanged += OnProgressChanged;
    }

    public override void _ExitTree()
    {
        if (QuestModel != null)
            QuestModel.ProgressChanged -= OnProgressChanged;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationPredelete && QuestModel != null)
        {
            if (instances.TryGetValue(QuestModel, out var n) && n == this)
                instances.Remove(QuestModel);
        }
    }

    private async void NodeQuestPressed(Quest quest)
    {
        if (!_complete)
        {
            var center = GetNode<Control>("Center");
            if (center.PivotOffset == Vector2.Zero)
                center.PivotOffset = center.Size / 2;

            Tween tween = CreateTween();
            tween.SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(center, "scale", new Vector2(0.92f, 0.92f), 0.12f);
            tween.SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(center, "scale", new Vector2(1f, 1f), 0.18f);
            await tween.ToTask();

            PlayerQuestSubScene.ShowQuest(quest, this);
            return;
        }

        await TryClaimQuest(quest);
    }

    private async Task TryClaimQuest(Quest quest)
    {
        if (_claiming) return;
        if (quest == null) return;
        if (!quest.IsCompleted) return;
        if (quest.HasClaimed) return;

        if (quest.State == QuestState.Accepted && quest.IsCompleted)
            QuestManager.CheckCompleted();

        if (quest.State != QuestState.Completed) return;

        var player = PlayerManager.HostPlayer;
        if (player == null) return;

        _claiming = true;
        try
        {
            if (!await quest.Claim(player)) return;
            RefreshWaitState(quest);
        }
        finally
        {
            _claiming = false;
        }
    }
}