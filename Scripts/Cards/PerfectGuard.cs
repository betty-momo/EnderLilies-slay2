using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public class PerfectGuard : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new MaxHpVar(5m)
    };

    public PerfectGuard() : base(0, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        int maxHpGain = base.DynamicVars.MaxHp.IntValue;
        int currentMaxHpGain = creature.GetPower<PerfectGuardPower>()?.Amount ?? 0;
        int amountToApply = maxHpGain - currentMaxHpGain;
        if (amountToApply <= 0) return;

        await PowerCmd.Apply<PerfectGuardPower>(
            choiceContext,
            creature,
            amountToApply,
            creature,
            this);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.MaxHp.UpgradeValueBy(5m);
    }
}
