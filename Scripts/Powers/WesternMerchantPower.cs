using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 西方商人：Buff on 玩家。玩家回合结束时，连续 3 次对随机敌人造成 Amount 点伤害。
/// （Amount = WesternMerchant 卡的 Damage 值，可被残渣增强。）
/// </summary>
public class WesternMerchantPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterTurnEnd(PlayerChoiceContext choiceContext, CombatSide side)
    {
        if (side != base.Owner.Side) return;
        if (base.Amount <= 0) return;

        var player = base.Owner.Player;
        if (player == null) return;

        var rng = player.RunState.Rng.CombatTargets;

        for (int i = 0; i < 3; i++)
        {
            IReadOnlyList<Creature> hittable = base.Owner.CombatState!.HittableEnemies;
            if (hittable == null || hittable.Count == 0) break;

            Creature? pick = rng.NextItem(hittable);
            if (pick == null) continue;

            Flash();
            await CreatureCmd.Damage(
                choiceContext,
                pick,
                base.Amount,
                ValueProp.Unblockable | ValueProp.Unpowered,
                base.Owner,
                null);
        }
    }
}
