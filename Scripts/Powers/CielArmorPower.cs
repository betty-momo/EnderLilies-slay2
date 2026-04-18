using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// Ciel 装甲：每当玩家回合开始时，获得 Amount 点[gold]格挡[/gold]。
/// 对应一代 PlatedArmor，但简化掉了「受伤时 -1 层」的消耗逻辑（二代暂不实现）。
/// </summary>
public class CielArmorPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnStart(CombatSide side, CombatState combatState)
    {
        if (side != base.Owner.Side) return;
        if (base.Amount <= 0) return;

        Flash();
        await CreatureCmd.GainBlock(base.Owner, (decimal)base.Amount, ValueProp.Unpowered, null);
    }
}
