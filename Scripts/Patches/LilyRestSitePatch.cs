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
// tscn 侧（lily_merchant.tscn / lily_rest_site.tscn）：根节点是 Node2D + 附加
// 二代原版 NMerchantCharacter.cs / NRestSiteCharacter.cs 作 script。
//
// 运行时问题：
//   • 商店：NMerchantCharacter._Ready 调 PlayAnimation("relaxed_loop")，
//     Lily 骨骼没有这个动画 → Prefix 里替换成 "locomotion/idle"。
//   • 火堆：NRestSiteCharacter._Ready 根据 Act index 播
//     overgrowth_loop/hive_loop/glory_loop，Lily 骨骼也没有 →
//     原 _Ready 里 SetAnimation 对 Lily 是 no-op（静止），Postfix 强制补 "locomotion/idle"。
//
// 两个地方都需要 SpineHelper.SetupSkinIfNeeded 把 p0001_Lily skin 装上，
// 否则 SpineSprite 只有骨架没 mesh 贴图。
// ============================================================================

[HarmonyPatch(typeof(NMerchantCharacter), nameof(NMerchantCharacter.PlayAnimation))]
public static class NMerchantCharacterAnimFallbackPatch
{
    private static bool _loggedOnce;

    public static void Prefix(NMerchantCharacter __instance, ref string anim)
    {
        if (!_loggedOnce)
        {
            _loggedOnce = true;
            GD.Print("[EnderLilies] NMerchantCharacter.PlayAnimation patch HIT.");
        }
        if (!__instance.Name.ToString().StartsWith("Lily")) return;
        if (anim == "relaxed_loop")
        {
            // 商店场景用「坐姿」更贵气。Lily spine 有 EVENTS/sit_loop。
            anim = "EVENTS/sit_loop";
        }
    }

    public static void Postfix(NMerchantCharacter __instance)
    {
        if (!__instance.Name.ToString().StartsWith("Lily")) return;
        try
        {
            GD.Print($"[EnderLilies] Merchant Postfix for '{__instance.Name}', child count={__instance.GetChildCount()}");
            var spine = FindSpineSpriteRecursive(__instance, depth: 0);
            if (spine == null)
            {
                GD.PrintErr("[EnderLilies] Merchant: no SpineSprite found in subtree!");
                return;
            }
            SpineHelper.SetupSkinIfNeeded(spine);
            // 重新调一次 set_animation 作为保底（原 _Ready 在 SetupSkinIfNeeded 之前 play，
            // 可能 track 丢失）
            var animState = spine.Call("get_animation_state").As<GodotObject>();
            GD.Print($"[EnderLilies] Merchant animState valid={animState != null}");
            // Spine-Godot API: set_animation(name, loop, track_id=0)
            animState?.Call("set_animation", "EVENTS/sit_loop", true, 0);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] Merchant Postfix exception: {e.Message}\n{e.StackTrace}");
        }
    }

    /// <summary>
    /// BaseLib 的 auto-convert 会把 tscn 根节点作为子节点挂在新建的 NMerchantCharacter /
    /// NRestSiteCharacter 下，所以 SpineSprite 不在直接子节点里。递归下钻最多 4 层即可覆盖。
    /// </summary>
    internal static Node2D? FindSpineSpriteRecursive(Node root, int depth)
    {
        if (depth > 4) return null;
        foreach (var child in root.GetChildren())
        {
            GD.Print($"[EnderLilies]   {new string(' ', depth * 2)}child '{child.Name}' type={child.GetClass()}");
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
