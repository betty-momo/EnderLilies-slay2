using System;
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

public class FinalJudgment : LilyCard
{
    public override bool HasSpiritTag => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(20m, ValueProp.Move),
        new DynamicVar("FilthStep", 10m),
        new DynamicVar("MaxHits", 5m)
    };

    public FinalJudgment() : base(3, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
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
        int hits = filth > 0
            ? Math.Min(base.DynamicVars["MaxHits"].IntValue, 1 + filth / base.DynamicVars["FilthStep"].IntValue)
            : 1;

        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(5m);
    }
}
