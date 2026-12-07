using Godot;
using Play;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace Quest;

[GlobalClass]
public partial class QuestRefreshService : Node
{
    public static QuestRefreshService Instance { get; private set; }

    [Signal] public delegate void QuestRefreshedEventHandler(uint questId);

    private const string QuestsJsonPath = "res://数据(C#)/quests.json";
    private readonly List<string> _refreshingClassNames = new();

    private const double CheckInterval = 1.0;
    private double _timer;

    public override void _EnterTree()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
    }

    public void Init()
    {
        _refreshingClassNames.Clear();

        var root = JsonNode.Parse(FileAccess.GetFileAsString(QuestsJsonPath));
        if (root is not JsonObject obj) return;

        foreach (var kv in obj)
        {
            if (!kv.Key.EndsWith(".Type")) continue;
            var value = kv.Value?.GetValue<string>();
            if (value != "日常" && value != "普通") continue;

            var className = kv.Key[..kv.Key.LastIndexOf('.')];
            _refreshingClassNames.Add(className);
        }
    }

    public override void _Process(double delta)
    {
        _timer += delta;
        if (_timer < CheckInterval) return;
        _timer = 0;

        var asset = PlayerManager.HostPlayer?.Asset;
        if (asset == null) return;

        var now = DateTime.Now;

        foreach (var quest in asset.Quests.ToList())
        {
            if (quest.CompletedAt == null) continue;
            var interval = GetRefreshInterval(quest.Type);
            if (interval == null) continue;
            if (now - quest.CompletedAt.Value < interval.Value) continue;

            quest.Refresh();
            EmitSignal(SignalName.QuestRefreshed, quest.Id);
        }

        foreach (var className in _refreshingClassNames)
        {
            if (asset.Quests.Any(q => q.GetType().Name == className)) continue;

            var type = System.Reflection.Assembly.GetExecutingAssembly().GetTypes()
                .FirstOrDefault(t => t.Name == className);
            if (type == null) continue;

            Quest fresh;
            try { fresh = (Quest)Activator.CreateInstance(type); }
            catch { continue; }
            asset.GainQuest(fresh);
        }
    }

    public static TimeSpan? GetRefreshInterval(QuestType type) => type switch
    {
        QuestType.Daily => TimeSpan.FromHours(24),
        QuestType.Normal => TimeSpan.FromHours(1),
        _ => null,
    };

    public static TimeSpan? GetRemaining(Quest quest)
    {
        if (quest == null || quest.CompletedAt == null) return null;
        var interval = GetRefreshInterval(quest.Type);
        if (interval == null) return null;
        var remain = interval.Value - (DateTime.Now - quest.CompletedAt.Value);
        return remain < TimeSpan.Zero ? TimeSpan.Zero : remain;
    }
}