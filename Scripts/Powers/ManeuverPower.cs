using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 周旋（Debuff on enemy）：本回合内，每当玩家对持有此 Power 的敌人造成未被格挡的伤害，
/// 玩家自身获得该伤害一半（向下取整）的格挡。玩家回合结束时自动移除。
/// </summary>
public class ManeuverPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override bool IsVisibleInternal => true;

    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        // 必须是作用于我的 Owner 的伤害，且伤害来自玩家方，且有未被格挡的部分
        if (target != base.Owner) return;
        if (dealer == null || !dealer.IsPlayer) return;
        if (result.UnblockedDamage <= 0) return;

        int blockGain = (int)result.UnblockedDamage / 2;
        if (blockGain <= 0) return;

        // 签名: GainBlock(creature, amount, props, cardPlay, fast=false)
        await CreatureCmd.GainBlock(dealer, blockGain, ValueProp.Move, null);
    }

    public override async Task AfterTurnEnd(PlayerChoiceContext choiceContext, CombatSide side)
    {
        // 周旋是"本回合"效果 — 在玩家回合结束后自动消失
        if (side == CombatSide.Player)
        {
            await PowerCmd.Remove(this);
        }
    }
}
