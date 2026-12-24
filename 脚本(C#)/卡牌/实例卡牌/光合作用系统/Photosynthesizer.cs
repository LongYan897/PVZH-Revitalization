using System.Threading.Tasks;
using Target;

namespace Card;

public class Photosynthesizer : CardModel
{
    public override TargetType TargetType => Target.TargetType.Lines;

    public override async Task Play(ITarget target)
    {
        await base.Play(target);
    }
}
