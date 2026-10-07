using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Compatibility;

public static class LilyCardPileCmd
{
    public static Task<CardPileAddResult> AddGeneratedCardToCombat(
        CardModel card,
        PileType newPileType,
        bool addedByPlayer,
        CardPilePosition position = CardPilePosition.Bottom)
    {
        return MegaCrit.Sts2.Core.Commands.CardPileCmd.AddGeneratedCardToCombat(
            card,
            newPileType,
            ResolveCreator(card),
            position);
    }

    public static Task<IReadOnlyList<CardPileAddResult>> AddGeneratedCardsToCombat(
        IEnumerable<CardModel> cards,
        PileType newPileType,
        bool addedByPlayer,
        CardPilePosition position = CardPilePosition.Bottom)
    {
        var cardList = cards is IReadOnlyList<CardModel> list ? list : new List<CardModel>(cards);
        return MegaCrit.Sts2.Core.Commands.CardPileCmd.AddGeneratedCardsToCombat(
            cardList,
            newPileType,
            ResolveCreator(cardList.Count > 0 ? cardList[0] : null),
            position);
    }

    public static Task<CardPileAddResult> Add(
        CardModel card,
        PileType newPileType,
        CardPilePosition position = CardPilePosition.Bottom,
        AbstractModel? source = null,
        bool skipVisuals = false)
    {
        return MegaCrit.Sts2.Core.Commands.CardPileCmd.Add(card, newPileType, position, source, skipVisuals);
    }

    public static Task<CardPileAddResult> Add(
        CardModel card,
        CardPile newPile,
        CardPilePosition position = CardPilePosition.Bottom,
        AbstractModel? source = null,
        bool skipVisuals = false)
    {
        return MegaCrit.Sts2.Core.Commands.CardPileCmd.Add(card, newPile, position, source, skipVisuals);
    }

    public static Task<IReadOnlyList<CardPileAddResult>> Add(
        IEnumerable<CardModel> cards,
        PileType newPileType,
        CardPilePosition position = CardPilePosition.Bottom,
        AbstractModel? source = null,
        bool skipVisuals = false)
    {
        return MegaCrit.Sts2.Core.Commands.CardPileCmd.Add(cards, newPileType, position, source, skipVisuals);
    }

    public static Task<IEnumerable<CardModel>> Draw(
        PlayerChoiceContext choiceContext,
        decimal amount,
        Player player,
        bool fast = false)
    {
        return MegaCrit.Sts2.Core.Commands.CardPileCmd.Draw(choiceContext, amount, player, fast);
    }

    public static Task RemoveFromDeck(CardModel card)
    {
        return MegaCrit.Sts2.Core.Commands.CardPileCmd.RemoveFromDeck(card);
    }

    private static Player ResolveCreator(CardModel? card)
    {
        return card?.Owner ?? throw new System.InvalidOperationException("Generated combat card must have an owner.");
    }
}
