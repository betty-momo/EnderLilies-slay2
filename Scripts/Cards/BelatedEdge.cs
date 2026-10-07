using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class BelatedEdge : LilyCard
{
    private bool _wasInHandAtPreviousTurnEnd;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Retain };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(8m, ValueProp.Move),
        new DynamicVar("EmpoweredDamage", 12m)
    };

    protected override bool ShouldGlowGoldInternal => _wasInHandAtPreviousTurnEnd;

    public BelatedEdge() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    public override Task BeforeCombatStart()
    {
        SetPreviousTurnEndState(false);
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (participants.Contains(base.Owner.Creature))
        {
            SetPreviousTurnEndState(base.Pile?.Type == PileType.Hand);
        }

        return Task.CompletedTask;
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;

        decimal damage = _wasInHandAtPreviousTurnEnd
            ? base.DynamicVars["EmpoweredDamage"].BaseValue
            : base.DynamicVars.Damage.BaseValue;

        await DamageCmd.Attack(damage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(4m);
        base.DynamicVars["EmpoweredDamage"].UpgradeValueBy(4m);
    }

    private void SetPreviousTurnEndState(bool value)
    {
        AssertMutable();
        _wasInHandAtPreviousTurnEnd = value;
    }
}
