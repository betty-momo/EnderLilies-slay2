using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace EnderLilies.Scripts.Powers;

public class PerfectGuardPower : ModPowerTemplate
{
    private sealed class Data
    {
        public readonly Stack<bool> PendingZeroDamageEnemyAttacks = new();
        public bool HadEnemyAttackThisTurn;
        public bool FailedToFullyDefendEnemyAttackThisTurn;
        public bool LastEnemyAttackExactlyExhaustedBlock;
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override int DisplayAmount => 0;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    protected override object InitInternalData()
    {
        return new Data();
    }

    public override Task BeforeDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (IsEnemyAttackOnOwner(target, props, dealer))
        {
            GetInternalData<Data>().PendingZeroDamageEnemyAttacks.Push(amount <= 0m);
        }

        return Task.CompletedTask;
    }

    public override Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (!IsEnemyAttackOnOwner(target, props, dealer)) return Task.CompletedTask;

        var data = GetInternalData<Data>();
        data.HadEnemyAttackThisTurn = true;

        bool zeroDamageAttack = data.PendingZeroDamageEnemyAttacks.Count > 0
            && data.PendingZeroDamageEnemyAttacks.Pop();
        data.FailedToFullyDefendEnemyAttackThisTurn |= !result.WasFullyBlocked && !zeroDamageAttack;
        data.LastEnemyAttackExactlyExhaustedBlock =
            (result.WasFullyBlocked && result.WasBlockBroken)
            || (zeroDamageAttack && base.Owner.Block == 0);
        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy) return;

        var data = GetInternalData<Data>();
        bool shouldTrigger = data.HadEnemyAttackThisTurn
            && !data.FailedToFullyDefendEnemyAttackThisTurn
            && data.LastEnemyAttackExactlyExhaustedBlock;

        data.PendingZeroDamageEnemyAttacks.Clear();
        data.HadEnemyAttackThisTurn = false;
        data.FailedToFullyDefendEnemyAttackThisTurn = false;
        data.LastEnemyAttackExactlyExhaustedBlock = false;

        if (!shouldTrigger) return;

        Flash();
        if (base.Owner.Player != null)
        {
            UltimateManager.SetGauge(base.Owner.Player, UltimateManager.MaxGauge);
        }

        if (base.Amount > 0)
        {
            await CreatureCmd.GainMaxHp(base.Owner, base.Amount);
        }
    }

    private bool IsEnemyAttackOnOwner(Creature target, ValueProp props, Creature? dealer)
    {
        return target == base.Owner
            && dealer != null
            && dealer.Side == CombatSide.Enemy
            && props.IsPoweredAttack();
    }
}
