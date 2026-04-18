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

        // 优先：若子类提供了 Spine 场景路径且资源存在 → 照搬「lily_visuals.tscn」模式
        var spinePath = custom.ModSpriteScenePath;
        if (!string.IsNullOrEmpty(spinePath) && ResourceLoader.Exists(spinePath))
        {
            var scene = ResourceLoader.Load<PackedScene>(spinePath, null, ResourceLoader.CacheMode.Reuse);
            var node = scene?.Instantiate<Node2D>(PackedScene.GenEditState.Disabled);
            if (node != null)
            {
                TryPlaySpineIdle(node, custom.DefaultSpineAnim);
                __result = WrapWithFrame(node, custom);
                return false;
            }
            Log.Warn($"[EnderLilies] Failed to instantiate orb spine scene: {spinePath}");
        }

        // 回退：静态 Frame + 头像 PNG
        var path = custom.ModIconPath;
        if (!ResourceLoader.Exists(path))
        {
            Log.Warn($"[EnderLilies] Orb sprite image missing: {path}");
            return true;
        }
        var tex = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        if (tex == null) return true;

        var iconSprite = new Sprite2D
        {
            Texture = tex,
            Name = "Icon",
            Scale = new Vector2(1.0f, 1.0f),
        };

        __result = WrapWithFrame(iconSprite, custom);
        return false;
    }

    /// <summary>
    /// 给可视节点套一圈 Frame.png（一代 Orb 外框），返回一个 Node2D 容器。
    /// 若 Frame 不存在则原样返回内容物。
    /// </summary>
    private static Node2D WrapWithFrame(Node2D content, CustomOrbModel custom)
    {
        var container = new Node2D { Name = "EnderLiliesOrbVisual" };

        var framePath = custom.ModFramePath;
        if (!string.IsNullOrEmpty(framePath) && ResourceLoader.Exists(framePath))
        {
            var frameTex = ResourceLoader.Load<Texture2D>(framePath, null, ResourceLoader.CacheMode.Reuse);
            if (frameTex != null)
            {
                var frame = new Sprite2D
                {
                    Texture = frameTex,
                    Name = "Frame",
                    Scale = new Vector2(1.0f, 1.0f),
                };
                container.AddChild(frame);
            }
        }

        container.AddChild(content);
        return container;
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
            animState?.Call("set_animation", 0, animName, true);
        }
        catch (System.Exception e)
        {
            Log.Warn($"[EnderLilies] Orb spine idle play failed: {e.Message}");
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
