using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using EnderLilies.Scripts.Character;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Utils; 
using EnderLilies.Scripts.Vfx;

namespace EnderLilies.Scripts.Patches;

// 【拦截器 1】：负责战斗中的动作变化
[HarmonyPatch(typeof(NCreature), "SetAnimationTrigger")]
public static class LilyAnimationPatch
{
    internal static bool IsLilyCreature(NCreature creature)
    {
        return creature.Entity != null
            && creature.Entity.IsPlayer
            && creature.Entity.ModelId.ToString().Contains("LILY");
    }

    public static void Postfix(NCreature __instance, string trigger)
    {
        if (!IsLilyCreature(__instance)) return;

        string spineAnim = "locomotion/idle";
        bool loop = true;
        Creature? faceTarget = null;
        
        switch (trigger)
        {
            case "Hit": spineAnim = "EVENTS/event_pain"; loop = false; faceTarget = FindLastDamageDealer(__instance.Entity); break;
            case "Attack": spineAnim = "ATTACKS/attack_SP/attack_SP_5060"; loop = false; faceTarget = FindCurrentCardTarget(__instance.Entity); break;
            case "Dead": spineAnim = "REACTION/death"; loop = false; break;
        }
        
        SpineHelper.PlayLilyAnim(__instance.Entity, spineAnim, loop, faceTarget, returnToIdle: trigger != "Dead");
        switch (trigger)
        {
            case "Hit":
                GuardianFormationManager.PlayBlackKnightOwnerAnimation(__instance.Entity.Player, BlackKnightOwnerAnimationTrigger.Hit);
                break;
            case "Dead":
                GuardianFormationManager.PlayBlackKnightOwnerAnimation(__instance.Entity.Player, BlackKnightOwnerAnimationTrigger.Death);
                break;
        }
    }

    private static Creature? FindLastDamageDealer(Creature receiver)
    {
        return CombatManager.Instance?.History.Entries
            .OfType<DamageReceivedEntry>()
            .Reverse()
            .FirstOrDefault(entry => entry.Receiver == receiver && entry.Dealer != null && entry.Dealer != receiver)
            ?.Dealer;
    }

    private static Creature? FindCurrentCardTarget(Creature actor)
    {
        var history = CombatManager.Instance?.History;
        if (history == null) return null;

        var entries = history.Entries.ToList();
        var started = entries
            .OfType<CardPlayStartedEntry>()
            .LastOrDefault(entry => entry.Actor == actor);
        if (started?.CardPlay.Target == null) return null;

        var finished = entries
            .OfType<CardPlayFinishedEntry>()
            .LastOrDefault(entry => entry.Actor == actor);
        if (finished != null && ReferenceEquals(finished.CardPlay, started.CardPlay)) return null;

        return started.CardPlay.Target;
    }
}

// 【拦截器 2】（新加的）：负责开局立刻现身！
[HarmonyPatch(typeof(NCreature), "StartDeathAnim")]
public static class LilyStartDeathAnimPatch
{
    public static void Postfix(NCreature __instance)
    {
        if (!LilyAnimationPatch.IsLilyCreature(__instance)) return;

        SpineHelper.PlayLilyAnim(__instance.Entity, "REACTION/death", false, returnToIdle: false);
        GuardianFormationManager.PlayBlackKnightOwnerAnimation(__instance.Entity.Player, BlackKnightOwnerAnimationTrigger.Death);
        GD.Print("[EnderLilies] Lily StartDeathAnim: REACTION/death forced.");
    }
}

[HarmonyPatch(typeof(NCreature), "_Ready")]
public static class LilyReadyPatch
{
    public static void Postfix(NCreature __instance)
    {
        // 角色节点刚生成在战场上时，立刻触发
        if (__instance.Entity != null && __instance.Entity.IsPlayer)
        {
            if (__instance.Entity.ModelId.ToString().Contains("LILY"))
            {
                // 开局立刻穿上皮肤，并播放待机循环！
                SpineHelper.PlayLilyAnim(__instance.Entity, "locomotion/idle", true);

                // 挂侵蚀度 Controller：负责皮肤 tier 切换 + 花床管理
                LilyVisualsController.AttachIfNeeded(__instance);
            }
        }
    }
}
