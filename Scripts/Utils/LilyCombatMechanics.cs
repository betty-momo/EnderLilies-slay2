using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Utils;

public static class LilyCombatMechanics
{
    private static readonly Dictionary<ulong, int> ResidueSpentByPlayer = new();
    private static readonly Dictionary<ulong, int> ResidueGeneratedByPlayer = new();
    private static readonly Dictionary<ulong, int> SiegridGeneratedCardsByPlayer = new();
    private static readonly Dictionary<NetCombatCard, int> TemporaryCostReductions = new();

    public static async Task ApplyFilth(
        Creature target,
        decimal amount,
        Creature? applier,
        CardModel? cardSource,
        PlayerChoiceContext? choiceContext = null)
    {
        int layers = (int)amount;
        if (layers <= 0) return;

        var torrent = applier?.GetPower<BlackTorrentPower>();
        if (torrent != null && torrent.Amount > 0 && applier != null && target.Side != applier.Side)
        {
            layers += torrent.Amount;
        }

        await PowerCmd.Apply<FilthPower>(target, layers, applier, cardSource);
        target.GetPower<FilthPower>()?.RefreshDescriptionValues();
        await WhitePriestessLegacyPower.NotifyFilthApplied(choiceContext, target, layers, applier);
    }

    public static void RecordResidueSpent(Player? player, int amount)
    {
        if (player == null || amount <= 0) return;
        ResidueSpentByPlayer[player.NetId] = GetResidueSpent(player) + amount;
    }

    public static async Task ApplyResidue(
        Creature target,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        int layers = (int)amount;
        if (layers > 0)
        {
            RecordResidueGenerated(target.Player, layers);
        }

        await PowerCmd.Apply<ResiduePower>(target, amount, applier, cardSource);
    }

    public static int GetCurrentResidueAmount(Player? player)
    {
        return player?.Creature?.GetPower<ResiduePower>()?.Amount ?? 0;
    }

    public static async Task<bool> ReinforceSpiritCard(
        LilyCard? card,
        int amount,
        PlayerChoiceContext context)
    {
        if (card == null || !card.HasSpiritTag || amount <= 0) return false;

        await card.ApplyResidue(amount, context);
        return true;
    }

    public static Task<bool> ReinforceSpiritCardWithCurrentResidue(
        LilyCard? card,
        PlayerChoiceContext context,
        Player? player)
    {
        return ReinforceSpiritCard(card, GetCurrentResidueAmount(player), context);
    }

    public static LilyCard? PickRandomSpiritCard(
        Player? player,
        bool handOnly = false,
        Func<LilyCard, bool>? predicate = null)
    {
        if (player == null) return null;

        var eligible = LilyCard.CollectSpiritCards(player, handOnly);
        if (predicate != null)
        {
            eligible = eligible.Where(predicate).ToList();
        }

        return eligible.Count > 0
            ? player.RunState.Rng.CombatCardSelection.NextItem(eligible)
            : null;
    }

    public static async Task<LilyCard?> ReinforceRandomSpiritCardWithCurrentResidue(
        PlayerChoiceContext context,
        Player? player,
        bool handOnly = false,
        Func<LilyCard, bool>? predicate = null)
    {
        var picked = PickRandomSpiritCard(player, handOnly, predicate);
        if (picked == null) return null;

        await ReinforceSpiritCardWithCurrentResidue(picked, context, player);
        return picked;
    }

    public static void RecordResidueGenerated(Player? player, int amount)
    {
        if (player == null || amount <= 0) return;
        ResidueGeneratedByPlayer[player.NetId] = GetResidueGenerated(player) + amount;
    }

    public static int GetResidueSpent(Player? player)
    {
        if (player == null) return 0;
        return ResidueSpentByPlayer.TryGetValue(player.NetId, out var value) ? value : 0;
    }

    public static int GetResidueGenerated(Player? player)
    {
        if (player == null) return 0;
        return ResidueGeneratedByPlayer.TryGetValue(player.NetId, out var value) ? value : 0;
    }

    public static void RecordSiegridGeneratedCard(Player? player, int amount = 1)
    {
        if (player == null || amount <= 0) return;
        SiegridGeneratedCardsByPlayer[player.NetId] = GetSiegridGeneratedCards(player) + amount;
    }

    public static int GetSiegridGeneratedCards(Player? player)
    {
        if (player == null) return 0;
        return SiegridGeneratedCardsByPlayer.TryGetValue(player.NetId, out var value) ? value : 0;
    }

    public static void RegisterTemporaryCostReduction(CardModel? card, int amount)
    {
        if (card == null || amount <= 0) return;

        var key = NetCombatCard.FromModel(card);
        TemporaryCostReductions[key] = TemporaryCostReductions.TryGetValue(key, out var current)
            ? current + amount
            : amount;

        card.EnergyCost.AddThisCombat(-amount);
    }

    public static void RestoreTemporaryCostReduction(CardModel? card)
    {
        if (card == null) return;

        var key = NetCombatCard.FromModel(card);
        if (!TemporaryCostReductions.Remove(key, out int amount)) return;

        card.EnergyCost.AddThisCombat(amount);
    }

    /// <summary>
    /// 在每场战斗开始时调用，清零所有 per-combat 计数。
    /// 由 <see cref="Entry"/> 订阅 <c>CombatManager.Instance.CombatSetUp</c> 触发。
    /// </summary>
    public static void ClearPerCombatState()
    {
        ResidueSpentByPlayer.Clear();
        ResidueGeneratedByPlayer.Clear();
        SiegridGeneratedCardsByPlayer.Clear();
        TemporaryCostReductions.Clear();
        MadKnightWolfManager.ClearPerCombatState();
    }
}
