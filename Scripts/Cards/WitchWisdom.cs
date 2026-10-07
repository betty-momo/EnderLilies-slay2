using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Commands;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public class WitchWisdom : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new CardsVar(1),
        new DynamicVar("Draw", 2m)
    };

    public WitchWisdom() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int scryAmount = base.DynamicVars.Cards.IntValue;
        await ScryCmd.Scry(choiceContext, base.Owner, scryAmount);
        int drawAmount = base.DynamicVars["Draw"].IntValue;
        if (drawAmount > 0)
        {
            await CardPileCmd.Draw(choiceContext, drawAmount, base.Owner);
        }
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
