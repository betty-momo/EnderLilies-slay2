using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public sealed class BearSuffering : LilyCard
{
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];
    protected override IEnumerable<IHoverTip> RelatedCardHoverTips => [HoverTipFactory.FromCard<Contamination>()];

    public BearSuffering() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyAlly)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = CombatState;
        var receiver = cardPlay.Target?.Player;
        if (combat == null || receiver == null || receiver == Owner || receiver.Creature.IsDead
            || receiver.Creature.Side != Owner.Creature.Side) return;

        var candidates = PileType.Hand.GetPile(receiver).Cards
            .Where(card => card.Type is CardType.Status or CardType.Curse)
            .ToList();
        if (candidates.Count == 0) return;

        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 0, candidates.Count)
        {
            RequireManualConfirmation = true,
            Cancelable = true
        };
        var selected = (await CardSelectCmd.FromHand(
            choiceContext, receiver, prefs,
            card => card.Type is CardType.Status or CardType.Curse, this)).ToList();
        if (Owner.Creature.CombatState != combat || receiver.Creature.CombatState != combat) return;

        int exhaustedCount = 0;
        foreach (var card in selected)
        {
            if (card.Owner != receiver || card.Pile?.Type != PileType.Hand
                || card.Type is not (CardType.Status or CardType.Curse)) continue;

            var result = await CardCmd.Exhaust(choiceContext, card);
            if (result is { success: true, targetPile: PileType.Exhaust }) exhaustedCount++;
        }
        if (exhaustedCount == 0) return;

        var pollution = Enumerable.Range(0, exhaustedCount)
            .Select(_ => combat.CreateCard<Contamination>(Owner))
            .ToList();
        await MegaCrit.Sts2.Core.Commands.CardPileCmd.AddGeneratedCardsToCombat(pollution, PileType.Hand, Owner);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue * exhaustedCount, receiver);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1);
    }
}
