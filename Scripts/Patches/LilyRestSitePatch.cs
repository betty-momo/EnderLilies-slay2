using System;
using EnderLilies.Scripts.Utils;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Events.Custom;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;

namespace EnderLilies.Scripts.Patches;

// ============================================================================
// 商店 & 火堆 Spine 动画接管
// ============================================================================
//
// 自定义商店视觉会把 tscn 根 Node2D 包进 NMerchantCharacter 作为子节点，
// 导致节点树变成：
//   NMerchantCharacter → LilyMerchant(Node2D) → SpineSprite
// 原版 PlayAnimation 侧的 MegaSpineBinding 路径可能拿到 Node2D 而不是 SpineSprite，
// 因此这里对 Lily spine 自行播放动画。
//
// 修复策略：
//   • PlayAnimation Prefix 返回 false 跳过原方法（阻止 MegaSpineBinding 崩溃），
//     自行通过 Spine API 播放动画。
//   • _Ready Postfix 作为后备，确保皮肤一定被装上。
// ============================================================================

// ============================================================================
// PlayAnimation — 完全接管莉莉的商店动画播放，跳过原方法避免崩溃
// ============================================================================
[HarmonyPatch(typeof(NMerchantCharacter), nameof(NMerchantCharacter.PlayAnimation))]
public static class NMerchantCharacterAnimFallbackPatch
{
    /// <summary>
    /// Prefix 返回 false 时 Harmony 跳过原方法 + 所有 Postfix，
    /// 彻底避免错误的 MegaSpineBinding 路径触发崩溃。
    /// </summary>
    public static bool Prefix(NMerchantCharacter __instance, string anim, bool loop)
    {
        var spine = FindSpineSpriteRecursive(__instance, depth: 0);
        if (spine == null || !IsLilySpine(spine))
            return true; // 非莉莉角色，走原版逻辑

        // 映射原版动画名到 Lily spine 真实动画
        string actualAnim = MapLilyAnimation(anim);

        try
        {
            SpineHelper.SetupSkinIfNeeded(spine);
            var animState = spine.Call("get_animation_state").As<GodotObject>();
            animState?.Call("set_animation", actualAnim, loop, 0);
            GD.Print($"[EnderLilies] Merchant PlayAnimation intercepted: {anim} -> {actualAnim}");
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] Merchant PlayAnimation({anim}->{actualAnim}) failed: {e.Message}");
        }

        return false; // 跳过原方法
    }

    /// <summary>检查 SpineSprite 的 skeleton data 里是否包含 p0001_Lily skin。</summary>
    internal static bool IsLilySpine(Node2D spine)
    {
        try
        {
            var dataRes = spine.Get("skeleton_data_res").As<Resource>();
            var path = dataRes?.ResourcePath;
            if (path?.Contains("EnderLilies/spine/lily_spine_data.tres", StringComparison.OrdinalIgnoreCase) == true
                || path?.Contains("EnderLilies/spine/lily_erosion/", StringComparison.OrdinalIgnoreCase) == true)
            {
                return true;
            }

            var skeleton = spine.Call("get_skeleton").As<GodotObject>();
            var skeletonData = skeleton?.Call("get_data").As<GodotObject>();
            for (int i = 1; i <= 6; i++)
            {
                var skin = skeletonData?.Call("find_skin", $"p000{i}_Lily").As<GodotObject>();
                if (skin != null) return true;
            }
            return false;
        }
        catch { return false; }
    }

    internal static string MapLilyAnimation(string anim)
    {
        return anim switch
        {
            "relaxed_loop" => "EVENTS/sit_loop",
            "die" => "REACTION/death",
            _ => anim
        };
    }

    /// <summary>
    /// 自定义视觉链路把 tscn 根 Node2D 作为子节点挂进 wrapper，
    /// 所以 SpineSprite 不在直接子节点里。递归下钻最多 4 层。
    /// </summary>
    internal static Node2D? FindSpineSpriteRecursive(Node root, int depth)
    {
        if (depth > 4) return null;
        foreach (var child in root.GetChildren())
        {
            if (child is Node2D n2d && n2d.HasMethod("get_skeleton"))
            {
                return n2d;
            }
            var deeper = FindSpineSpriteRecursive(child, depth + 1);
            if (deeper != null) return deeper;
        }
        return null;
    }
}

// ============================================================================
// _Ready Postfix — 后备保险：确保皮肤被装上（即使 PlayAnimation 未被调用）
// ============================================================================
[HarmonyPatch(typeof(NMerchantCharacter), "_Ready")]
public static class NMerchantCharacterReadyPatch
{
    public static bool Prefix(NMerchantCharacter __instance)
    {
        try
        {
            var spine = NMerchantCharacterAnimFallbackPatch.FindSpineSpriteRecursive(__instance, depth: 0);
            if (spine == null || !NMerchantCharacterAnimFallbackPatch.IsLilySpine(spine)) return true;

            SpineHelper.SetupSkinIfNeeded(spine);
            var animState = spine.Call("get_animation_state").As<GodotObject>();
            animState?.Call("set_animation", "EVENTS/sit_loop", true, 0);
            GD.Print($"[EnderLilies] Merchant _Ready intercepted for Lily '{__instance.Name}'.");
            return false;
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] Merchant _Ready prefix exception: {e.Message}\n{e.StackTrace}");
            return true;
        }
    }
}

[HarmonyPatch(typeof(NFakeMerchant), "StartCharacterAnimation")]
public static class NFakeMerchantLilyCharacterAnimPatch
{
    public static bool Prefix(NCreatureVisuals visuals)
    {
        if (visuals == null) return true;

        var spine = TryGetCreatureVisualsSpine(visuals);

        if (spine == null) return true;
        if (!NMerchantCharacterAnimFallbackPatch.IsLilySpine(spine)) return true;

        try
        {
            SpineHelper.SetupSkinIfNeeded(spine);
            var animState = spine.Call("get_animation_state").As<GodotObject>();
            animState?.Call("set_animation", "locomotion/idle", true, 0);
            GD.Print("[EnderLilies] FakeMerchant Lily visual initialized with locomotion/idle.");
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] FakeMerchant Lily animation fallback failed: {e.Message}");
        }

        return false;
    }

    private static Node2D? TryGetCreatureVisualsSpine(NCreatureVisuals visuals)
    {
        try
        {
            if (visuals.SpineBody?.BoundObject is Node2D spineBody)
                return spineBody;
        }
        catch
        {
            // Fall through to node lookup below. Some visuals may not have run _Ready yet.
        }

        try
        {
            var spine = visuals.GetNodeOrNull<Node2D>("%Visuals");
            if (spine != null && spine.HasMethod("get_skeleton"))
                return spine;
        }
        catch
        {
            // Fall through to recursive lookup.
        }

        return NMerchantCharacterAnimFallbackPatch.FindSpineSpriteRecursive(visuals, depth: 0);
    }
}

[HarmonyPatch(typeof(NRestSiteCharacter), "_Ready")]
public static class NRestSiteCharacterReadyPatch
{
    private static bool _loggedOnce;

    public static void Postfix(NRestSiteCharacter __instance)
    {
        if (!_loggedOnce)
        {
            _loggedOnce = true;
            GD.Print($"[EnderLilies] NRestSiteCharacter._Ready patch HIT. character={__instance.Player?.Character?.GetType().Name ?? "null"}");
        }
        if (__instance.Player?.Character is not LilyCharacter) return;

        try
        {
            GD.Print($"[EnderLilies] RestSite Postfix for Lily, child count={__instance.GetChildCount()}");
            var spine = NMerchantCharacterAnimFallbackPatch.FindSpineSpriteRecursive(__instance, depth: 0);
            if (spine == null)
            {
                GD.PrintErr("[EnderLilies] RestSite: no SpineSprite found in subtree!");
                return;
            }
            SpineHelper.SetupSkinIfNeeded(spine);
            // 原 _Ready 已经播了 Act 相关动画（overgrowth_loop 等），
            // Lily 骨骼没有这些动画 → 被无视 → 静止。
            // 火堆场景用「休息循环」动画。
            var animState = spine.Call("get_animation_state").As<GodotObject>();
            GD.Print($"[EnderLilies] RestSite animState valid={animState != null}");
            // Spine-Godot API: set_animation(name, loop, track_id=0)
            animState?.Call("set_animation", "rest/rest_loop", true, 0);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] NRestSiteCharacter._Ready postfix failed: {e.Message}\n{e.StackTrace}");
        }
    }
}
