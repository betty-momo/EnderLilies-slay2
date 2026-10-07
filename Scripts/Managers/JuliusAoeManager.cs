using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Managers;

public static class JuliusAoeManager
{
    private sealed class Marker;

    private static readonly ConditionalWeakTable<CardPlay, Marker> MarkedCardPlays = new();

    public static void Mark(CardPlay cardPlay)
    {
        MarkedCardPlays.GetValue(cardPlay, static _ => new Marker());
    }

    public static bool ShouldExpand(CardPlay? cardPlay, CardModel? cardSource)
    {
        return cardPlay != null
            && cardSource != null
            && cardSource.Type == CardType.Attack
            && ReferenceEquals(cardPlay.Card, cardSource)
            && MarkedCardPlays.TryGetValue(cardPlay, out _);
    }

    public static void Unmark(CardPlay cardPlay)
    {
        MarkedCardPlays.Remove(cardPlay);
    }
}
