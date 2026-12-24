using Pack;

namespace Card;

public class NormalAtkType : AtkType
{
    /// <summary>
    /// 把 cards.json 里 AtkType 字段的一段文本解析成攻击类型。<br/>
    /// AtkType.Init() 会反射找出所有带 static Parse(string) 的 AtkType 子类，
    /// 再把文本按英文逗号拆成若干段（例如 "追踪,双重打击:1"），逐段交给这些解析器尝试。<br/>
    /// str 的格式是 "类型名" 或 "类型名:数值"（这里只取冒号前的类型名）。<br/>
    /// 返回 (true, 实例) 表示本类认得这段文本；返回 (false, _) 表示不归本类管，交给下一个解析器。
    /// 所有解析器都返回 false 时 AtkType.Parser 会返回 null，此时 FighterCardModel 会退回使用 NormalAtkType。<br/>
    /// 本类只认 "普通" 和 "Normal"（大小写敏感），例如 "普通:1" 也算普通。
    /// </summary>
    public static (bool, AtkType) Parse(string str)
    {
        var bol = str.Split(":")[0] == "普通" || str.Split(":")[0] == "Normal";
        var atk = new NormalAtkType();
        return (bol, atk);
    }

    [IconText("ffffff", "338000", 3)]
    public const string Strength = "res://素材(C#)/文本图片/attack.png";
    public override string IconSkelPath => "res://数据资源/属性动画/攻击动画.tres";
    public override string IconPath => "res://素材(C#)/卡牌属性/attack.png";
    public override string ExLabel => "";
    public override Buff Buff => null;
}
