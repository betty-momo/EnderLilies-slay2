using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Config;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;
public class AnnihilationStrike : LilyCard
{
    protected override HashSet<CardTag> CanonicalTags => new HashSet<CardTag> { CardTag.Strike };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(4m, ValueProp.Move),
        new RepeatVar(2),
        new PowerVar<VulnerablePower>(1m)
    };

    public AnnihilationStrike() : this(autoAdd: true, shouldShowInCardLibrary: true)
    {
    }

    protected AnnihilationStrike(bool autoAdd, bool shouldShowInCardLibrary)
        : base(1, CardType.Attack, CardRarity.Common, TargetType.RandomEnemy, shouldShowInCardLibrary, autoAdd)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (base.CombatState == null) return;

        int vulnerable = base.DynamicVars["VulnerablePower"].IntValue;
        int repeat = base.DynamicVars.Repeat.IntValue;
        if (repeat <= 0) return;

        var cmd = await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .WithHitCount(repeat)
            .FromCard(this, cardPlay)
            .TargetingRandomOpponents(base.CombatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (vulnerable <= 0) return;

        var hitCounts = cmd.Results
            .SelectMany(hit => hit)
            .Where(result => result.Receiver is { IsAlive: true })
            .GroupBy(result => result.Receiver)
            .Select(group => new { Target = group.Key, Count = group.Count() })
            .ToList();

        foreach (var hit in hitCounts)
        {
            await PowerCmd.Apply<VulnerablePower>(hit.Target, vulnerable * hit.Count, base.Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(1m);
        base.DynamicVars["VulnerablePower"].UpgradeValueBy(1m);
    }
}

