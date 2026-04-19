using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 心灵净化：
///   Amount = 剩余持续回合数（Counter 叠加：打两次 = 2 回合）。
///   Percent = 增伤百分比（30 或 50），取 max(旧,新) 避免被较小值覆盖。
/// 每回合结束 Amount-1，归零时移除。与一代行为一致。
/// </summary>
public class MentalPurificationPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private int _percent;

    /// <summary>增伤百分比（30 或 50）。由卡牌施加后设置。</summary>
    public int Percent
    {
        get => _percent;
        set
        {
            AssertMutable();
            _percent = value;
            InvokeDisplayAmountChanged();
        }
    }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (dealer != base.Owner) return 1m;
        if (!props.IsPoweredAttack()) return 1m;
        if (_percent <= 0) return 1m;

        return 1m + (decimal)_percent / 100m;
    }

    public override async Task AfterTurnEnd(PlayerChoiceContext choiceContext, CombatSide side)
    {
        if (side != base.Owner.Side) return;

        if (base.Amount <= 1)
        {
            await PowerCmd.Remove(this);
        }
        else
        {
            // 回合结束减 1，多回合堆叠
            await PowerCmd.Apply<MentalPurificationPower>(base.Owner, -1, base.Owner, null);
        }
    }
}
