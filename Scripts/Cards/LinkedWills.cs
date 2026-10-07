using System.Threading.Tasks;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Cards;

public class LinkedWills : LilyCard
{
    public LinkedWills() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        await PowerCmd.Apply<LinkedWillsPower>(
            choiceContext,
            creature,
            1m,
            creature,
            this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}
