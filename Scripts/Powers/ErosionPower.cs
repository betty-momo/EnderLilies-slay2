using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 侵蚀：战斗开始时根据 ErosionManager 的全局侵蚀度施加。每 10 点侵蚀给与主人 +1 点攻击加成
/// （等效于一代每 10 层侵蚀赠送 1 力量）。允许负值：我们只在正向使用。
/// </summary>
public class ErosionPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        // 只在本人作为攻击者、且是带力量加成的攻击时，追加伤害
        if (base.Owner != dealer) return 0m;
        if (!props.IsPoweredAttack()) return 0m;
        return base.Amount / 10;
    }
}
