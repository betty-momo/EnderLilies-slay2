using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;

namespace EnderLilies.Scripts.Cards;

public class BorrowedTechnique : LilyCard
{
    protected override IEnumerable<IHoverTip> RelatedCardHoverTips =>
        new[] { HoverTipFactory.FromKeyword(CardKeyword.Retain) };

    public BorrowedTechnique() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null)
        {
            return;
        }

        await PowerCmd.Apply<BorrowedTechniquePower>(creature, 1m, creature, this);
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
