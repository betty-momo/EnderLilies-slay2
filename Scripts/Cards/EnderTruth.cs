using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public class EnderTruth : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<EnderTruthPower>(1m),
        new PowerVar<FilthPower>(3m)
    };

    public EnderTruth() : base(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        await PowerCmd.Apply<EnderTruthPower>(creature, base.DynamicVars["EnderTruthPower"].IntValue, creature, this);
        await LilyCombatMechanics.ApplyFilth(creature, base.DynamicVars["FilthPower"].IntValue, creature, this, choiceContext);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["FilthPower"].UpgradeValueBy(-2m);
    }
}
