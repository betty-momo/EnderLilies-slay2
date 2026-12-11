using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Cards;

public sealed class SpiritContract : LilyCard
{
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    public SpiritContract() : base(2, CardType.Power, CardRarity.Rare, TargetType.AnyAlly)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // The Power can leave Play before the ally finishes choosing.
        var combat = CombatState;
        var receiver = cardPlay.Target?.Player;
        if (combat == null || receiver == null || receiver == Owner || receiver.Creature.IsDead
            || receiver.Creature.Side != Owner.Creature.Side) return;

        var selected = await CardSelectCmd.FromHand(
            choiceContext, receiver, new CardSelectorPrefs(SelectionScreenPrompt, 1), null, this);
        var card = selected.FirstOrDefault();
        if (CombatManager.Instance.IsOverOrEnding
            || card == null || card.Owner != receiver || card.Pile?.Type != PileType.Hand
            || card.CombatState != combat || Owner.Creature.CombatState != combat
            || receiver.Creature.IsDead || Owner.Creature.IsDead) return;

        await LilyCombatMechanics.AddSpiritKeyword(card, choiceContext);
        var contract = (SpiritContractPower)ModelDb.Power<SpiritContractPower>().ToMutable();
        contract.ContractCard = card;
        await PowerCmd.Apply(choiceContext, contract, Owner.Creature, 1, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
