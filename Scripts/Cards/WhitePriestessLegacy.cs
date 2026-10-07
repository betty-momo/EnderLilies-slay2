using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public class WhitePriestessLegacy : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Threshold", WhitePriestessLegacyPower.FilthThreshold),
        new PowerVar<WhitePriestessLegacyPower>(1m)
    };

    public WhitePriestessLegacy() : base(1, CardType.Power, CardRarity.Ancient, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        await PowerCmd.Apply<WhitePriestessLegacyPower>(
            creature,
            base.DynamicVars["WhitePriestessLegacyPower"].IntValue,
            creature,
            this);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["WhitePriestessLegacyPower"].UpgradeValueBy(1m);
    }
}
