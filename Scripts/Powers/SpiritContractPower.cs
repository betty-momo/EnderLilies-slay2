using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content;

namespace EnderLilies.Scripts.Powers;

public sealed class SpiritContractPower : ModPowerTemplate
{
    private CardModel? _contractCard;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;
    public override string CustomIconPath => "res://EnderLilies/images/powers/residue.png";
    public override string CustomBigIconPath => CustomIconPath;

    public CardModel? ContractCard
    {
        get => _contractCard;
        set
        {
            AssertMutable();
            _contractCard = value;
        }
    }

    protected override IEnumerable<IHoverTip> AdditionalHoverTips
    {
        get
        {
            foreach (var tip in LilyKeywordHoverTips.FromDescription(Description)) yield return tip;
            if (ContractCard != null) yield return HoverTipFactory.FromCard(ContractCard);
        }
    }

    // Called only after Residue was spent on reinforcement, never by free or mirrored reinforcement.
    public static async Task NotifyResidueSpentOnReinforcement(
        Player player, int amount, PlayerChoiceContext context)
    {
        if (amount <= 0 || CombatManager.Instance.IsOverOrEnding) return;

        var contracts = player.Creature.Powers.OfType<SpiritContractPower>().ToArray();
        foreach (var contract in contracts)
        {
            var card = contract.ContractCard;
            if (CombatManager.Instance.IsOverOrEnding) break;
            if (player.Creature.IsDead || !player.Creature.Powers.Contains(contract)
                || card == null || card.Owner.Creature.IsDead || card.Owner == player
                || card.Pile?.IsCombatPile != true || card.CombatState != contract.CombatState) continue;

            contract.Flash();
            await LilyCombatMechanics.ReinforceSpiritCard(card, amount, context);
        }
    }
}
