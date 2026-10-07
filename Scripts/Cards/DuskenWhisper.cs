using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public class DuskenWhisper : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<FilthPower>(5m),
        new CardsVar(1)
    };

    public DuskenWhisper() : base(1, CardType.Skill, CardRarity.Common, TargetType.RandomEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var enemies = base.CombatState?.GetOpponentsOf(base.Owner.Creature)
            .Where(enemy => enemy.IsHittable)
            .ToList();
        var target = enemies is { Count: > 0 }
            ? base.Owner.RunState.Rng.CombatTargets.NextItem(enemies)
            : null;

        if (target != null)
        {
            await LilyCombatMechanics.ApplyFilth(
                target,
                base.DynamicVars["FilthPower"].BaseValue,
                base.Owner.Creature,
                this,
                choiceContext);
        }

        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.IntValue, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
