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
/// 虚假的黎明：本回合，主人受到的未被格挡攻击伤害 → 转化为等量污秽施加到自己身上（并同时回复等量生命抵消掉扣血）。
/// 原版是直接拦截 HP 损失；STS2 里没有"返回 0 阻止伤害"的 Power 钩子，因此我们用"受伤后回血 + 施加污秽"的组合达到同样效果。
/// 回合结束时自动移除。
/// </summary>
public class FalseDawnPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != base.Owner) return;
        if (!props.IsPoweredAttack()) return;
        if (result.UnblockedDamage <= 0) return;
        if (dealer == base.Owner) return; // 不拦截自伤（如 FoulPhantom 的 -6 HP）

        int dmg = result.UnblockedDamage;

        Flash();
        // 回复刚才失去的血
        await CreatureCmd.Heal(base.Owner, dmg);
        // 转化为污秽
        await PowerCmd.Apply<FilthPower>(base.Owner, dmg, base.Owner, null);
    }

    public override async Task AfterTurnEnd(PlayerChoiceContext choiceContext, CombatSide side)
    {
        if (side == base.Owner.Side)
        {
            await PowerCmd.Remove(this);
        }
    }
}
