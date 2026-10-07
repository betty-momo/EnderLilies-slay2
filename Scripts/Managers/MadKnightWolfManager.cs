using EnderLilies.Scripts.Relics;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Players;
using STS2RitsuLib.Utils;

namespace EnderLilies.Scripts.Managers;

public static class MadKnightWolfManager
{
    public const int DefaultStartingHp = 1;

    private static readonly SavedAttachedState<DullAmulet, int> DullSavedHp =
        new("mad_knight_wolf_starting_hp", () => DefaultStartingHp);

    private static readonly SavedAttachedState<PureAmulet, int> PureSavedHp =
        new("mad_knight_wolf_starting_hp", () => DefaultStartingHp);

    private static readonly SavedAttachedState<FullAmulet, int> FullSavedHp =
        new("mad_knight_wolf_starting_hp", () => DefaultStartingHp);

    private static readonly Dictionary<ulong, int> StartingHpThisCombat = new();

    public static int GetStartingHp(Player? player)
    {
        if (player == null) return DefaultStartingHp;

        if (StartingHpThisCombat.TryGetValue(player.NetId, out int currentCombatHp))
        {
            return ClampHp(currentCombatHp);
        }

        int startingHp = ConsumeNextStartingHp(player);
        StartingHpThisCombat[player.NetId] = startingHp;
        return startingHp;
    }

    public static void SetStartingHp(Player? player, int hp)
    {
        if (player == null) return;
        hp = ClampHp(hp);

        if (player.GetRelic<DullAmulet>() is { } dull)
        {
            dull.AssertMutable();
            DullSavedHp[dull] = hp;
            return;
        }

        if (player.GetRelic<PureAmulet>() is { } pure)
        {
            pure.AssertMutable();
            PureSavedHp[pure] = hp;
            return;
        }

        if (player.GetRelic<FullAmulet>() is { } full)
        {
            full.AssertMutable();
            FullSavedHp[full] = hp;
        }
    }

    public static void ClearPerCombatState()
    {
        StartingHpThisCombat.Clear();
    }

    private static int ConsumeNextStartingHp(Player player)
    {
        int hp = DefaultStartingHp;

        if (player.GetRelic<DullAmulet>() is { } dull)
        {
            hp = ClampHp(DullSavedHp[dull]);
            dull.AssertMutable();
            DullSavedHp[dull] = DefaultStartingHp;
            return hp;
        }

        if (player.GetRelic<PureAmulet>() is { } pure)
        {
            hp = ClampHp(PureSavedHp[pure]);
            pure.AssertMutable();
            PureSavedHp[pure] = DefaultStartingHp;
            return hp;
        }

        if (player.GetRelic<FullAmulet>() is { } full)
        {
            hp = ClampHp(FullSavedHp[full]);
            full.AssertMutable();
            FullSavedHp[full] = DefaultStartingHp;
        }

        return hp;
    }

    private static int ClampHp(int hp)
    {
        return hp < DefaultStartingHp ? DefaultStartingHp : hp;
    }
}
