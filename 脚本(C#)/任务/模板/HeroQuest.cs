using Hero.Model;
using Quest.String;

namespace Quest;

public class HeroQuest : Quest
{
    protected override void OnMake(QuestString str)
    {
        Hero = HeroModel.Identity(QuestString.GetData(GetType().Name, "Hero").ToString());
    }
    public HeroModel Hero { get; private set; }
}
