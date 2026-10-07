using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace EnderLilies.Scripts.Powers;

public class PriestessFormPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner?.Creature != base.Owner) return;
        if (cardPlay.Card is PriestessForm) return;
        if (base.Amount <= 0) return;

        if (cardPlay.Card is LilyCard lilyCard && lilyCard.HasSpiritTag)
        {
            Flash();
            await LilyCombatMechanics.ReinforceSpiritCardWithCurrentResidue(
                lilyCard,
                context,
                cardPlay.Card.Owner);
            return;
        }

        Flash();
        CardCmd.Upgrade(cardPlay.Card);
        UpgradeHand(cardPlay.Card.Owner, upgradeAll: base.Amount >= 2);
    }

    private void UpgradeHand(MegaCrit.Sts2.Core.Entities.Players.Player player, bool upgradeAll)
    {
        var upgradableCards = PileType.Hand.GetPile(player).Cards
            .Where(c => c.IsUpgradable)
            .ToList();

        if (upgradableCards.Count == 0) return;

        if (upgradeAll)
        {
            CardCmd.Upgrade(upgradableCards, CardPreviewStyle.HorizontalLayout);
            return;
        }

        var picked = player.RunState.Rng.CombatCardSelection.NextItem(upgradableCards);
        if (picked != null)
        {
            CardCmd.Upgrade(picked);
        }
    }
}
