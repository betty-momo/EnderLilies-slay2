using EnderLilies.Scripts.Compatibility;
using EnderLilies.Scripts.Config;
using EnderLilies.Scripts.GameActions;
using EnderLilies.Scripts.Ritsu;
using EnderLilies.Scripts.Utils;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace EnderLilies.Scripts;

[ModInitializer(nameof(Init))]
public class Entry
{
    public const string ModId = "EnderLilies";

    public static void Init()
    {
        LilyModConfig.Register();
        LilyRitsuContent.Register();
        LilyCombatMechanics.InitializeSpiritState();
        LilyGuardianUltimateNet.Register();
        RitsuInteropProbe.LogLinkedVersion();
        LilyRitsuNodeFactories.Register();

        var harmony = new Harmony(ModId);
        harmony.PatchAll(typeof(Entry).Assembly);

        ScriptManagerBridge.LookupScriptsInAssembly(typeof(Entry).Assembly);

        CombatManager.Instance.CombatSetUp += OnCombatSetUp;
        Log.Info("[EnderLilies] Mod initialized.");
    }

    private static void OnCombatSetUp(CombatState state)
    {
        try
        {
            LilyCombatMechanics.ClearPerCombatState();
        }
        catch (Exception e)
        {
            Log.Error($"[EnderLilies] Combat state reset failed: {e}");
        }

        try
        {
            LilyStartingGuardianHelper.SeedCombatInitialGuardians(state);
        }
        catch (Exception e)
        {
            Log.Error($"[EnderLilies] Initial guardian setup failed: {e}");
        }
    }
}
