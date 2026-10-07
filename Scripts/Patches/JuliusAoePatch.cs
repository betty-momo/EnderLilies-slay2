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
        typeof(IEnumerable<Creature>),
        typeof(decimal),
        typeof(ValueProp),
        typeof(Creature),
        typeof(CardModel),
        typeof(CardPlay)
    })]
public static class JuliusDirectCardDamagePatch
{
    public static void Prefix(
        ref IEnumerable<Creature>? targets,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (cardSource == null
            || targets == null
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

        var originalTargets = targets.ToList();
        if (originalTargets.Any(opponents.Contains))
        {
            targets = opponents;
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
