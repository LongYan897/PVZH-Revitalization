using Controller;
using Godot;
using Pack;
using System.Threading.Tasks;

namespace Rewards;

public partial class DiamondRewardView : RewardView
{
    private static Texture2D Diamond(int amount)
    {
        return (amount >= 1000 ? "res://素材/ui/段位/Store_gem_6.png" :
            (amount >= 750 ? "res://素材/ui/段位/Store_gem_5.png" :
            (amount >= 250 ? "res://素材/ui/段位/Store_gem_4.png" :
            (amount >= 100 ? "res://素材/ui/段位/Store_gem_3.png" :
            (amount >= 50 ? "res://素材/ui/段位/Store_gem_2.png" : "res://素材/ui/段位/Store_gem_1.png"))))).Load<Texture2D>();
    }
    public override async Task PlayIntro(Reward reward)
    {
        Scale = new();
        var lab = GetNode<DotLabel>("文本");
        lab.Modulate = new Color(1, 1, 1, 0);
        Tween tween = CreateTween();
        tween.TweenProperty(this, "scale", new Vector2(1, 1), 0.2f).SetEase(Tween.EaseType.OutIn);
        tween.TweenProperty(this, "scale", new Vector2(1.1f, 1.1f), 0.1f).SetEase(Tween.EaseType.In);
        tween.TweenProperty(this, "scale", new Vector2(1f, 1f), 0.3f).SetEase(Tween.EaseType.Out);
        await tween.ToTask();
        Tween tween1 = CreateTween();
        tween1.TweenProperty(lab, "modulate", new Color(1, 1, 1, 1), 0.2f).SetEase(Tween.EaseType.OutIn);
        await tween1.ToTask();
    }
    public override async Task Rewarding(Reward reward)
    {
        var rect = new TextureRect() { Texture = Diamond(reward.Amount), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = new(100, 100), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Position = new(-50f, -50f) };
        AddChild(rect);
        Tween tween = CreateTween();
        tween.TweenProperty(rect, Node2D.PropertyName.GlobalPosition.ToString(), Main.GetGlobal<TextureRect>("%钻石/钻石"), 0.2f);
        tween.TweenProperty(rect, "modulate", new Color(1, 1, 1, 0), 0.1f);
        await tween.ToTask();
    }
    public override void Setup(Reward reward)
    {
        var rect = new TextureRect() { Texture = Diamond(reward.Amount), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = new(100, 100), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Position = new(-50f, -50f) };
        AddChild(rect);
        var dotLabel = new DotLabel() { Name = "文本", Amount = reward.Amount, Size = new(100, 100), Position = new(-50, -50) };
        dotLabel.AddThemeColorOverride("font_shadow_color", new("000000"));
        dotLabel.AddThemeConstantOverride("shadow_offset_x", 2);
        dotLabel.AddThemeConstantOverride("shadow_offset_y", 2);
        dotLabel.AddThemeFontSizeOverride("font_size", 36);
        AddChild(dotLabel);
    }
}
