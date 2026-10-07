using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public class SoulEvocation : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<SoulEvocationPower>(1m)
    };

    public SoulEvocation() : base(0, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int magic = base.DynamicVars["SoulEvocationPower"].IntValue;
        if (magic <= 0) return;

        var creature = base.Owner.Creature;
        await PowerCmd.Apply<SoulEvocationPower>(creature, magic, creature, this);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["SoulEvocationPower"].UpgradeValueBy(1m);
    }
}
