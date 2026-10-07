using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content;

namespace EnderLilies.Scripts.Powers;

public class FinalRefrainPower : ModPowerTemplate
{
    private sealed class Data
    {
        public readonly HashSet<NetCombatCard> SelectedCards = new();
        public NetCombatCard? ActiveCard;
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override bool IsVisibleInternal => false;
    public override bool ShouldPlayVfx => false;

    protected override object InitInternalData()
    {
        return new Data();
    }

    public void SetSelectedCards(IEnumerable<CardModel> cards)
    {
        var data = GetInternalData<Data>();
        foreach (var card in cards)
        {
            data.SelectedCards.Add(NetCombatCard.FromModel(card));
        }
    }

    public void BeginAutoPlay(CardModel card)
    {
        var key = NetCombatCard.FromModel(card);
        var data = GetInternalData<Data>();
        if (data.SelectedCards.Contains(key))
        {
            data.ActiveCard = key;
        }
    }

    public void FinishAutoPlay(CardModel card)
    {
        var key = NetCombatCard.FromModel(card);
        var data = GetInternalData<Data>();
        data.SelectedCards.Remove(key);
        if (data.ActiveCard is NetCombatCard active && active == key)
        {
            data.ActiveCard = null;
        }
    }

    public override bool ShouldPlay(CardModel card, AutoPlayType _)
    {
        if (card.Owner.Creature != base.Owner)
        {
            return true;
        }

        var key = NetCombatCard.FromModel(card);
        var data = GetInternalData<Data>();
        return data.ActiveCard is NetCombatCard active
            && active == key
            && data.SelectedCards.Contains(key);
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != base.Owner)
        {
            return Task.CompletedTask;
        }

        var key = NetCombatCard.FromModel(cardPlay.Card);
        var data = GetInternalData<Data>();
        data.SelectedCards.Remove(key);
        if (data.ActiveCard is NetCombatCard active && active == key)
        {
            data.ActiveCard = null;
        }

        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == base.Owner.Side)
        {
            await PowerCmd.Remove(this);
        }
    }
}
