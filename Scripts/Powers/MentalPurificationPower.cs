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
/// 心灵净化：本回合主人造成的所有攻击伤害 × (1 + Amount/100)。
/// 例：Amount=30 → ×1.30；Amount=50 → ×1.50。
/// 玩家回合结束时自动移除。若再次施加，卡牌端负责取 max(旧, 新) 避免被覆盖为较小值。
/// </summary>
public class MentalPurificationPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (dealer != base.Owner) return 1m;
        if (!props.IsPoweredAttack()) return 1m;
        if (base.Amount <= 0) return 1m;

        return 1m + (decimal)base.Amount / 100m;
    }

    public override async Task AfterTurnEnd(PlayerChoiceContext choiceContext, CombatSide side)
    {
        if (side == base.Owner.Side)
        {
            await PowerCmd.Remove(this);
        }
    }
}
