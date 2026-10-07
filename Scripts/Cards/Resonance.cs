using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public class Resonance : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Cards", 1m),
        new DynamicVar("CostReduction", 1m)
    };

    public Resonance() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = base.Owner;
        if (player == null) return;

        var drawn = await CardPileCmd.Draw(choiceContext, base.DynamicVars["Cards"].IntValue, player);
        var card = drawn.FirstOrDefault();
        if (card is not LilyCard { HasSpiritTag: true }) return;

        LilyCombatMechanics.RegisterTemporaryCostReduction(card, base.DynamicVars["CostReduction"].IntValue);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["CostReduction"].UpgradeValueBy(1m);
    }
}
