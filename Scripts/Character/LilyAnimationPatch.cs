using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using EnderLilies.Scripts.Character;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Utils;
using EnderLilies.Scripts.Vfx;

namespace EnderLilies.Scripts.Patches;

[HarmonyPatch(typeof(NCreature), nameof(NCreature.SetAnimationTrigger))]
public static class LilyAnimationPatch
{
    internal static bool IsLilyCreature(NCreature creature)
    {
        return creature.Entity?.Player?.Character is LilyCharacter;
    }

    public static bool Prefix(NCreature __instance, ref string trigger, out bool __state)
    {
        __state = false;
        if (!IsLilyCreature(__instance)) return true;
        if (!LilyAnimationHelper.TryStartCardAnimation(__instance.Entity, trigger)) return false;

        Creature? faceTarget = trigger switch
        {
            "Hit" => FindLastDamageDealer(__instance.Entity),
            "Attack" or "Cast" or "PowerUp" => LilyAnimationHelper.GetCardTarget(__instance.Entity)
                ?? FindCurrentCardTarget(__instance.Entity),
            _ => null
        };
        SpineHelper.PrepareLilyAnimation(__instance.Entity, faceTarget);
        if (trigger == "Attack") trigger = LilyAnimationHelper.ChooseAttackTrigger();

        __state = true;
        return true; // 实际播放与排队回待机均由原版 CreatureAnimator 负责。
    }

    public static void Postfix(NCreature __instance, string trigger, bool __state)
    {
        if (!__state) return;
        if (LilyAnimationHelper.IsAttackTrigger(trigger))
        {
            GuardianFormationManager.PlayBlackKnightOwnerAnimation(__instance.Entity.Player, BlackKnightOwnerAnimationTrigger.Attack);
            return;
        }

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
        var entries = CombatManager.Instance?.History.Entries;
        if (entries == null) return null;
        if (entries is IReadOnlyList<CombatHistoryEntry> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i] is DamageReceivedEntry entry && IsDamageDealer(entry, receiver)) return entry.Dealer;
            return null;
        }

        Creature? dealer = null;
        foreach (var entry in entries)
            if (entry is DamageReceivedEntry damage && IsDamageDealer(damage, receiver)) dealer = damage.Dealer;
        return dealer;
    }

    private static bool IsDamageDealer(DamageReceivedEntry entry, Creature receiver)
        => entry.Receiver == receiver && entry.Dealer != null && entry.Dealer != receiver;

    private static Creature? FindCurrentCardTarget(Creature actor)
    {
        var history = CombatManager.Instance?.History;
        if (history == null) return null;

        // The official history exposes its List as IEnumerable. Index it in
        // place; LINQ Reverse would copy the entire battle on each fallback.
        if (history.Entries is IReadOnlyList<CombatHistoryEntry> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].Actor != actor) continue;
                if (list[i] is CardPlayFinishedEntry) return null;
                if (list[i] is CardPlayStartedEntry started) return started.CardPlay.Target;
            }
            return null;
        }

        Creature? target = null;
        foreach (var entry in history.Entries)
        {
            if (entry.Actor != actor) continue;
            if (entry is CardPlayStartedEntry started) target = started.CardPlay.Target;
            else if (entry is CardPlayFinishedEntry) target = null;
        }
        return target;
    }
}

[HarmonyPatch(typeof(NCreature), "_Ready")]
public static class LilyReadyPatch
{
    public static void Postfix(NCreature __instance)
    {
        if (!LilyAnimationPatch.IsLilyCreature(__instance)) return;
        SpineHelper.PrepareLilyAnimation(__instance.Entity);

        // Animator 已启动待机，此处只初始化皮肤、侵蚀形态和伴随节点。
        LilyVisualsController.AttachIfNeeded(__instance);
    }
}
