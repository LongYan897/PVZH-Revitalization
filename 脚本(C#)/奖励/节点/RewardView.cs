using Controller;
using Godot;
using System.Threading.Tasks;

namespace Rewards;

[GlobalClass]
public partial class RewardView : Control
{
    public Reward Reward { get; private set; }

    public virtual void Setup(Reward reward) => Reward = reward;

    public virtual Task Rewarding(Reward reward) => Task.CompletedTask;

    public virtual Task PlayIntro(Reward reward) => Task.CompletedTask;

    public static RewardView Create(Reward reward)
    {
        var view = RewardViewFactory.Create(reward.Type);
        view.Setup(reward);
        view.Reward = reward;
        return view;
    }

    public static async Task GetTask(Reward reward)
    {
        var view = RewardManager.GetView(reward);
        if (view == null) return;
        await view.Rewarding(reward);
    }
}