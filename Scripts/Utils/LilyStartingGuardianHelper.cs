using System.Linq;
using EnderLilies.Scripts.Orbs;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Orbs;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Utils;

public static class LilyStartingGuardianHelper
{
    private const int GuardianSlotCount = 3;

    public static void SeedCombatInitialGuardians(CombatState state)
    {
        foreach (var player in state.Players)
        {
            if (player.Character is not LilyCharacter) continue;
            EnsureInitialBlackKnight(player);
        }
    }

    private static void EnsureInitialBlackKnight(Player player)
    {
        var orbQueue = player.PlayerCombatState?.OrbQueue;
        if (orbQueue == null) return;
        if (orbQueue.Orbs.Any(orb => orb is BlackKnightOrb)) return;

        if (orbQueue.Capacity < GuardianSlotCount)
        {
            orbQueue.AddCapacity(GuardianSlotCount - orbQueue.Capacity);
        }

        if (orbQueue.Orbs.Count >= orbQueue.Capacity)
        {
            if (orbQueue.Capacity >= OrbQueue.maxCapacity) return;
            orbQueue.AddCapacity(1);
        }

        var blackKnight = (BlackKnightOrb)ModelDb.Orb<BlackKnightOrb>().ToMutable();
        blackKnight.Owner = player;
        orbQueue.Insert(0, blackKnight);
    }
}
