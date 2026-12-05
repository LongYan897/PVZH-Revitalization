using Godot;

namespace Rewards;

[GlobalClass]
public partial class RewardView : Control
{
    public Reward Reward { get; private set; }

    public virtual void Setup(Reward reward) => Reward = reward;

    public virtual Tween PlayIntro() => CreateTween();

    public static RewardView Create(Reward reward)
    {
        var view = RewardViewFactory.Create(reward.Type);
        view.Setup(reward);
        return view;
    }
}