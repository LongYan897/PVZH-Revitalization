using Godot;
using Pack;
using System.Threading.Tasks;

namespace Card.Scientist;

public class CardboardBoat : FighterCardModel
{
    public override bool IsFusion => true;
    public override bool CanFusion(FighterCardModel cardModel, out Texture2D fuseIcon)
    {
        fuseIcon = ("res://场景/僵尸卡组/纸板机器船/CardBoardFusion.png").Load<Texture2D>();
        return true;
    }
    public override async Task Fuse(FighterCardModel fighter)
    {
        fighter.CardTag |= CardTag.Amphibious;
        await fighter.GainHp(GetSignInt("Health"), Variable.VariableReason.Zombie | Variable.VariableReason.Diff);
    }
}
