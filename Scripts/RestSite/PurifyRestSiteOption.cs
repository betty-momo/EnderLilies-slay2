using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Relics;
using EnderLilies.Scripts.Vfx;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace EnderLilies.Scripts.RestSite;

/// <summary>
/// 火堆"净化"选项，对应一代 <c>PurifyOption</c> + <c>PurifyEffect</c>：
///   - 可用条件：<see cref="ErosionManager.Erosion"/> ≥ 10
///   - 选择后：<see cref="ErosionManager.ReduceErosion"/>(10)，并根据净化时的侵蚀档位给予奖励
///
/// 一代五档奖励（按净化前的 erosion 判定）：
///   tier ≥ 60 → DullAmulet 替换为 FullAmulet
///   tier ≥ 50 → 获得一个随机 Uncommon 遗物
///   tier ≥ 40 → 变幻一张牌并升级
///   tier ≥ 30 → 移除一张牌
///   tier ≥ 20 → 升级一张牌
///   tier ≥ 10 → 回复 25% 最大生命值
///
/// 挂入方式：由 <see cref="DullAmulet"/> 的
/// <c>TryModifyRestSiteOptions</c> 动态加入。
/// </summary>
public class PurifyRestSiteOption : RestSiteOption
{
    private static readonly HashSet<ulong> KeepRestSiteOpenPlayers = new();

    public override string OptionId => "PURIFY";

    public PurifyRestSiteOption(Player owner) : base(owner)
    {
    }

    public override async Task<bool> OnSelect()
    {
        // 记录净化前的侵蚀度（用来判定奖励档位）
        int tier = ErosionManager.GetErosion(base.Owner);
        if (tier < 10) return false;

        // 根据档位给予奖励
        if (tier >= 60)
        {
            // 最高档：DullAmulet → FullAmulet
            await RewardFullAmulet();
        }
        else if (tier >= 50)
        {
            // 获得一个随机 Uncommon 遗物
            await RewardRandomRelic();
        }
        else if (tier >= 40)
        {
            // 变幻一张牌并升级
            bool ok = await RewardTransformAndUpgrade();
            if (!ok) return false;
        }
        else if (tier >= 30)
        {
            // 移除一张牌
            bool ok = await RewardRemoveCard();
            if (!ok) return false;
        }
        else if (tier >= 20)
        {
            // 升级一张牌
            bool ok = await RewardUpgradeCard();
            if (!ok) return false;
        }
        else if (tier >= 10)
        {
            // 回复 25% 最大生命值
            await RewardHeal();
        }

        ErosionManager.ReduceErosion(base.Owner, 10);
        MarkKeepRestSiteOpen(base.Owner);
        GD.Print($"[EnderLilies] Purify selected; tier={tier}, erosion -> {ErosionManager.GetErosion(base.Owner)}");
        return true;
    }

    private static void MarkKeepRestSiteOpen(Player player)
    {
        KeepRestSiteOpenPlayers.Add(player.NetId);
    }

    internal static bool ConsumeKeepRestSiteOpen(Player player)
    {
        return KeepRestSiteOpenPlayers.Remove(player.NetId);
    }

    public override async Task DoLocalPostSelectVfx(CancellationToken ct = default)
    {
        await LilyVfx.PlayPurifyRestSiteVfx(base.Owner, ct);
    }

    // ── tier ≥ 60 ──────────────────────────────────────────────
    private async Task RewardFullAmulet()
    {
        var dullAmulet = base.Owner.GetRelic<DullAmulet>();
        if (dullAmulet != null)
        {
            var fullAmulet = ModelDb.Relic<FullAmulet>().ToMutable();
            await RelicCmd.Replace(dullAmulet, fullAmulet);
            GD.Print("[EnderLilies] DullAmulet → FullAmulet");
        }
        else
        {
            // 没有 DullAmulet 也给一个 FullAmulet
            await RelicCmd.Obtain<FullAmulet>(base.Owner);
            GD.Print("[EnderLilies] FullAmulet obtained (DullAmulet not found)");
        }
    }

    // ── tier ≥ 50 ──────────────────────────────────────────────
    private async Task RewardRandomRelic()
    {
        var relic = RelicFactory.PullNextRelicFromFront(base.Owner, RelicRarity.Uncommon).ToMutable();
        await RelicCmd.Obtain(relic, base.Owner);
        GD.Print($"[EnderLilies] Purify reward: relic {relic.Id}");
    }

    // ── tier ≥ 40 ──────────────────────────────────────────────
    private async Task<bool> RewardTransformAndUpgrade()
    {
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true
        };
        var selected = (await CardSelectCmd.FromDeckForTransformation(base.Owner, prefs)).ToList();
        if (!selected.Any()) return false;

        foreach (var card in selected)
        {
            var newCard = CardFactory.CreateRandomCardForTransform(card, isInCombat: false, base.Owner.RunState.Rng.Niche);
            CardCmd.Upgrade(newCard);
            await CardCmd.Transform(card, newCard);
            GD.Print($"[EnderLilies] Purify: transformed + upgraded → {newCard.Id}");
        }
        return true;
    }

    // ── tier ≥ 30 ──────────────────────────────────────────────
    private async Task<bool> RewardRemoveCard()
    {
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true
        };
        var selected = await CardSelectCmd.FromDeckForRemoval(base.Owner, prefs);
        if (!selected.Any()) return false;

        foreach (var card in selected)
        {
            await CardPileCmd.RemoveFromDeck(card);
            GD.Print($"[EnderLilies] Purify: removed {card.Id}");
        }
        return true;
    }

    // ── tier ≥ 20 ──────────────────────────────────────────────
    private async Task<bool> RewardUpgradeCard()
    {
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true
        };
        var selected = await CardSelectCmd.FromDeckForUpgrade(base.Owner, prefs);
        if (!selected.Any()) return false;

        foreach (var card in selected)
        {
            CardCmd.Upgrade(card, CardPreviewStyle.None);
            GD.Print($"[EnderLilies] Purify: upgraded {card.Id}");
        }
        return true;
    }

    // ── tier ≥ 10 ──────────────────────────────────────────────
    private async Task RewardHeal()
    {
        int maxHp = base.Owner.Creature.MaxHp;
        decimal healAmount = maxHp * 0.25m;
        await CreatureCmd.Heal(base.Owner.Creature, healAmount);
        GD.Print($"[EnderLilies] Purify: healed {healAmount} (25% of {maxHp})");
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.ShouldDisableRemainingRestSiteOptions))]
public static class PurifyRestSiteKeepOptionsPatch
{
    public static void Postfix(Player player, ref bool __result)
    {
        if (PurifyRestSiteOption.ConsumeKeepRestSiteOpen(player))
        {
            __result = false;
        }
    }
}
