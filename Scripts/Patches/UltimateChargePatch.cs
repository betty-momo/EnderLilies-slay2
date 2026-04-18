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

        UltimateManager.AddGauge(1);
    }

    private static bool IsLily(string? entry) =>
        !string.IsNullOrEmpty(entry) && entry.Contains("LILY", System.StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// 战斗开始时重置奥义槽（对应一代 <c>Lily</c> 构造器里 <c>UltimateManager.resetGauge()</c>）。
/// 挂在 <see cref="CombatManager.BeginSetUp"/> 的对应场景入口。
/// 这里用 <see cref="CombatManager"/> 的 <c>CombatSetUp</c> event 订阅会跨战斗累加订阅者，
/// 因此改为 Harmony postfix 更稳妥。
/// </summary>
[HarmonyPatch(typeof(CombatManager), nameof(CombatManager.SetUpCombat))]
public static class UltimateResetOnCombatSetUpPatch
{
    public static void Postfix()
    {
        UltimateManager.ResetGauge();
    }
}
