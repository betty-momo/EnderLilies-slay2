using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content;

namespace EnderLilies.Scripts.Powers;

public class SoulResidencePower : ModPowerTemplate
{
    private sealed class Data
    {
        public int TriggeredTurn = -1;
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    protected override object InitInternalData()
    {
        return new Data();
    }

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card,
        bool isAutoPlay,
        ResourceInfo resources,
        CardLocation location)
    {
        int? turnNumber = base.Owner.Player?.PlayerCombatState?.TurnNumber;
        if (!IsEligible(card)
            || turnNumber == null
            || GetInternalData<Data>().TriggeredTurn == turnNumber.Value)
        {
            return location;
        }

        location.pileType = PileType.Hand;
        location.position = CardPilePosition.Top;
        return location;
    }

    public override Task AfterModifyingCardPlayResultLocation(CardModel card, CardLocation cardLocation)
    {
        if (card.Owner.Creature == base.Owner && cardLocation.pileType == PileType.Hand)
        {
            int? turnNumber = base.Owner.Player?.PlayerCombatState?.TurnNumber;
            if (turnNumber != null)
            {
                GetInternalData<Data>().TriggeredTurn = turnNumber.Value;
            }
            Flash();
        }

        return Task.CompletedTask;
    }

    private bool IsEligible(CardModel card)
    {
        return card.Owner.Creature == base.Owner
            && !card.IsDupe
            && LilyCombatMechanics.IsSpiritCard(card)
            && LilyCombatMechanics.GetSpiritResidueBonus(card) > 0;
    }
}
