using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Relics;
using EnderLilies.Scripts.Vfx;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace EnderLilies.Scripts.RestSite;

/// <summary>
/// 火堆"净化"选项：
///   - 可用条件：<see cref="ErosionManager.Erosion"/> ≥ 10
///   - 选择后：消耗当前**全部**侵蚀；按消耗前的侵蚀值落入的最高档位给予奖励（仅给一档）
///
/// 六档奖励（按消耗前的 erosion 判定，取最高匹配档）：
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
    internal const string IconPath = "res://EnderLilies/images/ui/rest_site/option_purify.png";

    private static readonly HashSet<ulong> KeepRestSiteOpenPlayers = new();

    public override string OptionId => "PURIFY";

    public override IEnumerable<string> AssetPaths => new[] { IconPath };

    public override LocString Description
    {
        get
        {
            int erosion = ErosionManager.GetErosion(base.Owner);
            var description = new LocString("rest_site_ui", IsEnabled ? "OPTION_PURIFY.description" : "OPTION_PURIFY.descriptionDisabled");
            description.Add("Erosion", erosion);
            description.Add("MaxErosion", ErosionManager.MaxErosion);
            description.Add("Effect", CreateCurrentEffectDescription(erosion));
            return description;
        }
    }

    public override bool IsEnabled => ErosionManager.GetErosion(base.Owner) >= 10;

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

        // 消耗当前全部侵蚀
        ErosionManager.ReduceErosion(base.Owner, tier);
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

    /// <summary>
    /// 新 run 开始时清空残留标记。某些时序下（联机另一端视角、火堆钩子未触发）
    /// Mark 后可能没被 Consume，否则会跨 run 残留。由 <see cref="Patches.RunStartResetPatch"/> 调用。
    /// </summary>
    internal static void ResetKeepRestSiteOpen()
    {
        KeepRestSiteOpenPlayers.Clear();
    }

    private LocString CreateCurrentEffectDescription(int erosion)
    {
        var effect = new LocString("rest_site_ui", GetCurrentEffectKey(erosion));
        effect.Add("Heal", GetHealAmount());
        return effect;
    }

    private static string GetCurrentEffectKey(int erosion)
    {
        if (erosion >= 60) return "OPTION_PURIFY.currentEffect.fullAmulet";
        if (erosion >= 50) return "OPTION_PURIFY.currentEffect.randomRelic";
        if (erosion >= 40) return "OPTION_PURIFY.currentEffect.transformUpgrade";
        if (erosion >= 30) return "OPTION_PURIFY.currentEffect.remove";
        if (erosion >= 20) return "OPTION_PURIFY.currentEffect.upgrade";
        if (erosion >= 10) return "OPTION_PURIFY.currentEffect.heal";
        return "OPTION_PURIFY.currentEffect.none";
    }

    private decimal GetHealAmount()
    {
        return base.Owner.Creature.MaxHp * 0.25m;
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

        // 把当前奥义槽/侵蚀迁移到新吊坠，SL 持久化不断档。
        // （侵蚀随后会被 OnSelect 的 ReduceErosion 清零并再次写回，这里写的是过渡值。）
        var installed = base.Owner.GetRelic<FullAmulet>();
        if (installed != null)
        {
            installed.SetSavedUltimateGauge(UltimateManager.GetGauge(base.Owner));
            installed.SetSavedErosion(ErosionManager.GetErosion(base.Owner));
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
        decimal healAmount = GetHealAmount();
        await CreatureCmd.Heal(base.Owner.Creature, healAmount);
        GD.Print($"[EnderLilies] Purify: healed {healAmount} (25% of {maxHp})");
    }
}

[HarmonyPatch(typeof(RestSiteOption), "get_Icon")]
public static class PurifyRestSiteIconPatch
{
    public static bool Prefix(RestSiteOption __instance, ref Texture2D __result)
    {
        if (__instance is not PurifyRestSiteOption) return true;

        if (!ResourceLoader.Exists(PurifyRestSiteOption.IconPath))
        {
            GD.PrintErr($"[EnderLilies] Purify rest site icon missing: {PurifyRestSiteOption.IconPath}");
            __result = null!;
            return false;
        }

        __result = PreloadManager.Cache.GetTexture2D(PurifyRestSiteOption.IconPath);
        return false;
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
