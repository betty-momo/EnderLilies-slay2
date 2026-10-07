using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public class GuardianAwakening : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<GuardianAwakeningPower>(1m)
    };

    public GuardianAwakening() : base(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        await PowerCmd.Apply<GuardianAwakeningPower>(creature, base.DynamicVars["GuardianAwakeningPower"].IntValue, creature, this);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["GuardianAwakeningPower"].UpgradeValueBy(1m);
    }
}
