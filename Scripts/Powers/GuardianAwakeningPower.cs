using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;

namespace EnderLilies.Scripts.Powers;

public class GuardianAwakeningPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    // Keep each card's payload separate: 1 for draw, 2 for draw and energy.
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player != base.Owner.Player) return count;

        int guardians = player.PlayerCombatState?.OrbQueue.Orbs.OfType<AbstractGuardianOrb>().Count() ?? 0;
        return count + guardians;
    }

    public override Task AfterModifyingHandDraw()
    {
        Flash();
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != base.Owner.Player) return;

        int guardians = player.PlayerCombatState?.OrbQueue.Orbs.OfType<AbstractGuardianOrb>().Count() ?? 0;
        if (guardians <= 0) return;

        int energyGain = base.Amount - 1;
        if (energyGain > 0)
        {
            Flash();
            await PlayerCmd.GainEnergy(energyGain, player);
        }
    }
}
