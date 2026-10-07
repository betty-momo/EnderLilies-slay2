using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Utils;

public static class GuardianSummonHelper
{
    private const int GuardianSlotCount = 3;

    public static async Task EnsureGuardianSlots(PlayerChoiceContext context, Player? player)
    {
        if (player?.PlayerCombatState == null) return;

        var orbQueue = player.PlayerCombatState.OrbQueue;
        if (orbQueue.Capacity < GuardianSlotCount)
        {
            await OrbCmd.AddSlots(player, GuardianSlotCount - orbQueue.Capacity);
        }
    }
}
