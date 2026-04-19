using EnderLilies.Scripts.Orbs;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Patches;

/// <summary>
/// 让 mod 自定义的 <see cref="CustomOrbModel"/> 加载 mod 目录下的图标资源，
/// 而不是沿用 <c>OrbModel</c> 硬编码的 <c>res://images/orbs/xxx.png</c>。
/// 同时覆写 <see cref="OrbModel.CreateSprite"/>，用一个简易 Sprite2D 包装做"独立 UI"，
/// 避免依赖 Godot Spine 场景（Spine 动画在 Phase 2 再接入）。
/// </summary>
[HarmonyPatch(typeof(OrbModel), "get_Icon")]
public static class OrbModelIconPatch
{
    public static bool Prefix(OrbModel __instance, ref CompressedTexture2D __result)
    {
        if (__instance is not CustomOrbModel custom) return true;

        var path = custom.ModIconPath;
        if (!ResourceLoader.Exists(path))
        {
            Log.Warn($"[EnderLilies] Orb icon missing: {path}");
            return true; // 让原实现去报错
        }
        var tex = ResourceLoader.Load<CompressedTexture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        if (tex == null) return true;

        __result = tex;
        return false;
    }
}

[HarmonyPatch(typeof(OrbModel), nameof(OrbModel.CreateSprite))]
public static class OrbModelCreateSpritePatch
{
    public static bool Prefix(OrbModel __instance, ref Node2D __result)
    {
        if (__instance is not CustomOrbModel custom) return true;

        // 一代 AbstractGuardianOrb → Orb 槽里只显示静态 Frame+头像，Spine 由 Lily 的
        // GuardianFormationManager 在 Lily 旁边独立渲染，这里直接 skip 到 fallback 静态图
        if (custom.UsesLilyFormation)
        {
            goto fallbackIcon;
        }

        // 优先：若子类提供了 Spine 场景路径且资源存在 → 照搬「lily_visuals.tscn」模式
        // Frame 外框由 NOrbFramePatch 统一挂到所有 NOrb（含空槽），此处不再重复套
        var spinePath = custom.ModSpriteScenePath;
        var dataPath = custom.ModSpineDataPath;
        if (!string.IsNullOrEmpty(spinePath) && ResourceLoader.Exists(spinePath)
            // 只有 tres 也在位时才走 spine 路径，否则立刻 fallback 到静态图，避免空白 SpineSprite。
            && !string.IsNullOrEmpty(dataPath) && ResourceLoader.Exists(dataPath))
        {
            var scene = ResourceLoader.Load<PackedScene>(spinePath, null, ResourceLoader.CacheMode.Reuse);
            var node = scene?.Instantiate<Node2D>(PackedScene.GenEditState.Disabled);
            if (node != null)
            {
                // 动态 Load data tres + 赋给 SpineSprite（tscn 本身不引用 tres，避免缺失时加载报错）
                var data = ResourceLoader.Load<Resource>(dataPath!);
                var spineSprite = FindSpineSprite(node);
                if (data != null && spineSprite != null)
                {
                    try { spineSprite.Set("skeleton_data_res", data); }
                    catch (System.Exception e) { Log.Warn($"[EnderLilies] set skeleton_data_res failed: {e.Message}"); }

                    // 应用自定义 skin（支持多皮肤合并，对应一代 combined_knight 模式）
                    var skins = custom.ModSpineSkins;
                    if (skins != null && skins.Length > 0)
                    {
                        TryApplySkins(spineSprite, skins);
                    }
                    else if (!string.IsNullOrEmpty(custom.ModSpineSkin))
                    {
                        TryApplySkins(spineSprite, new[] { custom.ModSpineSkin! });
                    }
                }
                TryPlaySpineIdle(node, custom.DefaultSpineAnim);
                __result = node;
                return false;
            }
            Log.Warn($"[EnderLilies] Failed to instantiate orb spine scene: {spinePath}");
        }

        fallbackIcon:

        // 回退：只画头像 PNG（Frame 由 NOrbFramePatch 垫底）
        var path = custom.ModIconPath;
        if (!ResourceLoader.Exists(path))
        {
            Log.Warn($"[EnderLilies] Orb sprite image missing: {path}");
            return true;
        }
        var tex = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        if (tex == null) return true;

        __result = new Sprite2D
        {
            Texture = tex,
            Name = "Icon",
            Scale = new Vector2(1.0f, 1.0f),
        };
        return false;
    }

    /// <summary>
    /// 查找子节点中的 spine_sprite（脚本类型 Node2D），播放指定 idle 动画。
    /// 与 <c>SpineHelper.PlayLilyAnim</c> 同机制，但不依赖 NCreature。
    /// </summary>
    private static void TryPlaySpineIdle(Node root, string animName)
    {
        var spineNode = FindSpineSprite(root);
        if (spineNode == null) return;

        try
        {
            var animState = spineNode.Call("get_animation_state").As<GodotObject>();
            // Spine-Godot API: set_animation(name, loop, track_id=0)
            animState?.Call("set_animation", animName, true, 0);
        }
        catch (System.Exception e)
        {
            Log.Warn($"[EnderLilies] Orb spine idle play failed: {e.Message}");
        }
    }

    /// <summary>
    /// 对 spine_sprite 应用一组 skin 并合并（对应一代 combined_knight = base + cloak 模式）。
    /// </summary>
    private static void TryApplySkins(Node2D spineNode, string[] skinNames)
    {
        if (skinNames.Length == 0) return;
        try
        {
            var combinedName = $"orb-combined-{string.Join("+", skinNames)}";
            var customSkin = spineNode.Call("new_skin", combinedName).As<GodotObject>();
            var skeleton = spineNode.Call("get_skeleton").As<GodotObject>();
            var skeletonData = skeleton.Call("get_data").As<GodotObject>();
            int appliedCount = 0;
            foreach (var name in skinNames)
            {
                if (string.IsNullOrEmpty(name)) continue;
                var skin = skeletonData.Call("find_skin", name).As<GodotObject>();
                if (skin != null)
                {
                    customSkin.Call("add_skin", skin);
                    appliedCount++;
                }
                else
                {
                    Log.Warn($"[EnderLilies] Orb skin not found: {name}");
                }
            }
            if (appliedCount > 0)
            {
                skeleton.Call("set_skin", customSkin);
                skeleton.Call("set_slots_to_setup_pose");
            }
        }
        catch (System.Exception e)
        {
            Log.Warn($"[EnderLilies] Orb apply skins failed ({string.Join(",", skinNames)}): {e.Message}");
        }
    }

    private static Node2D? FindSpineSprite(Node parent)
    {
        if (parent is Node2D n2d && parent.HasMethod("get_animation_state"))
        {
            return n2d;
        }
        foreach (var child in parent.GetChildren())
        {
            var hit = FindSpineSprite(child);
            if (hit != null) return hit;
        }
        return null;
    }
}
