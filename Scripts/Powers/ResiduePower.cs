using System.Collections.Generic;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Relics;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;

namespace EnderLilies.Scripts.Powers;

public class ResiduePower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description, excludedKeys: new[] { "RESIDUE" });

    public override string CustomIconPath => "res://EnderLilies/images/powers/residue.png";
    public override string CustomBigIconPath => "res://EnderLilies/images/powers/residue.png";

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != base.Owner.Player) return;

        if (player == null)
        {
            await PowerCmd.Remove(this);
            return;
        }

        var pureAmulet = player.GetRelic<PureAmulet>();
        if (pureAmulet?.ShouldRetainResidueThisTurn(player) == true)
        {
            pureAmulet.Flash();
            return;
        }

        var eligible = LilyCard.CollectSpiritCards(player, handOnly: true);

        if (eligible.Count == 0)
        {
            LilyCombatMechanics.RecordResidueSpent(player, base.Amount);
            await PowerCmd.Remove(this);
            return;
        }

        int reinforceAmount = base.Amount;
        var rng = player.RunState.Rng.CombatCardSelection;
        var picked = rng.NextItem(eligible);

        bool reinforced = false;
        if (picked != null)
        {
            reinforced = await LilyCombatMechanics.ReinforceSpiritCard(
                picked,
                reinforceAmount,
                choiceContext);
        }

        LilyCombatMechanics.RecordResidueSpent(player, reinforceAmount);
        await PowerCmd.Remove(this);
        if (reinforced)
        {
            await SpiritContractPower.NotifyResidueSpentOnReinforcement(player, reinforceAmount, choiceContext);
        }
    }
}
