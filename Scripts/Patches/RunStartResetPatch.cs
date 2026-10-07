using System.Reflection;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.RestSite;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Runs;

namespace EnderLilies.Scripts.Patches;

// ============================================================================
// 跨战斗 vs 跨 run 的持久化语义：
//
//   同 run 内跨战斗 → 保留（UltimateManager/ErosionManager 是 static 字段，
//                          一个进程内天然保留）。
//   新 run          → 清零（RunManager.InitializeNewRun 时，此 patch 置零）。
//
// 二代 RunManager.InitializeNewRun 是 private，AccessTools.Method 能拿到。
// ============================================================================
[HarmonyPatch]
public static class RunStartResetPatch
{
    /// <summary>
    /// 指定要 patch 的目标方法。Harmony 用 TargetMethod 替代 [HarmonyPatch(typeof, nameof)]
    /// 时能兼容 private method（私有方法 nameof 拿不到）。
    /// </summary>
    public static MethodBase TargetMethod()
    {
        // RunManager.InitializeNewRun() 无参
        return AccessTools.Method(typeof(RunManager), "InitializeNewRun");
    }

    public static void Postfix()
    {
        // 同 run 内跨战斗保留，现在这里是"开新 run"时机，应该清零。
        UltimateManager.ResetGauge();
        ErosionManager.ResetErosion();
        PurifyRestSiteOption.ResetKeepRestSiteOpen();
        GD.Print($"[EnderLilies] RunStartReset: gauge/erosion/restsite-flag reset for new run.");
    }
}
