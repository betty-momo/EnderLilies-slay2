using System;
using System.Collections.Generic;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;

namespace EnderLilies.Scripts.Patches;

/// <summary>
/// Some vanilla screens call SpineAnimationState.SetAnimation("die") directly
/// instead of going through Character.GenerateAnimator. Lily's skeleton uses
/// REACTION/death, so remap only animation states known to belong to Lily.
/// </summary>
[HarmonyPatch]
public static class LilySpineAnimationFallbackPatch
{
    private static readonly HashSet<ulong> LilyAnimationStates = new();

    [HarmonyPostfix]
    [HarmonyPatch(typeof(MegaSprite), nameof(MegaSprite.GetAnimationState))]
    public static void TrackLilyAnimationState(MegaSprite __instance, MegaAnimationState __result)
    {
        try
        {
            if (__result?.BoundObject == null) return;
            if (__instance.BoundObject is not Node2D spine) return;
            if (!NMerchantCharacterAnimFallbackPatch.IsLilySpine(spine)) return;

            lock (LilyAnimationStates)
            {
                LilyAnimationStates.RemoveWhere(id => !GodotObject.IsInstanceIdValid(id));
                LilyAnimationStates.Add(__result.BoundObject.GetInstanceId());
            }
        }
        catch
        {
            // Best-effort guard. Failing to track should never break animation playback.
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(MegaAnimationState), nameof(MegaAnimationState.SetAnimation))]
    public static void RemapSetAnimation(MegaAnimationState __instance, ref string animationName)
    {
        RemapIfNeeded(__instance, ref animationName);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(MegaAnimationState), nameof(MegaAnimationState.AddAnimation))]
    public static void RemapAddAnimation(MegaAnimationState __instance, ref string animationName)
    {
        RemapIfNeeded(__instance, ref animationName);
    }

    private static void RemapIfNeeded(MegaAnimationState animationState, ref string animationName)
    {
        if (animationName != "die") return;
        if (!IsTrackedLilyState(animationState)) return;

        animationName = "REACTION/death";
        GD.Print("[EnderLilies] Lily Spine animation remapped: die -> REACTION/death.");
    }

    private static bool IsTrackedLilyState(MegaAnimationState animationState)
    {
        try
        {
            if (animationState.BoundObject == null) return false;
            lock (LilyAnimationStates)
            {
                LilyAnimationStates.RemoveWhere(id => !GodotObject.IsInstanceIdValid(id));
                return LilyAnimationStates.Contains(animationState.BoundObject.GetInstanceId());
            }
        }
        catch
        {
            return false;
        }
    }
}
