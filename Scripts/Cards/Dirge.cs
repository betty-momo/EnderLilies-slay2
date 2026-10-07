using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace EnderLilies.Scripts.Cards;

public class Dirge : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<DirgePower>(1m),
        new PowerVar<WeakPower>(0m)
    };

    public Dirge() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        await PowerCmd.Apply<DirgePower>(
            choiceContext,
            creature,
            base.DynamicVars["DirgePower"].BaseValue,
            creature,
            this);

        if (base.DynamicVars.Weak.BaseValue > 0m && base.CombatState != null)
        {
            await PowerCmd.Apply<WeakPower>(
                choiceContext,
                base.CombatState.HittableEnemies,
                base.DynamicVars.Weak.BaseValue,
                creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Weak.UpgradeValueBy(1m);
    }
}
