using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Powers;

public class EnderTruthPower : ModPowerTemplate
{
    private sealed class Data
    {
        public readonly HashSet<NetCombatCard> DiscountedCards = new();
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    protected override object InitInternalData()
    {
        return new Data();
    }

    public override Task AfterApplied(MegaCrit.Sts2.Core.Entities.Creatures.Creature? applier, CardModel? cardSource)
    {
        DiscountKnownSpiritCards();
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay cardPlay)
    {
        DiscountKnownSpiritCards();
        return Task.CompletedTask;
    }

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, MegaCrit.Sts2.Core.Entities.Players.Player player)
    {
        if (player == base.Owner.Player)
        {
            DiscountKnownSpiritCards();
        }
        return Task.CompletedTask;
    }

    private void DiscountKnownSpiritCards()
    {
        var player = base.Owner.Player;
        if (player == null || base.Amount <= 0) return;

        var data = GetInternalData<Data>();
        foreach (var card in LilyCard.CollectSpiritCards(player).Where(c => data.DiscountedCards.Add(NetCombatCard.FromModel(c))))
        {
            card.EnergyCost.AddThisCombat(-base.Amount);
        }
    }
}
