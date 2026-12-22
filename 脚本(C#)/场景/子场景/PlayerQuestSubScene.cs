using Card;
using Controller;
using Controller.WavPlay;
using Godot;
using Pack;
using Play;
using Quest;
using Rewards;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Scene;

[GlobalClass]
public partial class PlayerQuestSubScene : SubMenuScene
{
    private static PlayerQuestSubScene Instance;

    private enum QuestTab { All, Hero, Event, Special }

    private static readonly Dictionary<QuestTab, string> TabTitles = new()
    {
        { QuestTab.All, "任务" },
        { QuestTab.Hero, "英雄任务" },
        { QuestTab.Event, "活动任务" },
        { QuestTab.Special, "特殊任务" },
    };

    private const string CurrentPagePath = "%当前任务";
    private const string PagePath1 = "%任务页";
    private const string PagePath2 = "%任务页2";
    private const string PagePath3 = "%任务页3";

    private const float ConditionBarWidth = 425.889f;

    private QuestTab _currentTab = QuestTab.All;
    private readonly Dictionary<string, QuestTab> _pageTypes = new();
    private readonly Dictionary<Quest.Quest, NodeQuest> _unacceptedNodes = new();

    private static Quest.Quest _shownQuest;

    private static bool IsWaiting(Quest.Quest quest) =>
        quest.State != QuestState.Pending;

    public override async Task _Load()
    {
        Instance = this;
        var board = Instance.GetNodeOrNull<Node2D>("%任务板");
        if (board != null) board.Visible = false;
        if (QuestRefreshService.Instance != null)
            QuestRefreshService.Instance.QuestRefreshed += OnQuestRefreshed;
        await BuildUp();
    }

    public override void _ExitTree()
    {
        if (QuestRefreshService.Instance != null)
            QuestRefreshService.Instance.QuestRefreshed -= OnQuestRefreshed;
        if (_shownQuest != null)
            _shownQuest.ProgressChanged -= OnShownProgressChanged;
        _shownQuest = null;
        if (Instance == this) Instance = null;
    }

    private Task BuildUp()
    {
        GetNode<Label>($"{CurrentPagePath}/Label").Text = TabTitles[QuestTab.All];
        _currentTab = QuestTab.All;

        InitPage(PagePath1, QuestTab.Hero);
        InitPage(PagePath2, QuestTab.Event);
        InitPage(PagePath3, QuestTab.Special);

        foreach (var q in PlayerManager.HostPlayer.Asset.Quests.Where(q => q.State != QuestState.Pending))
            GetNode<Container>("%已接取任务").AddChild(NodeQuest.Create(q, true));

        foreach (var q in PlayerManager.HostPlayer.Asset.Quests.Where(q => q.State == QuestState.Pending).OrderBy(q => q.Rank))
        {
            var node = NodeQuest.Create(q, false);
            GetNode<Container>("%未接取任务").AddChild(node);
            _unacceptedNodes[q] = node;
        }

        RefreshUnaccepted(_currentTab);
        UpdateTabStates();
        return Task.CompletedTask;
    }

    private void OnQuestRefreshed(uint questId)
    {
        if (!IsInsideTree()) return;

        var asset = PlayerManager.HostPlayer?.Asset;
        if (asset == null) return;

        var quest = asset.Quests.FirstOrDefault(q => q.Id == questId);
        if (quest == null) return;

        var accepted = GetNode<Container>("%已接取任务");
        var unaccepted = GetNode<Container>("%未接取任务");

        var node = accepted.GetChildren()
            .OfType<NodeQuest>()
            .FirstOrDefault(n => n.QuestModel != null && n.QuestModel.Id == questId);
        if (node == null) return;

        node.Reparent(unaccepted);
        _unacceptedNodes[quest] = node;
        SortUnaccepted();
        RefreshUnaccepted(_currentTab);
        UpdateTabStates();
    }

    private void InitPage(string path, QuestTab tab)
    {
        _pageTypes[path] = tab;
        GetNode<Label>($"{path}/Label").Text = TabTitles[tab];
        var btn = GetNode<Button>($"{path}/Button");
        btn.Pressed += () => OnTabClicked(path);
    }

    private void OnTabClicked(string path)
    {
        if (!_pageTypes.TryGetValue(path, out var pageTab)) return;
        if (!HasTasks(pageTab)) return;

        var current = GetNode<Sprite2D>(CurrentPagePath);
        var page = GetNode<Control>(path);

        var curLabel = current.GetNode<Label>("Label");
        var pageLabel = page.GetNode<Label>("Label");
        (curLabel.Text, pageLabel.Text) = (pageLabel.Text, curLabel.Text);

        var curIcon = current.GetNode<Sprite2D>("图标");
        var pageBg = page.GetNode<Sprite2D>("背景");
        var pageBgShad = page.GetNode<Sprite2D>("阴影");
        (current.Texture, pageBg.Texture) = (pageBg.Texture, current.Texture);
        (curIcon.Texture, pageBgShad.Texture) = (pageBgShad.Texture, curIcon.Texture);

        _pageTypes[path] = _currentTab;
        _currentTab = pageTab;

        RefreshUnaccepted(_currentTab);
        UpdateTabStates();
    }

    private void RefreshUnaccepted(QuestTab tab)
    {
        foreach (var kv in _unacceptedNodes)
            kv.Value.Visible = MatchType(kv.Key, tab);
    }

    private void UpdateTabStates()
    {
        foreach (var kv in _pageTypes)
        {
            var page = GetNode<Control>(kv.Key);
            var btn = page.GetNode<Button>("Button");
            bool has = HasTasks(kv.Value);
            btn.Disabled = !has;
            page.Modulate = has ? new Color(1, 1, 1, 1) : new Color(0.5f, 0.5f, 0.5f, 1);
        }
    }

    private static bool HasTasks(QuestTab tab)
    {
        if (tab == QuestTab.All) return true;
        return PlayerManager.HostPlayer.Asset.Quests.Any(q => MatchType(q, tab));
    }

    private static bool MatchType(Quest.Quest q, QuestTab tab) => tab switch
    {
        QuestTab.All => true,
        QuestTab.Hero => q.Type == QuestType.Hero,
        QuestTab.Event => q.Type == QuestType.Event,
        QuestTab.Special => q.Type == QuestType.Special,
        _ => false,
    };

    private void SortUnaccepted()
    {
        var container = GetNode<Container>("%未接取任务");
        var ordered = container.GetChildren()
            .OfType<NodeQuest>()
            .OrderBy(n => _unacceptedNodes.First(kv => kv.Value == n).Key.Rank)
            .ToList();

        foreach (var n in ordered) container.RemoveChild(n);
        foreach (var n in ordered) container.AddChild(n);
    }

    public static void ShowQuest(Quest.Quest quest, NodeQuest node)
    {
        if (_shownQuest != null)
            _shownQuest.ProgressChanged -= OnShownProgressChanged;

        _shownQuest = quest;
        RenderDetail(quest, node);
        ShowBoard();

        if (_shownQuest != null)
            _shownQuest.ProgressChanged += OnShownProgressChanged;
    }

    private static void ShowBoard()
    {
        var board = Instance.GetNodeOrNull<Node2D>("%任务板");
        if (board == null || board.Visible) return;

        board.Visible = true;
        Vector2 restPos = board.Position;
        float targetAlpha = board.Modulate.A;

        board.Modulate = new Color(board.Modulate, 0f);
        board.Position = restPos + new Vector2(500f, 0f);

        var tween = Instance.CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(board, "position", restPos, 0.35f)
             .SetTrans(Tween.TransitionType.Quad)
             .SetEase(Tween.EaseType.Out);
        tween.TweenProperty(board, "modulate:a", targetAlpha, 0.25f)
             .SetTrans(Tween.TransitionType.Quad)
             .SetEase(Tween.EaseType.Out);
    }

    private static void OnShownProgressChanged(Quest.Quest quest, float progress)
    {
        if (Instance == null || !Instance.IsInsideTree()) return;
        var node = NodeQuest.GetNode(quest);
        if (node == null) return;
        RenderDetail(quest, node);
    }

    private static void RenderDetail(Quest.Quest quest, NodeQuest node)
    {
        Instance.GetNode<Label>("%标题").Text = quest.Title;
        Instance.GetNode<Sprite2D>("%背景板").Texture = quest.Board();
        var flavorLabel = Instance.GetNode<SpecLabel>("%副描述");
        flavorLabel.RawText = quest.Flavor;
        ApplyFlavorFontSize(flavorLabel, quest.Flavor);
        Instance.GetNode<Sprite2D>("%星星").Texture = quest.Star();

        Instance.GetNode<Sprite2D>("%图标").Texture =
            node.GetNode<Sprite2D>("%图标").Texture;
        Instance.GetNode<TextureRect>("%主图标").Texture =
            node.GetNode<TextureRect>("%主图标").Texture;

        var panels = new[] { "%任务1", "%任务2", "%任务3" };
        for (int i = 0; i < panels.Length; i++)
        {
            var panel = Instance.GetNode<Control>(panels[i]);
            if (i < quest.Conditions.Count)
            {
                panel.Visible = true;
                var c = quest.Conditions[i];

                panel.GetNode<SpecLabel>("单行").RawText = c.Title;
                panel.GetNode<Label>("Label").Text = $"{c.Current}/{c.Target}";
                panel.GetNode<Sprite2D>("标签").Texture = quest.Anchor(i);

                float w = c.Progress * ConditionBarWidth;
                var bar = panel.GetNode<Control>("进度/进度条");
                bar.Size = new Vector2(w, bar.Size.Y);
                var shadow = panel.GetNode<Control>("进度/进度条阴影");
                shadow.Size = new Vector2(w, shadow.Size.Y);
            }
            else
            {
                panel.Visible = false;
            }
        }

        var rewardSlots = new[] { "%奖励1", "%奖励2", "%奖励3" };
        var rewards = quest.Rewards;
        for (int i = 0; i < rewardSlots.Length; i++)
        {
            var slot = Instance.GetNode<Node2D>(rewardSlots[i]);

            foreach (var child in slot.GetChildren())
            {
                slot.RemoveChild(child);
                child.QueueFree();
            }

            if (i < rewards.Count)
            {
                var view = RewardView.Create(rewards[i]);
                if (view != null)
                {
                    slot.Visible = true;
                    slot.AddChild(view);
                    continue;
                }
            }

            slot.Visible = false;
        }
    }

    private const int FlavorBaseFontSize = 34;
    private const int FlavorBaseChars = 31;
    private const int FlavorShrinkPerChar = 2;
    private const int FlavorMinFontSize = 10;

    private static readonly string[] RichTextFontSizeKeys =
    {
        "normal_font_size",
        "bold_font_size",
        "italics_font_size",
        "bold_italics_font_size",
        "mono_font_size",
    };

    private static void ApplyFlavorFontSize(SpecLabel label, string text)
    {
        int length = string.IsNullOrEmpty(text) ? 0 : label.GetParsedText().Length;
        int size = FlavorBaseFontSize;
        if (length > FlavorBaseChars)
        {
            int overflow = length - FlavorBaseChars;
            size = Mathf.Max(FlavorMinFontSize, FlavorBaseFontSize - overflow * FlavorShrinkPerChar);
        }
        foreach (var key in RichTextFontSizeKeys)
            label.AddThemeFontSizeOverride(key, size);
    }

    public static async Task GetQuest(Quest.Quest quest)
    {
        if (Instance == null || !Instance.IsInsideTree()) return;

        var node = NodeQuest.GetNode(quest);
        if (node == null) return;

        bool wasAccepted = quest.IsAccepted;
        Container toContainer;
        Vector2 targetScale;
        Vector2 startScale;

        if (wasAccepted)
        {
            quest.Cancel();
            toContainer = Instance.GetNode<Container>("%未接取任务");
            targetScale = new Vector2(0.65f, 0.65f);
            startScale = new Vector2(0.6f, 0.6f);
            var SFX = WavPlayer.Play<CustomWav>("res://素材(C#)/音效/界面·Agegatescreen·Changeageicon·Basedown.mp3");
        }
        else
        {
            if (!quest.Accept()) return;
            toContainer = Instance.GetNode<Container>("%已接取任务");
            targetScale = new Vector2(0.6f, 0.6f);
            startScale = new Vector2(0.65f, 0.65f);
            var SFX = WavPlayer.Play<CustomWav>("res://素材(C#)/音效/界面·Agegatescreen·按钮·点击.mp3");
        }

        Vector2 startCenterGlobal = node.GetGlobalRect().GetCenter();

        var placeholder = new Control { CustomMinimumSize = node.Size };
        toContainer.AddChild(placeholder);

        await Instance.ToSignal(Instance.GetTree(), SceneTree.SignalName.ProcessFrame);

        Vector2 targetCenter = Instance.ToLocal(placeholder.GetGlobalRect().GetCenter());
        var pivot = new Control
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = Instance.ToLocal(startCenterGlobal),
            Scale = startScale,
        };
        Instance.AddChild(pivot);
        node.Reparent(pivot);
        node.PivotOffset = Vector2.Zero;
        node.Scale = Vector2.One;
        node.Position = -node.Size / 2f;

        Tween tween = Instance.CreateTween();
        Tween tween1 = Instance.CreateTween();
        Tween tween2 = Instance.CreateTween();
        tween.Parallel().TweenProperty(pivot, "position", targetCenter, 1f)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Cubic);
        tween1.TweenProperty(pivot, "scale", new Vector2(targetScale.X * 1.0f, targetScale.Y * 0.7f), 0.3f)
            .SetEase(Tween.EaseType.InOut)
            .SetTrans(Tween.TransitionType.Quad);
        tween1.TweenProperty(pivot, "scale", targetScale, 0.3f)
            .SetEase(Tween.EaseType.InOut)
            .SetTrans(Tween.TransitionType.Quad);
        tween2.Parallel().TweenProperty(node, "modulate", new Color(1, 1, 1) * 3f, 0.3f)
            .SetEase(Tween.EaseType.InOut)
            .SetTrans(Tween.TransitionType.Quad);
        tween2.TweenProperty(node, "modulate", new Color(1, 1, 1) * 1f, 0.3f)
            .SetEase(Tween.EaseType.InOut)
            .SetTrans(Tween.TransitionType.Quad);
        await tween.ToTask();

        placeholder.QueueFree();
        node.Reparent(toContainer);
        node.PivotOffset = Vector2.Zero;
        node.Position = Vector2.Zero;
        node.Scale = Vector2.One;
        pivot.QueueFree();

        if (wasAccepted)
        {
            Instance._unacceptedNodes[quest] = node;
            node.Visible = MatchType(quest, Instance._currentTab);
            Instance.SortUnaccepted();
        }
        else
        {
            Instance._unacceptedNodes.Remove(quest);
        }

        Instance.UpdateTabStates();
    }

    public static void OpenPackReward(string packName, int pullCount, string packTexture)
    {
        if (Instance == null || !Instance.IsInsideTree()) return;
        OptionSlot.OpenMenu.Payload = new OpenPackPayload(packName, pullCount, packTexture);
        SceneManager.JumpToSub(OptionSlot.OpenMenu);
    }
}