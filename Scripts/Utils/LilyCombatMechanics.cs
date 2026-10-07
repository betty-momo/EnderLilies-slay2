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
using STS2RitsuLib.Keywords;
using STS2RitsuLib.Utils;

namespace EnderLilies.Scripts.Utils;

public static class LilyCombatMechanics
{
    public const string SpiritKeywordId = "ENDER_LILIES_KEYWORD_SPIRIT";

    private static readonly SavedAttachedState<CardModel, int> SpiritResidueBonus =
        new("enderlilies_spirit_residue_bonus", () => 0);
    private static readonly Dictionary<ulong, int> ResidueSpentByPlayer = new();
    private static readonly Dictionary<ulong, int> ResidueGeneratedByPlayer = new();
    private static readonly Dictionary<ulong, int> SiegridGeneratedCardsByPlayer = new();
    private static readonly Dictionary<NetCombatCard, int> TemporaryCostReductions = new();

    public static bool IsSpiritCard(CardModel? card)
    {
        return card is LilyCard { HasSpiritTag: true }
            || card?.HasModKeyword(SpiritKeywordId) == true;
    }

    public static Task<bool> AddSpiritKeyword(
        CardModel? card,
        PlayerChoiceContext context)
    {
        if (card == null || IsSpiritCard(card)) return Task.FromResult(false);

        card.AddModKeyword(SpiritKeywordId);
        SpiritResidueBonus[card] = 0;
        return Task.FromResult(true);
    }

    public static int GetSpiritResidueBonus(CardModel? card)
    {
        if (card is LilyCard { HasSpiritTag: true } lilyCard) return lilyCard.ResidueBonus;
        return card != null ? SpiritResidueBonus.GetValueOrDefault(card) : 0;
    }
    
    // 提前初始化外部卡牌的魂灵强化持久化状态
    public static void InitializeSpiritState() => _ = SpiritResidueBonus;

    public static void CopySpiritReinforcement(CardModel original, CardModel clone)
    {
        if (SpiritResidueBonus.TryGetValue(original, out int amount))
            SpiritResidueBonus[clone] = amount;
    }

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

    public static int GetCurrentResidueReinforcementAmount(Player? player)
    {
        return Math.Max(1, GetCurrentResidueAmount(player));
    }

    public static async Task<bool> ReinforceSpiritCard(
        CardModel? card,
        int amount,
        PlayerChoiceContext context)
    {
        if (card == null || !IsSpiritCard(card) || amount <= 0) return false;

        if (card is LilyCard { HasSpiritTag: true } lilyCard)
        {
            await lilyCard.ApplyResidue(amount, context);
            return true;
        }

        card.AssertMutable();
        SpiritResidueBonus[card] = checked(GetSpiritResidueBonus(card) + amount);
        await WhitePriestessLegacyPower.NotifySpiritCardReinforced(card);
        await TriggerSoulEvocationOnResidue(card, context);
        card.InvokeExecutionFinished();
        return true;
    }

    public static async Task NotifySpiritCardPlayed(CardModel card)
    {
        if (!IsSpiritCard(card) || card is LilyCard { HasSpiritTag: true }) return;

        var creature = card.Owner?.Creature;
        if (creature == null || creature.IsDead || GetSpiritResidueBonus(card) != 0) return;

        await ApplyResidue(creature, 1m, creature, card);
    }

    public static Task<bool> ReinforceSpiritCardWithCurrentResidue(
        CardModel? card,
        PlayerChoiceContext context,
        Player? player)
    {
        return ReinforceSpiritCard(card, GetCurrentResidueReinforcementAmount(player), context);
    }

    public static CardModel? PickRandomSpiritCard(
        Player? player,
        bool handOnly = false,
        Func<CardModel, bool>? predicate = null)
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

    public static async Task<CardModel?> ReinforceRandomSpiritCardWithCurrentResidue(
        PlayerChoiceContext context,
        Player? player,
        bool handOnly = false,
        Func<CardModel, bool>? predicate = null)
    {
        var picked = PickRandomSpiritCard(player, handOnly, predicate);
        if (picked == null) return null;

        bool reinforced = await ReinforceSpiritCardWithCurrentResidue(picked, context, player);
        return reinforced ? picked : null;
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

    private static async Task TriggerSoulEvocationOnResidue(
        CardModel card,
        PlayerChoiceContext context)
    {
        var creature = card.Owner?.Creature;
        if (creature == null || creature.Player == null) return;
        if (!creature.HasPower<SoulEvocationPower>()) return;

        var soul = creature.GetPower<SoulEvocationPower>();
        if (soul == null || soul.Amount <= 0) return;

        await CardPileCmd.Draw(context, soul.Amount, creature.Player);
    }
}
