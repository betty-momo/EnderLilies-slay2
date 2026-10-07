using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class ExecutionEcho : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(14m, ValueProp.Move)
    };

    public ExecutionEcho() : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;
        if (base.CombatState == null) return;

        await using AttackContext context = await AttackCommand.CreateContextAsync(base.CombatState, choiceContext, cardPlay);

        LilyAnimationHelper.StartCardAttackAnimation(this);
        var results = (await CreatureCmd.Damage(
            choiceContext,
            cardPlay.Target,
            base.DynamicVars.Damage.BaseValue,
            ValueProp.Move,
            this,
            cardPlay)).ToList();

        context.AddHit(results);

        DamageResult? result = results.FirstOrDefault(r => r.Receiver == cardPlay.Target) ?? results.FirstOrDefault();
        if (result == null || !result.WasTargetKilled) return;

        int splashDamage = result.TotalDamage + result.OverkillDamage;
        if (splashDamage <= 0) return;

        List<Creature> candidates = base.CombatState.HittableEnemies
            .Where(e => e != cardPlay.Target && e.IsHittable)
            .ToList();

        if (candidates.Count == 0) return;

        Creature? target = base.Owner.RunState.Rng.CombatTargets.NextItem(candidates);
        if (target == null) return;

        context.AddHit(await CreatureCmd.Damage(
            choiceContext,
            target,
            splashDamage,
            ValueProp.Unpowered | ValueProp.Move,
            base.Owner.Creature,
            this,
            cardPlay));
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(4m);
    }
}
