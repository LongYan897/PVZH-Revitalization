using System.Threading.Tasks;
using Battle;
using Battle.Entity;
using Play;

namespace Card;

public class AdmiralNavyBean : FighterCardModel
{
    public override async Task AnimationWhenPlayed(Road road)
    {
        await base.AnimationWhenPlayed(road);
    }
}
