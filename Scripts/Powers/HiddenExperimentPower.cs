using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 隐藏的实验体：Buff on 玩家。
/// 每当主人受到未被格挡的伤害（非自伤），对所有敌人造成 (当前残渣层数 + 本 Power 的 Amount) 点反伤。
/// 一代语义：卡牌 magicNumber 通过 HiddenExperiment 卡传入此 Power 的 Amount；残渣量来自 Power 实时。
/// </summary>
public class HiddenExperimentPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != base.Owner) return;
        if (result.TotalDamage <= 0) return;
        // 防自伤触发（比如 FoulPhantom 的 6 点自损）
        if (dealer == base.Owner) return;

        // 反伤 = 当前残渣层数 + 卡牌强化传入的数值
        int residue = base.Owner.GetPower<ResiduePower>()?.Amount ?? 0;
        int finalDmg = residue + base.Amount;
        if (finalDmg <= 0) return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            base.Owner.CombatState!.HittableEnemies,
            finalDmg,
            ValueProp.Unblockable | ValueProp.Unpowered,
            base.Owner,
            null);
    }
}
