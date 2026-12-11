using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using EnderLilies.Scripts.Cards;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Utils;

/// <summary>
/// Runtime Spirit strengthens direct beneficial effects, not localization fields.
/// Commands that write private state directly can use ModifyBenefit with their
/// actual recipient. Commands forwarding to patched game commands must not also
/// add the bonus. Native Spirit cards retain their OnApplyResidue rules.
/// </summary>
public static class SpiritReinforcement
{
    internal sealed record EffectScope(CardModel Card, int Bonus, bool IsPreview = false)
    {
        public volatile bool IsActive = true;
        internal bool IsVariablePreview { get; init; }
        internal decimal PreviewAdjustment { get; init; }
    }

    private static readonly AsyncLocal<EffectScope?> Scope = new();
    private delegate Task CardEffect(CardModel card, PlayerChoiceContext choiceContext, CardPlay cardPlay);
    private static readonly ConditionalWeakTable<Delegate, CardEffect> CardEffects = new();

    internal static EffectScope? Current
    {
        get => Scope.Value is { IsActive: true } scope ? scope : null;
        set => Scope.Value = value;
    }

    public static bool UsesEffectReinforcement(CardModel? card) =>
        card != null && card.IsMutable
        && card is not LilyCard { HasSpiritTag: true }
        && LilyCombatMechanics.IsSpiritCard(card);

    internal static async Task RunCardEffect(
        Delegate effect, CardModel card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var previousScope = Current;
        var scope = UsesEffectReinforcement(card)
            ? new EffectScope(card, LilyCombatMechanics.GetSpiritResidueBonus(card))
            : null;
        Current = scope;
        try
        {
            // An async before-listener cannot pass AsyncLocal changes back to
            // Ritsu's dispatcher. Establish the scope where OnPlay is invoked.
            var invoke = CardEffects.GetValue(effect, original => original.Target == null
                ? original.Method.CreateDelegate<CardEffect>()
                : original.Method.CreateDelegate<CardEffect>(original.Target));
            await invoke(card, choiceContext, cardPlay);
            if (scope != null) scope.IsActive = false;
            Current = null;
            await LilyCombatMechanics.NotifySpiritCardPlayed(card);
        }
        finally
        {
            if (scope != null) scope.IsActive = false;
            Current = previousScope;
        }
    }

    public static decimal ModifyBenefit(decimal amount, Creature recipient, CardModel? source = null)
    {
        var scope = Current;
        return scope is { IsPreview: false, Bonus: > 0 }
            && (source == null || source == scope.Card)
            && recipient.Side == scope.Card.Owner.Creature.Side
            && amount > 0m
            ? amount + scope.Bonus
            : amount;
    }

    internal static decimal ModifyDamage(decimal amount, Creature recipient, CardModel? source)
    {
        var scope = Current;
        return scope is { Bonus: > 0 }
            && source == scope.Card
            && recipient.Side != scope.Card.Owner.Creature.Side
            && amount > 0m
            ? amount + scope.Bonus
            : amount;
    }

    internal static decimal ModifyPower(
        decimal amount, PowerModel power, Creature recipient, CardModel? source)
    {
        var scope = Current;
        if (scope == null || scope.Bonus <= 0 || source != scope.Card)
        {
            return amount;
        }

        return ReinforcedPowerAmount(amount, power, recipient.Side == scope.Card.Owner.Creature.Side, scope.Bonus);
    }

    internal static decimal ReinforcedPowerAmount(decimal amount, PowerModel power, bool friendly, int bonus)
    {
        if (bonus <= 0 || amount == 0m || power.StackType == PowerStackType.Single) return amount;
        var type = power.GetTypeForAmount(amount);
        return (friendly && type == PowerType.Buff || !friendly && type == PowerType.Debuff)
            ? amount + Math.Sign(amount) * bonus
            : amount;
    }
}
