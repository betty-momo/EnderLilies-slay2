using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Commands;

/// <summary>
/// 预见（Scry）：查看抽牌堆顶 N 张牌，选择任意数量弃置，其余留在原位。
/// STS2 没有内置 Scry，这里用 FromSimpleGrid（min=0, max=N）模拟。
/// </summary>
public static class ScryCmd
{
    /// <summary>
    /// 执行预见：展示抽牌堆顶 <paramref name="amount"/> 张牌，
    /// 玩家选择 0~N 张弃置，其余留在抽牌堆顶。
    /// </summary>
    public static async Task Scry(PlayerChoiceContext context, Player player, int amount)
    {
        var drawPile = PileType.Draw.GetPile(player);
        int count = Math.Min(amount, drawPile.Cards.Count);
        if (count <= 0) return;

        // 取抽牌堆顶 N 张（index 0 = 堆顶）
        var topCards = drawPile.Cards.Take(count).ToList();

        // 让玩家从中选择 0 ~ N 张弃置
        var prefs = new CardSelectorPrefs(
            CardSelectorPrefs.DiscardSelectionPrompt,
            0,      // minSelect：可以不弃任何牌
            count   // maxSelect
        );

        var selected = await CardSelectCmd.FromSimpleGrid(context, topCards, player, prefs);

        // 弃置选中的牌（触发弃牌 hook）
        var toDiscard = selected?.Where(c => c != null).ToList();
        if (toDiscard != null && toDiscard.Count > 0)
        {
            await CardCmd.Discard(context, toDiscard);
            Godot.GD.Print($"[ScryCmd] 预见 {count} 张，弃置 {toDiscard.Count} 张");
        }
        else
        {
            Godot.GD.Print($"[ScryCmd] 预见 {count} 张，未弃置");
        }
    }
}
