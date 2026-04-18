using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models.Powers;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 黑骑士（召唤版）：每当玩家回合开始时，给予主人 <see cref="VigorPower"/> Amount 层。
/// 对应一代 BlackKnightOrb 的被动「每回合 +2 Vigor（下次攻击额外伤害）」。
/// 层数 = 被召唤时卡牌面值（默认 2）。右键多次召唤会叠加层数。
/// </summary>
public class BlackKnightSummonedPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnStart(CombatSide side, CombatState combatState)
    {
        if (side != base.Owner.Side) return;
        if (base.Amount <= 0) return;

        Flash();
        await PowerCmd.Apply<VigorPower>(base.Owner, (decimal)base.Amount, base.Owner, null);
    }
}
