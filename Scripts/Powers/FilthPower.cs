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
/// 污秽（Debuff）：一代 CorruptionPower 的 STS2 等价。
///   - 每 10 层，对 Owner 造成的物理伤害减少 1（外放减伤 via ModifyDamageAdditive）。
///   - 每 10 层，Owner 受到的攻击伤害 +10%（via ModifyDamageMultiplicative）。
///   - 回合结束时，若 Amount ≥ 判定线（默认为当前血量；若 Owner 有 ResolvePower 则为最大血量），击杀 Owner。
/// 与 STS2 内置的 CorruptionPower（技能变为消耗+0 费的 Buff）完全无关，故命名为 FilthPower。
/// </summary>
public class FilthPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    // Owner 打出的普通攻击伤害 - (Amount / 10)
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (base.Owner != dealer) return 0m;
        if (!props.IsPoweredAttack()) return 0m;
        return -(base.Amount / 10);
    }

    // Owner 受到的攻击伤害 × (1 + 0.1 * floor(Amount / 10))
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != base.Owner) return 1m;
        if (!props.IsPoweredAttack()) return 1m;
        int tiers = base.Amount / 10;
        if (tiers <= 0) return 1m;
        return 1m + 0.1m * tiers;
    }

    public override async Task AfterTurnEnd(PlayerChoiceContext choiceContext, CombatSide side)
    {
        // 只在"当前持有者所在 side"结束回合时判定一次
        if (base.Amount <= 0) return;
        if (side != base.Owner.Side) return;

        int threshold = base.Owner.HasPower<ResolvePower>()
            ? base.Owner.MaxHp
            : base.Owner.CurrentHp;

        if (base.Amount >= threshold && base.Owner.IsAlive)
        {
            await CreatureCmd.Kill(base.Owner, force: true);
        }
    }
}
