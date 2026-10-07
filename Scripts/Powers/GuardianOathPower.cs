using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Powers;

public class GuardianOathPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (RemoveExhaustFromKnownGuardianCards())
        {
            Flash();
        }

        return Task.CompletedTask;
    }

    public override Task AfterCardEnteredCombat(CardModel card)
    {
        RemoveExhaustFromGuardianCard(card);
        return Task.CompletedTask;
    }

    public override Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        RemoveExhaustFromGuardianCard(card);
        return Task.CompletedTask;
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        RemoveExhaustFromGuardianCard(card);
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        RemoveExhaustFromGuardianCard(cardPlay.Card);
        return Task.CompletedTask;
    }

    private bool RemoveExhaustFromKnownGuardianCards()
    {
        var state = base.Owner.Player?.PlayerCombatState;
        if (state == null) return false;

        bool removedAny = false;
        foreach (var card in state.AllCards.ToList())
        {
            removedAny |= RemoveExhaustFromGuardianCard(card, flash: false);
        }

        return removedAny;
    }

    private bool RemoveExhaustFromGuardianCard(CardModel card, bool flash = true)
    {
        if (card.Owner != base.Owner.Player) return false;
        if (card is not LilyCard lilyCard || !lilyCard.IsGuardianCard) return false;
        if (!card.GetKeywordsWithSources(KeywordSources.Local).Contains(CardKeyword.Exhaust)) return false;

        CardCmd.RemoveKeyword(card, CardKeyword.Exhaust);
        if (flash)
        {
            Flash();
        }
        return true;
    }
}
