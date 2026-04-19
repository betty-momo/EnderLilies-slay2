using System.Threading.Tasks;
using BaseLib.Abstracts;
using EnderLilies.Scripts.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 残渣：一代“每回合开始随机强化 N 张尚未被强化的魂灵卡”的能力。
/// 触发机制：打出任意魂灵卡时（若该卡未被强化过）获得 1 层；在玩家回合开始前消耗，从 抽/手/弃 堆中
/// 挑选 N 张未强化魂灵卡并对其调用 ApplyResidue(1)。
/// </summary>
public class ResiduePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    // 复用一代的 Residue 大图（tooltip / 详情用）。小图标（HUD 上那枚 atlas 小标签）
    // 需要 .tres atlas 资源，暂不做，走二代 missing_power.png fallback。
    public override string CustomBigIconPath => "res://EnderLilies/images/powers/residue.png";

    public override async Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side, CombatState combatState)
    {
        if (side != base.Owner.Side) return;

        var player = base.Owner.Player;
        if (player == null)
        {
            await PowerCmd.Remove(this);
            return;
        }

        // 收集所有未被强化过的魂灵卡：抽牌堆 + 手牌 + 弃牌堆
        var eligible = LilyCard.CollectReinforcibleSpiritCards(player);

        if (eligible.Count == 0)
        {
            await PowerCmd.Remove(this);
            return;
        }

        // 最多强化 Amount 张；随机挑选
        int picks = System.Math.Min(base.Amount, eligible.Count);
        var rng = player.RunState.Rng.CombatCardSelection;
        var shuffled = eligible.UnstableShuffle(rng);

        for (int i = 0; i < picks; i++)
        {
            await shuffled[i].ApplyResidue(1, choiceContext);
        }

        // 消耗残渣
        await PowerCmd.Remove(this);
    }
}
