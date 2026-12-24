using System.Threading.Tasks;
using Target;

namespace Card;

public class BerryBlast : CardModel
{
    public override TargetType TargetType => Target.TargetType.Fighters | Target.TargetType.Hero;

    public override async Task Play(ITarget target)
    {
        await base.Play(target);
    }
}
