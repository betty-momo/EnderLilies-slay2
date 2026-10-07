using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public class GuardianMemory : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("CostReduction", 1m)
    };

    public GuardianMemory() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = base.Owner;
        if (PileType.Hand.GetPile(player).Cards.Count >= 10) return;

        var exhaustPile = PileType.Exhaust.GetPile(player);
        if (exhaustPile.Cards.Count == 0) return;

        var prefs = new CardSelectorPrefs(base.SelectionScreenPrompt, 1, 1);
        var selected = await CardSelectCmd.FromSimpleGrid(choiceContext, exhaustPile.Cards, player, prefs);
        var card = selected?.FirstOrDefault();
        if (card == null) return;

        card.EnergyCost.AddThisCombat(-base.DynamicVars["CostReduction"].IntValue);
        await CardPileCmd.Add(card, PileType.Hand);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["CostReduction"].UpgradeValueBy(1m);
    }
}
