using System.Collections.Generic;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Powers;

public class WhitePriestessLegacyPower : ModPowerTemplate
{
    public const int FilthThreshold = 20;
    private const int TemporaryCostDiscount = 99;

    private sealed class Data
    {
        public int PendingFilth;
        public int PendingDraws;
        public readonly HashSet<NetCombatCard> FreeUntilPlayed = new();
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    protected override object InitInternalData()
    {
        return new Data();
    }

    public static async Task NotifyFilthApplied(
        PlayerChoiceContext? context,
        Creature target,
        int layers,
        Creature? applier)
    {
        if (layers <= 0 || applier == null) return;
        if (target.Side == applier.Side) return;

        var legacy = applier.GetPower<WhitePriestessLegacyPower>();
        if (legacy == null || legacy.Amount <= 0) return;

        await legacy.RecordFilthApplied(context, layers);
    }

    public static async Task NotifySpiritCardReinforced(CardModel card)
    {
        if (!LilyCombatMechanics.IsSpiritCard(card)) return;

        var owner = card.Owner?.Creature;
        var legacy = owner?.GetPower<WhitePriestessLegacyPower>();
        if (legacy != null)
        {
            legacy.MakeFreeUntilPlayed(card);
        }

        await Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != base.Owner.Player) return;
        await FlushPendingDraws(choiceContext);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay cardPlay)
    {
        RestoreCostIfNeeded(cardPlay.Card);
        await FlushPendingDraws(context);
    }

    private async Task RecordFilthApplied(PlayerChoiceContext? context, int layers)
    {
        var data = GetInternalData<Data>();
        data.PendingFilth += layers;

        int thresholds = data.PendingFilth / FilthThreshold;
        if (thresholds <= 0) return;

        data.PendingFilth %= FilthThreshold;
        data.PendingDraws += thresholds * base.Amount;

        if (context != null)
        {
            await FlushPendingDraws(context);
        }
    }

    private async Task FlushPendingDraws(PlayerChoiceContext context)
    {
        var data = GetInternalData<Data>();
        if (data.PendingDraws <= 0) return;

        var player = base.Owner.Player;
        if (player == null) return;

        int draws = data.PendingDraws;
        data.PendingDraws = 0;
        Flash();
        await CardPileCmd.Draw(context, draws, player);
    }

    private void MakeFreeUntilPlayed(CardModel card)
    {
        if (card.Owner?.Creature != base.Owner) return;

        var data = GetInternalData<Data>();
        var key = NetCombatCard.FromModel(card);
        if (!data.FreeUntilPlayed.Add(key)) return;

        card.EnergyCost.AddThisCombat(-TemporaryCostDiscount);
        Flash();
    }

    private void RestoreCostIfNeeded(CardModel card)
    {
        var data = GetInternalData<Data>();
        var key = NetCombatCard.FromModel(card);
        if (!data.FreeUntilPlayed.Remove(key)) return;

        card.EnergyCost.AddThisCombat(TemporaryCostDiscount);
    }
}
