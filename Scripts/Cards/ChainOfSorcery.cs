using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Cards;

public class ChainOfSorcery : LilyCard
{
    public ChainOfSorcery() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = base.Owner;
        if (PileType.Hand.GetPile(player).Cards.Count >= 10) return;

        var candidates = PileType.Draw.GetPile(player).Cards
            .Concat(PileType.Discard.GetPile(player).Cards)
            .OfType<LilyCard>()
            .Where(c => c.HasSpiritTag)
            .Cast<CardModel>()
            .ToList();
        if (candidates.Count == 0) return;

        var prefs = new CardSelectorPrefs(base.SelectionScreenPrompt, 1, 1);
        var selected = await CardSelectCmd.FromSimpleGrid(choiceContext, candidates, player, prefs);
        var card = selected?.FirstOrDefault();
        if (card == null) return;

        card.AddKeyword(CardKeyword.Retain);
        await CardPileCmd.Add(card, PileType.Hand);
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
