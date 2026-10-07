using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;

namespace EnderLilies.Scripts.Patches;

[HarmonyPatch(typeof(TouchOfOrobas), nameof(TouchOfOrobas.GetUpgradedStarterRelic))]
public static class LilyStarterRelicUpgradePatch
{
    public static bool Prefix(RelicModel starterRelic, ref RelicModel __result)
    {
        if (starterRelic is not DullAmulet dullAmulet) return true;

        var pureAmulet = (PureAmulet)ModelDb.Relic<PureAmulet>().ToMutable();
        pureAmulet.SetSavedErosion(dullAmulet.SavedErosion);
        pureAmulet.SetSavedUltimateGauge(dullAmulet.SavedUltimateGauge);
        __result = pureAmulet;
        return false;
    }
}

[HarmonyPatch(typeof(TouchOfOrobas), nameof(TouchOfOrobas.AfterObtained))]
public static class LilyStarterRelicUpgradeStatePatch
{
    public static void Prefix(TouchOfOrobas __instance)
    {
        var player = __instance.Owner;
        if (player.GetRelic<DullAmulet>() == null) return;

        ErosionManager.RestorePersistedErosion(player, force: true);
        UltimateManager.RestorePersistedGauge(player, force: true);
    }
}
