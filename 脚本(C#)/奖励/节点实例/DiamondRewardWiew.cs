using Godot;
using Pack;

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

    public override void Setup(Reward reward)
    {
        var rect = new TextureRect() { Texture = Diamond(reward.Amount),ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,Size = new(100,100),StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Position = new(-50f,-50f) };
        AddChild(rect);
        var dotLabel = new DotLabel() { Amount = reward.Amount , Size = new(100,100), Position = new(-50,-50) };
        dotLabel.AddThemeColorOverride("font_shadow_color", new("000000"));
        dotLabel.AddThemeConstantOverride("shadow_offset_x",2);
        dotLabel.AddThemeConstantOverride("shadow_offset_y", 2);
        dotLabel.AddThemeFontSizeOverride("font_size",36);
        AddChild(dotLabel);
    }
}
