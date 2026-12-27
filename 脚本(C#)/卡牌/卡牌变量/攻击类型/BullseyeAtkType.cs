using Battle;
using Card.Cmd;
using Pack;
using System.Threading.Tasks;

namespace Card;

public class BullseyeAtkType : AtkType
{
    public static (bool, AtkType) Parse(string str)
    {
        var name = str.Split(':')[0];
        var bol = name == "必中" || name == "Bullseye" || name == "TrueStrike";
        var atk = new BullseyeAtkType();
        return (bol, atk);
    }

    [IconText("ffffff")]
    public const string TrueStrike = "res://素材(C#)/文本图片/Icon_TrueStrike.png";

    public override string IconSkelPath => "res://数据资源/属性动画/攻击动画.tres";
    public override string IconPath => TrueStrike;
    public override string ExLabel => "=TrueStrike=_必中_";

    [URL]
    public static string 必中 => "不会为对手的格挡槽充能。";

    private Buff _buff;

    private static Task Target(Timing timing, CardModel card, params object[] objects)
    {
        if (card is not FighterCardModel attacker) return Task.CompletedTask;
        if (objects is not [AtkStack stack, ..]) return Task.CompletedTask;
        if (stack.Attacker != attacker) return Task.CompletedTask;

        if (timing == Timing.BeforeAttack)
        {
            stack.IgnoreShield = true;
        }

        return Task.CompletedTask;
    }

    public override Buff Buff => _buff ??= new CustomBuff([Timing.BeforeAttack], Target);
}
