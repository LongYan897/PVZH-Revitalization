using Rewards;
using Scene;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Controller;

internal static class RewardManager
{
    private static readonly Dictionary<Reward, RewardView> views = new();
    public static RewardView GetView(Reward reward)
    {
        if (views.TryGetValue(reward, out var v))
            return v;
        return null;
    }

    public static async Task CallingViews(params Reward[] rewards)
    {
        foreach (var reward in rewards)
            if (reward != null)
                views.Add(reward, RewardView.Create(reward));
        await RewardClaimSubMenu.BuildUp(rewards);
    }
}
