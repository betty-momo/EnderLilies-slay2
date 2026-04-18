using System.Threading.Tasks;
using EnderLilies.Scripts.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;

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
    public static void TryInvokeSummonAsync(NHandCardHolder holder, LilyCard card)
    {
        TaskHelper.RunSafely(SummonAsync(holder, card));
    }

    private static async Task SummonAsync(NHandCardHolder holder, LilyCard card)
    {
        if (card == null || !card.CanBeSummoned) return;
        if (!CombatManager.Instance.IsInProgress || !CombatManager.Instance.IsPlayPhase) return;

        var player = card.Owner;
        if (player == null) return;

        // 只有卡"能被正常打出"（能量足够、无禁用 Power）时才允许召唤
        if (!card.CanPlay())
        {
            holder?.Flash();
            return;
        }

        int cost = card.EnergyCost.GetWithModifiers(CostModifiers.All);
        var ctx = new HookPlayerChoiceContext(player, LocalContext.NetId.Value, GameActionType.CombatPlayPhaseOnly);

        // 视觉反馈
        holder?.Flash();

        // 扣除能量（与打牌等价）
        if (cost > 0)
        {
            await PlayerCmd.LoseEnergy(cost, player);
        }

        // 触发该卡的召唤效果（通常是施加一个常驻 Power）
        await card.OnSummonEffect(ctx);

        // 消耗这张卡
        await CardCmd.Exhaust(ctx, card);
    }
}
