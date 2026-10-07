using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content;

namespace EnderLilies.Scripts.Powers;

public class LinkedWillsPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    public override async Task AfterOrbEvoked(
        PlayerChoiceContext choiceContext,
        OrbModel orb,
        IEnumerable<Creature> targets)
    {
        var player = base.Owner.Player;
        if (player == null
            || orb is not AbstractGuardianOrb sourceGuardian
            || orb.Owner != player)
        {
            return;
        }

        var otherGuardians = player.PlayerCombatState?.OrbQueue.Orbs
            .OfType<AbstractGuardianOrb>()
            .Where(guardian => !ReferenceEquals(guardian, sourceGuardian))
            .ToList();
        if (otherGuardians == null || otherGuardians.Count == 0) return;

        Flash();
        for (int i = 0; i < base.Amount; i++)
        {
            foreach (var guardian in otherGuardians)
            {
                await OrbCmd.Passive(choiceContext, guardian, null);
            }
        }
    }
}
