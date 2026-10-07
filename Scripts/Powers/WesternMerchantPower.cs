using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using EnderLilies.Scripts.Vfx;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 瑗挎柟鍟嗕汉锛欱uff on 鐜╁銆傜帺瀹跺洖鍚堢粨鏉熸椂锛岃繛缁?3 娆″闅忔満鏁屼汉閫犳垚 Amount 鐐逛激瀹炽€?/// 锛圓mount = WesternMerchant 鍗＄殑 Damage 鍊硷紝鍙娈嬫福澧炲己銆傦級
/// </summary>
public class WesternMerchantPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomIconPath => "res://EnderLilies/images/powers/western_merchant.png";
    public override string CustomBigIconPath => "res://EnderLilies/images/powers/western_merchant.png";

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        GuardianFormationManager.ShowWesternMerchant(base.Owner.Player);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        GuardianFormationManager.HideWesternMerchant(oldOwner.Player);
        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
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
            GuardianFormationManager.PlayWesternMerchantAttack(player);
            await CreatureCmd.Damage(
                choiceContext,
                pick,
                base.Amount,
                ValueProp.Unblockable | ValueProp.Unpowered,
                base.Owner);
        }
    }
}
