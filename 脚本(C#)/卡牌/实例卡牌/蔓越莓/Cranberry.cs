using Battle;
using System.Threading.Tasks;

namespace Card;

public class Cranberry : FighterCardModel
{
    public override async Task AnimationWhenPlayed(Road road)
    {
        await base.AnimationWhenPlayed(road);
    }
}
