using Card;
using Godot;
using Hero.Model;
using Play;
using Scene;
using System;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Rewards;

/// <summary>
/// 奖励类型
/// </summary>
public enum RewardType
{
    /// <summary>
    /// 宝石
    /// </summary>
    Diamond,

    /// <summary>
    /// 火花
    /// </summary>
    Spark,

    /// <summary>
    /// 票券
    /// </summary>
    Ticket,

    /// <summary>
    /// 卡牌
    /// </summary>
    Card,

    /// <summary>
    /// 英雄
    /// </summary>
    Hero,

    /// <summary>
    /// 任务
    /// </summary>
    Quest,

    /// <summary>
    /// 卡包
    /// </summary>
    Pack,
}

/// <summary>
/// 奖励
/// </summary>
public class Reward
{
    /// <summary>
    /// 奖励类型
    /// </summary>
    public RewardType Type { get; private init; }

    /// <summary>
    /// 数量
    /// </summary>
    public int Amount { get; private init; } = 1;

    /// <summary>
    /// 卡牌标题
    /// </summary>
    public string CardTitle { get; private init; }

    /// <summary>
    /// 英雄标题
    /// </summary>
    public string HeroTitle { get; private init; }

    /// <summary>
    /// 任务标题
    /// </summary>
    public string QuestTitle { get; private init; }

    /// <summary>
    /// 卡包标题
    /// </summary>
    public string PackTitle { get; private init; }

    /// <summary>
    /// 创建宝石奖励
    /// </summary>
    /// <param name="amount">宝石数量</param>
    /// <returns>奖励</returns>
    public static Reward Diamond(int amount)
        => new() { Type = RewardType.Diamond, Amount = amount };

    /// <summary>
    /// 创建火花奖励
    /// </summary>
    /// <param name="amount">火花数量</param>
    /// <returns>奖励</returns>
    public static Reward Spark(int amount)
        => new() { Type = RewardType.Spark, Amount = amount };

    /// <summary>
    /// 创建票券奖励
    /// </summary>
    /// <param name="amount">票券数量</param>
    /// <returns>奖励</returns>
    public static Reward Ticket(int amount)
        => new() { Type = RewardType.Ticket, Amount = amount };

    /// <summary>
    /// 创建卡牌奖励
    /// </summary>
    /// <param name="title">卡牌名称</param>
    /// <param name="amount">张数</param>
    /// <returns>奖励</returns>
    public static Reward Card(string title, int amount = 1)
        => new() { Type = RewardType.Card, CardTitle = title, Amount = amount };

    /// <summary>
    /// 创建英雄奖励
    /// </summary>
    /// <param name="title">英雄名称</param>
    /// <returns>奖励</returns>
    public static Reward Hero(string title)
        => new() { Type = RewardType.Hero, HeroTitle = title };

    /// <summary>
    /// 创建任务奖励
    /// </summary>
    /// <param name="title">任务类名</param>
    /// <returns>奖励</returns>
    public static Reward Quest(string title)
        => new() { Type = RewardType.Quest, QuestTitle = title };

    /// <summary>
    /// 创建卡包奖励
    /// </summary>
    /// <param name="title">卡包名称</param>
    /// <returns>奖励</returns>
    public static Reward Pack(string title)
        => new() { Type = RewardType.Pack, PackTitle = title };

    /// <summary>
    /// 应用到玩家资产
    /// </summary>
    /// <param name="asset">目标资产</param>
    public async Task ApplyTo(PlayerAsset asset)
    {
        if (asset == null) return;
        await RewardView.GetTask(this);
        switch (Type)
        {
            case RewardType.Diamond:
                asset.GainDiamond(Amount);
                break;
            case RewardType.Spark:
                asset.GainSpark(Amount);
                break;
            case RewardType.Ticket:
                asset.GainTicket(Amount);
                break;
            case RewardType.Card:
                ApplyCard(asset);
                break;
            case RewardType.Hero:
                ApplyHero(asset);
                break;
            case RewardType.Quest:
                ApplyQuest(asset);
                break;
            case RewardType.Pack:
                ApplyPack(asset);
                break;
        }
    }

    /// <summary>
    /// 应用卡牌奖励
    /// </summary>
    /// <param name="asset">目标资产</param>
    private void ApplyCard(PlayerAsset asset)
    {
        if (string.IsNullOrEmpty(CardTitle)) return;
        var template = CardModel.GetTemplate(CardTitle);
        if (template == null) return;
        for (int i = 0; i < Amount; i++)
            asset.AddCard(template.Clone());
    }

    /// <summary>
    /// 应用英雄奖励
    /// </summary>
    /// <param name="asset">目标资产</param>
    private void ApplyHero(PlayerAsset asset)
    {
        if (string.IsNullOrEmpty(HeroTitle)) return;
        var hero = HeroModel.Identity(HeroTitle);
        if (hero == null) return;
        asset.UnlockHero(hero);
    }

    /// <summary>
    /// 应用任务奖励
    /// </summary>
    /// <param name="asset">目标资产</param>
    private void ApplyQuest(PlayerAsset asset)
    {
        if (string.IsNullOrEmpty(QuestTitle)) return;
        var type = System.Reflection.Assembly.GetExecutingAssembly().GetTypes()
            .FirstOrDefault(t => t.IsSubclassOf(typeof(Quest.Quest)) && !t.IsAbstract
                && (t.FullName == QuestTitle || t.Name == QuestTitle));
        if (type == null) return;
        if (Activator.CreateInstance(type) is not Quest.Quest quest) return;
        asset.GainQuest(quest);
    }

    /// <summary>
    /// 应用卡包奖励：现开，弹出开包界面
    /// </summary>
    /// <param name="asset">目标资产</param>
    private void ApplyPack(PlayerAsset asset)
    {
        if (string.IsNullOrEmpty(PackTitle)) return;

        var root = JsonNode.Parse(FileAccess.GetFileAsString("res://数据(C#)/cardPack.json"));
        if (root?[PackTitle] is not JsonObject packData) return;

        string packTexture = packData["PackOpenTexture"]?.GetValue<string>();

        int pullCount = 1;
        if (packData["Options"] is JsonArray options && options.Count > 0
            && options[0] is JsonObject firstOption)
        {
            pullCount = firstOption["PullCount"]?.GetValue<int>() ?? 1;
        }

        PlayerQuestSubScene.OpenPackReward(PackTitle, pullCount, packTexture);
    }
}