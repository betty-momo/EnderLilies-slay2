using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content;

namespace EnderLilies.Scripts.Powers;

public class BorrowedTechniquePower : ModPowerTemplate
{
    private sealed class Data
    {
        public int TriggeredTurn = -1;
        public NetCombatCard? RetainedCard;
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        new[] { HoverTipFactory.FromKeyword(CardKeyword.Retain) };

    protected override object InitInternalData()
    {
        return new Data();
    }

    public override Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        var player = base.Owner.Player;
        var playerState = player?.PlayerCombatState;
        if (player == null
            || playerState == null
            || creator != player
            || card.Owner != player
            || card.Type == CardType.Status
            || card.Pile?.Type != PileType.Hand
            || base.CombatState.CurrentSide != base.Owner.Side)
        {
            return Task.CompletedTask;
        }

        var data = GetInternalData<Data>();
        if (data.TriggeredTurn == playerState.TurnNumber)
        {
            return Task.CompletedTask;
        }

        data.TriggeredTurn = playerState.TurnNumber;
        data.RetainedCard = NetCombatCard.FromModel(card);
        CardCmd.ApplySingleTurnRetain(card);
        Flash();
        return Task.CompletedTask;
    }

    public override Task AfterFlush(
        PlayerChoiceContext choiceContext,
        Player player,
        IReadOnlyCollection<CardModel> flushedCards,
        IReadOnlyCollection<CardModel> retainedCards)
    {
        if (player != base.Owner.Player)
        {
            return Task.CompletedTask;
        }

        var data = GetInternalData<Data>();
        if (data.RetainedCard is not NetCombatCard retainedKey)
        {
            return Task.CompletedTask;
        }

        CardModel? retainedCard = retainedCards.FirstOrDefault(
            card => NetCombatCard.FromModel(card) == retainedKey);
        data.RetainedCard = null;

        if (retainedCard != null)
        {
            retainedCard.EnergyCost.SetUntilPlayed(0);
            Flash();
        }

        return Task.CompletedTask;
    }
}
