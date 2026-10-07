using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Cards;

public class FinalRefrain : LilyCard
{
    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Draw", 2m)
    };

    public FinalRefrain() : base(-1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = base.Owner;
        int x = ResolveEnergyXValue();

        var hand = PileType.Hand.GetPile(player);
        if (hand.Cards.Count > 0)
        {
            await CardCmd.Discard(choiceContext, hand.Cards.ToList());
        }

        await CardPileCmd.Draw(choiceContext, x + base.DynamicVars["Draw"].IntValue, player);

        var selected = new List<CardModel>();
        int selectionCount = x + (base.IsUpgraded ? 1 : 0);
        if (selectionCount > 0)
        {
            selected = (await CardSelectCmd.FromHand(
                choiceContext,
                player,
                new CardSelectorPrefs(base.SelectionScreenPrompt, selectionCount),
                card => !card.Keywords.Contains(CardKeyword.Unplayable),
                this)).ToList();
        }

        var power = await PowerCmd.Apply<FinalRefrainPower>(
            choiceContext,
            player.Creature,
            1,
            player.Creature,
            this);
        if (power == null)
        {
            return;
        }

        power.SetSelectedCards(selected);
        foreach (var card in selected)
        {
            power.BeginAutoPlay(card);
            try
            {
                await CardCmd.AutoPlay(choiceContext, card, null);
            }
            finally
            {
                power.FinishAutoPlay(card);
            }
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Draw"].UpgradeValueBy(1m);
    }
}
