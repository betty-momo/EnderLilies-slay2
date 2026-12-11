using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Cards;

public sealed class SpiritInscription : LilyCard
{
    public SpiritInscription() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = base.Owner;
        var hand = PileType.Hand.GetPile(player).Cards;
        if (hand.Count == 0) return;

        var prefs = new CardSelectorPrefs(base.SelectionScreenPrompt, 1, 1);
        var selected = await CardSelectCmd.FromHand(
            choiceContext,
            player,
            prefs,
            card => !LilyCombatMechanics.IsSpiritCard(card),
            this);

        var target = selected.FirstOrDefault();
        if (target != null)
        {
            await LilyCombatMechanics.AddSpiritKeyword(target, choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
