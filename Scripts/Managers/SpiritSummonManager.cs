using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.GameActions;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Runs;

namespace EnderLilies.Scripts.Managers;

/// <summary>
/// 处理「右键魂灵卡 → 召唤守护者」的核心流程：
/// 1. 校验卡牌合法 / 能量足够
/// 2. 创建一个玩家选择上下文
/// 3. 扣除能量
/// 4. 调用 <see cref="LilyCard.OnSummonEffect"/>（施加常驻 *SummonedPower）
/// 5. 将卡消耗（Exhaust）
/// 对应一代 RightClickPatch.java 的逻辑。
/// </summary>
public static class SpiritSummonManager
{
    public static bool TryRequestSummon(NHandCardHolder holder, LilyCard card)
    {
        if (card == null || !card.CanBeSummoned) return false;
        if (!CombatManager.Instance.IsInProgress || !CombatManager.Instance.IsPlayPhase) return false;

        var player = card.Owner;
        if (player == null) return false;
        if (!LocalContext.IsMe(player)) return false;
        if (!LocalContext.NetId.HasValue) return false;

        // 只有卡"能被正常打出"（能量足够、无禁用 Power）时才允许召唤
        if (!card.CanPlay())
        {
            holder?.Flash();
            return true;
        }

        // 视觉反馈
        holder?.Flash();
        RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(new LilySummonGuardianAction(card));
        return true;
    }
}
