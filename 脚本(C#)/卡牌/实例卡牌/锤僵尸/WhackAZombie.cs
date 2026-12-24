using System.Threading.Tasks;
using Target;

namespace Card;

public class WhackAZombie : CardModel
{
    public override TargetType TargetType => Target.TargetType.Fighters;

    public override async Task Play(ITarget target)
    {
        await base.Play(target);
    }
}
