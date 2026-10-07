using System.Collections.Generic;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Powers;

public class FilthPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomIconPath => "res://EnderLilies/images/powers/filth.png";
    public override string CustomBigIconPath => "res://EnderLilies/images/powers/filth.png";

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("OutgoingDamagePenalty", 0m),
        new DynamicVar("IncomingDamageBonus", 0m)
    };

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        RefreshDescriptionValues();
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (base.Owner != dealer) return 0m;
        if (!props.IsPoweredAttack()) return 0m;
        return -GetTiers();
    }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target != base.Owner) return 1m;
        if (!props.IsPoweredAttack()) return 1m;

        int tiers = GetTiers();
        return tiers <= 0 ? 1m : 1m + 0.1m * tiers;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (base.Amount <= 0) return;
        if (side != base.Owner.Side) return;

        if (base.Amount >= base.Owner.CurrentHp && base.Owner.IsAlive)
        {
            await CreatureCmd.Kill(base.Owner, force: true);
        }
    }

    public void RefreshDescriptionValues()
    {
        int tiers = GetTiers();
        if (base.DynamicVars.TryGetValue("OutgoingDamagePenalty", out var outgoing))
        {
            outgoing.BaseValue = tiers;
        }
        if (base.DynamicVars.TryGetValue("IncomingDamageBonus", out var incoming))
        {
            incoming.BaseValue = tiers * 10;
        }
        InvokeDisplayAmountChanged();
    }

    private int GetTiers()
    {
        return base.Amount / 10;
    }
}
