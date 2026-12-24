using Battle;
using Card;
using Play;

namespace Quest;

public class HeroDamageQuest : Quest
{
    public HeroDamageQuest() : base(new QuestCondition()
    {
        Timings = [Timing.OnDamaged],
        Title = "对英雄造成=Health=。",
        Advance = (timing, card, args) =>
        {
            if (timing == Timing.OnDamaged)
            {
                if (args[0] is AtkStack stack)
                {
                    return stack.TargetsHero(PlayerManager.GuestPlayer);
                }
            }
            return false;
        },
        AmountFrom = (args) =>
        {
            if (args[0] is AtkStack stack)
            {
                return stack.FinalDamage;
            }
            return 0;
        },
        Target = 100
    })
    { }
}
