using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class AbyssalTouch : LilyCard
{
    public override bool HasSpiritTag => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(6m, ValueProp.Move),
        new DynamicVar("BonusDamage", 1m),
        new DynamicVar("FilthStep", 5m)
    };

    public AbyssalTouch() : base(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override bool ShouldGlowGoldInternal =>
        base.CombatState?.HittableEnemies.Any(e =>
            e != null
            && e.IsAlive
            && (e.GetPower<FilthPower>()?.Amount ?? 0) >= base.DynamicVars["FilthStep"].IntValue) ?? false;

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;

        int filth = cardPlay.Target.GetPower<FilthPower>()?.Amount ?? 0;
        int tiers = filth / base.DynamicVars["FilthStep"].IntValue;
        decimal damage = base.DynamicVars.Damage.BaseValue + tiers * base.DynamicVars["BonusDamage"].BaseValue;

        await DamageCmd.Attack(damage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
