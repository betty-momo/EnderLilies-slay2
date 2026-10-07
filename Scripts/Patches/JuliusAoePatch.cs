using System;
using System.Collections.Generic;
using System.Linq;
using EnderLilies.Scripts.Managers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Patches;

[HarmonyPatch(typeof(AttackCommand), nameof(AttackCommand.Targeting), typeof(Creature))]
public static class JuliusSingleTargetAttackPatch
{
    public static bool Prefix(AttackCommand __instance, Creature target, ref AttackCommand __result)
    {
        if (__instance.ModelSource is not CardModel cardSource
            || !JuliusAoeManager.ShouldExpand(__instance.CardPlay, cardSource))
        {
            return true;
        }

        ICombatState? combatState = cardSource.Owner.Creature.CombatState;
        if (combatState == null
            || !combatState.GetOpponentsOf(cardSource.Owner.Creature).Contains(target))
        {
            return true;
        }

        __result = __instance.TargetingAllOpponents(combatState);
        return false;
    }
}

[HarmonyPatch(
    typeof(AttackCommand),
    nameof(AttackCommand.TargetingRandomOpponents),
    typeof(ICombatState),
    typeof(bool))]
public static class JuliusRandomTargetAttackPatch
{
    public static bool Prefix(
        AttackCommand __instance,
        ICombatState combatState,
        ref AttackCommand __result)
    {
        if (__instance.ModelSource is not CardModel cardSource
            || !JuliusAoeManager.ShouldExpand(__instance.CardPlay, cardSource))
        {
            return true;
        }

        __result = __instance.TargetingAllOpponents(combatState);
        return false;
    }
}

[HarmonyPatch(
    typeof(CreatureCmd),
    nameof(CreatureCmd.Damage),
    new Type[]
    {
        typeof(PlayerChoiceContext),
        typeof(IEnumerable<DamageTargetData>),
        typeof(decimal),
        typeof(ValueProp),
        typeof(Creature),
        typeof(CardModel),
        typeof(CardPlay),
        typeof(ModifyDamageHookType)
    })]
public static class JuliusDirectCardDamagePatch
{
    [HarmonyPriority(Priority.High)]
    public static void Prefix(
        ref IEnumerable<DamageTargetData>? targetData,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (cardSource == null
            || targetData == null
            || !JuliusAoeManager.ShouldExpand(cardPlay, cardSource))
        {
            return;
        }

        ICombatState? combatState = cardSource.Owner.Creature.CombatState;
        if (combatState == null)
        {
            return;
        }

        var opponents = combatState.GetOpponentsOf(cardSource.Owner.Creature)
            .Where(enemy => enemy.IsHittable)
            .ToList();
        if (opponents.Count == 0)
        {
            return;
        }

        var originalTargets = targetData.ToList();
        targetData = originalTargets;
        int firstEnemy = originalTargets.FindIndex(data => opponents.Contains(data.target));
        if (firstEnemy >= 0)
        {
            // Keep each existing target's hit FX; copy the first enemy's FX to added targets.
            var template = originalTargets[firstEnemy];
            targetData = opponents.Select(enemy =>
            {
                int existing = originalTargets.FindIndex(data => data.target == enemy);
                return existing >= 0 ? originalTargets[existing] : template with { target = enemy };
            }).ToList();
        }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardPlayed))]
public static class JuliusCardPlayCleanupPatch
{
    public static void Prefix(CardPlay cardPlay)
    {
        JuliusAoeManager.Unmark(cardPlay);
    }
}
