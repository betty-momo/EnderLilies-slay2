using System;
using EnderLilies.Scripts.Utils;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;

namespace EnderLilies.Scripts.Patches;

// ============================================================================
// 商店 & 火堆 Spine 动画接管
// ============================================================================
//
// BaseLib 3.0.6 auto-conversion 把 tscn 根 Node2D 整体包进 NMerchantCharacter
// 作为子节点，导致节点树变成：
//   NMerchantCharacter → LilyMerchant(Node2D) → SpineSprite
// BaseLib 的 PlayAnimation_Patch2 期望第一个子节点就是 SpineSprite，
// 实际拿到 Node2D → MegaSpineBinding 构造器抛 InvalidOperationException。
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
    /// 彻底避免 BaseLib PlayAnimation_Patch2 触发 MegaSpineBinding 崩溃。
    /// </summary>
    public static bool Prefix(NMerchantCharacter __instance, string anim, bool loop)
    {
        var spine = FindSpineSpriteRecursive(__instance, depth: 0);
        if (spine == null || !IsLilySpine(spine))
            return true; // 非莉莉角色，走原版逻辑

        // 映射原版动画名到 Lily spine 真实动画
        string actualAnim = anim == "relaxed_loop" ? "EVENTS/sit_loop" : anim;

        try
        {
            SpineHelper.SetupSkinIfNeeded(spine);
            var animState = spine.Call("get_animation_state").As<GodotObject>();
            animState?.Call("set_animation", actualAnim, loop, 0);
            GD.Print($"[EnderLilies] Merchant PlayAnimation intercepted: {anim} → {actualAnim}");
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] Merchant PlayAnimation({anim}→{actualAnim}) failed: {e.Message}");
        }

        return false; // 跳过原方法
    }

    /// <summary>检查 SpineSprite 的 skeleton data 里是否包含 p0001_Lily skin。</summary>
    internal static bool IsLilySpine(Node2D spine)
    {
        try
        {
            var skeleton = spine.Call("get_skeleton").As<GodotObject>();
            var skeletonData = skeleton?.Call("get_data").As<GodotObject>();
            var skin = skeletonData?.Call("find_skin", "p0001_Lily").As<GodotObject>();
            return skin != null;
        }
        catch { return false; }
    }

    /// <summary>
    /// BaseLib 3.0.6 auto-conversion 把 tscn 根 Node2D 作为子节点挂进 wrapper，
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
    public static void Postfix(NMerchantCharacter __instance)
    {
        try
        {
            var spine = NMerchantCharacterAnimFallbackPatch.FindSpineSpriteRecursive(__instance, depth: 0);
            if (spine == null) return;
            if (!NMerchantCharacterAnimFallbackPatch.IsLilySpine(spine)) return;

            GD.Print($"[EnderLilies] Merchant _Ready Postfix: ensuring skin is set for '{__instance.Name}'.");
            SpineHelper.SetupSkinIfNeeded(spine);

            var animState = spine.Call("get_animation_state").As<GodotObject>();
            animState?.Call("set_animation", "EVENTS/sit_loop", true, 0);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] Merchant _Ready postfix exception: {e.Message}\n{e.StackTrace}");
        }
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
