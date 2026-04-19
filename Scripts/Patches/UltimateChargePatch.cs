using EnderLilies.Scripts.Managers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;

namespace EnderLilies.Scripts.Patches;

/// <summary>
/// 对应一代 <c>ExampleMod.receiveCardUsed</c>：莉莉每打出一张牌 → 奥义槽 +1。
/// 挂在 <see cref="Hook.AfterCardPlayed"/> 上（二代中所有卡牌 OnPlay 完成后触发）。
/// 非莉莉角色时不加。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardPlayed))]
public static class UltimateChargeOnCardPlayedPatch
{
    public static void Postfix(CombatState combatState, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay?.Card?.Owner?.Character == null) return;
        if (!IsLily(cardPlay.Card.Owner.Character.Id.Entry)) return;

        UltimateManager.AddGauge(cardPlay.Card.Owner, 1);
    }

    private static bool IsLily(string? entry) =>
        !string.IsNullOrEmpty(entry) && entry.Contains("LILY", System.StringComparison.OrdinalIgnoreCase);
}

// 注：奥义槽跨战斗保留（static 字段，一个进程内天然保留）。
// 只在触发奥义时 ConsumeGauge()，不再战斗开始重置。
// 新 run 清零见 RunStartResetPatch。
