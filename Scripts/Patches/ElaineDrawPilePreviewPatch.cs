using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EnderLilies.Scripts.Orbs;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;

namespace EnderLilies.Scripts.Patches;

[HarmonyPatch(typeof(NCardPileScreen), "OnPileContentsChanged")]
public static class ElaineDrawPilePreviewPatch
{
    private static readonly FieldInfo? GridField =
        typeof(NCardPileScreen).GetField("_grid", BindingFlags.NonPublic | BindingFlags.Instance);

    private static bool _isRefreshing;

    public static void Postfix(NCardPileScreen __instance)
    {
        if (_isRefreshing) return;
        if (__instance.Pile.Type != PileType.Draw) return;
        if (!HasElaineGuardian(__instance.Pile)) return;
        if (GridField?.GetValue(__instance) is not NCardGrid grid) return;

        try
        {
            _isRefreshing = true;
            grid.SetCards(
                __instance.Pile.Cards.ToList(),
                __instance.Pile.Type,
                new List<SortingOrders> { SortingOrders.Ascending });
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private static bool HasElaineGuardian(CardPile pile)
    {
        var player = pile.Cards.FirstOrDefault()?.Owner;
        return player?.PlayerCombatState?.OrbQueue.Orbs.Any(o => o is BlackWitchElaineOrb) == true;
    }
}
