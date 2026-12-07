using System;
using System.Collections.Generic;

namespace Rewards;

public static class RewardViewFactory
{
    private static readonly Dictionary<RewardType, Func<RewardView>> _map = new()
    {
        [RewardType.Diamond] = () => new DiamondRewardView(),
        [RewardType.Spark] = () => new SparkRewardView(),
        [RewardType.Ticket] = () => new TicketRewardView(),
        [RewardType.Card] = () => new CardRewardView(),
        [RewardType.Hero] = () => new HeroRewardView(),
        [RewardType.Quest] = () => new QuestRewardView(),
        [RewardType.Pack] = () => new PackRewardView(),
    };

    public static void Register(RewardType type, Func<RewardView> factory)
        => _map[type] = factory;

    public static RewardView Create(RewardType type)
        => _map.TryGetValue(type, out var f) ? f() : new FallbackRewardView();
}