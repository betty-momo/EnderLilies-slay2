using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using EnderLilies.Scripts.Vfx;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace EnderLilies.Scripts.Patches;

[HarmonyPatch(typeof(NCreature), nameof(NCreature.StartDeathAnim))]
internal static class PurificationDeathPatch
{
    private static readonly Action<NCreature, Task>? SetDeathAnimationTask = CreateDeathTaskSetter();

    private static Action<NCreature, Task>? CreateDeathTaskSetter()
    {
        var setter = AccessTools.PropertySetter(typeof(NCreature), "DeathAnimationTask");
        if (setter != null)
        {
            return (creature, task) => setter.Invoke(creature, [task]);
        }

        var field = AccessTools.Field(typeof(NCreature), "<DeathAnimationTask>k__BackingField");
        if (field != null)
        {
            return (creature, task) => field.SetValue(creature, task);
        }

        return null;
    }

    public static bool Prefix(NCreature __instance, bool shouldRemove, ref float __result)
    {
        if (__instance?.Entity == null) return true;
        if (!LilyVfx.ConsumePurificationKill(__instance.Entity)) return true;

        // Multi-phase bosses or reviving monsters (e.g. Reattach / Darkling) keep native transition,
        // while still playing a non-destructive purification burst on top.
        if (!shouldRemove || SetDeathAnimationTask == null)
        {
            LilyVfx.PlayPurifySfx();
            LilyVfx.SpawnOnCombatCreature(LilyVfx.FilthExecutionVfxPath, __instance.Entity, new Vector2(0f, -16f), 1.85, 2300);
            return true;
        }

        try
        {
            __instance.DisableInteractionForDeath();
            foreach (NIntent intent in __instance.IntentContainer.GetChildren().OfType<NIntent>())
            {
                intent.SetFrozen(isFrozen: true);
            }
            __instance.AnimHideIntent();

            Tween? uiTween = __instance.AnimateOutStateDisplay();
            Task task = LilyVfx.RunPurificationDeathSequence(__instance, uiTween);
            __instance.DeathAnimationTask = task;
            TaskHelper.RunSafely(task);
            __result = 1.65f;
            return false;
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] PurificationDeathPatch fallback to native death anim: {e.Message}");
            return true;
        }
    }
}
