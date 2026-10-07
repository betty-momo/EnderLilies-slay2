using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Compatibility;

public static class LilyPowerCmd
{
    public static Task<IReadOnlyList<T>> Apply<T>(
        IEnumerable<Creature> targets,
        decimal amount,
        Creature? applier,
        CardModel? cardSource,
        bool silent = false) where T : PowerModel
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Apply<T>(
            CreateChoiceContext(targets, applier, cardSource),
            targets,
            amount,
            applier,
            cardSource,
            silent);
    }

    public static Task<T?> Apply<T>(
        Creature target,
        decimal amount,
        Creature? applier,
        CardModel? cardSource,
        bool silent = false) where T : PowerModel
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Apply<T>(
            CreateChoiceContext(target, applier, cardSource),
            target,
            amount,
            applier,
            cardSource,
            silent);
    }

    public static Task Apply(
        PowerModel power,
        Creature target,
        decimal amount,
        Creature? applier,
        CardModel? cardSource,
        bool silent = false)
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Apply(
            CreateChoiceContext(target, applier, cardSource is null ? power : cardSource),
            power,
            target,
            amount,
            applier,
            cardSource,
            silent);
    }

    public static Task<IReadOnlyList<T>> Apply<T>(
        PlayerChoiceContext choiceContext,
        IEnumerable<Creature> targets,
        decimal amount,
        Creature? applier,
        CardModel? cardSource,
        bool silent = false) where T : PowerModel
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Apply<T>(choiceContext, targets, amount, applier, cardSource, silent);
    }

    public static Task<T?> Apply<T>(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        Creature? applier,
        CardModel? cardSource,
        bool silent = false) where T : PowerModel
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Apply<T>(choiceContext, target, amount, applier, cardSource, silent);
    }

    public static Task Apply(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        Creature target,
        decimal amount,
        Creature? applier,
        CardModel? cardSource,
        bool silent = false)
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Apply(choiceContext, power, target, amount, applier, cardSource, silent);
    }

    public static Task Remove<T>(Creature creature) where T : PowerModel
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Remove<T>(creature);
    }

    public static Task Remove(PowerModel? power)
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Remove(power);
    }

    private static PlayerChoiceContext CreateChoiceContext(
        IEnumerable<Creature> targets,
        Creature? applier,
        AbstractModel? source)
    {
        Creature? firstTarget = null;
        foreach (var target in targets)
        {
            firstTarget = target;
            break;
        }

        return CreateChoiceContext(firstTarget, applier, source);
    }

    private static PlayerChoiceContext CreateChoiceContext(
        Creature? target,
        Creature? applier,
        AbstractModel? source)
    {
        var combatState = target?.CombatState ?? applier?.CombatState;
        var owner = applier?.Player ?? target?.Player ?? LocalContext.GetMe(combatState) ?? combatState?.Players[0];
        var localId = LocalContext.NetId ?? owner?.NetId ?? 0UL;

        if (source != null && combatState != null)
        {
            return new HookPlayerChoiceContext(source, localId, combatState, GameActionType.Combat);
        }

        if (owner != null)
        {
            return new HookPlayerChoiceContext(owner, localId, GameActionType.Combat);
        }

        throw new System.InvalidOperationException("Cannot create a player choice context for a power command without an owner or combat state.");
    }
}
