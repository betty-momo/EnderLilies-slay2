using System;
using EnderLilies.Scripts.Orbs;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Orbs;

namespace EnderLilies.Scripts.Patches;

internal static class CustomOrbAssets
{
    private const string FallbackIconPath = "res://EnderLilies/images/orbs/black_knight_orb.png";

    public static string ResolveIconPath(CustomOrbModel custom)
    {
        var path = custom.ModIconPath;
        if (!string.IsNullOrWhiteSpace(path) && ResourceLoader.Exists(path))
        {
            return path;
        }

        Log.Warn($"[EnderLilies] Orb sprite image missing: {path}");
        return ResourceLoader.Exists(FallbackIconPath) ? FallbackIconPath : string.Empty;
    }

    public static Node2D CreateSprite(CustomOrbModel custom)
    {
        var path = ResolveIconPath(custom);
        if (string.IsNullOrWhiteSpace(path))
        {
            return new Node2D { Name = "IconMissing" };
        }

        var tex = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        if (tex == null)
        {
            Log.Warn($"[EnderLilies] Orb sprite texture load failed: {path}");
            return new Node2D { Name = "IconMissing" };
        }

        return new Sprite2D
        {
            Texture = tex,
            Name = "Icon",
            Scale = Vector2.One,
        };
    }
}

[HarmonyPatch(typeof(OrbModel), "get_Icon")]
public static class OrbModelIconPatch
{
    public static bool Prefix(OrbModel __instance, ref CompressedTexture2D __result)
    {
        if (__instance is not CustomOrbModel custom) return true;

        var path = CustomOrbAssets.ResolveIconPath(custom);
        if (string.IsNullOrWhiteSpace(path)) return true;

        var tex = ResourceLoader.Load<CompressedTexture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        if (tex == null)
        {
            Log.Warn($"[EnderLilies] Orb icon texture load failed: {path}");
            return true;
        }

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

        if (custom.UsesLilyFormation)
        {
            __result = CustomOrbAssets.CreateSprite(custom);
            return false;
        }

        var spinePath = custom.ModSpriteScenePath;
        var dataPath = custom.ModSpineDataPath;
        if (!string.IsNullOrEmpty(spinePath)
            && ResourceLoader.Exists(spinePath)
            && !string.IsNullOrEmpty(dataPath)
            && ResourceLoader.Exists(dataPath))
        {
            var scene = ResourceLoader.Load<PackedScene>(spinePath, null, ResourceLoader.CacheMode.Reuse);
            var node = scene?.Instantiate<Node2D>(PackedScene.GenEditState.Disabled);
            if (node != null)
            {
                var data = ResourceLoader.Load<Resource>(dataPath);
                var spineSprite = FindSpineSprite(node);
                if (data != null && spineSprite != null)
                {
                    try { spineSprite.Set("skeleton_data_res", data); }
                    catch (Exception e) { Log.Warn($"[EnderLilies] set skeleton_data_res failed: {e.Message}"); }

                    var skins = custom.ModSpineSkins;
                    if (skins is { Length: > 0 })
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

        __result = CustomOrbAssets.CreateSprite(custom);
        return false;
    }

    private static void TryPlaySpineIdle(Node root, string animName)
    {
        var spineNode = FindSpineSprite(root);
        if (spineNode == null) return;

        try
        {
            var animState = spineNode.Call("get_animation_state").As<GodotObject>();
            animState?.Call("set_animation", animName, true, 0);
        }
        catch (Exception e)
        {
            Log.Warn($"[EnderLilies] Orb spine idle play failed: {e.Message}");
        }
    }

    private static void TryApplySkins(Node2D spineNode, string[] skinNames)
    {
        if (skinNames.Length == 0) return;

        try
        {
            var customSkin = spineNode.Call("new_skin", $"orb-combined-{string.Join("+", skinNames)}").As<GodotObject>();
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
        catch (Exception e)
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

[HarmonyPatch(typeof(NOrb), nameof(NOrb.UpdateVisuals), typeof(bool))]
public static class CustomOrbUpdateVisualsPatch
{
    public static bool Prefix(NOrb __instance, bool isEvoking)
    {
        if (__instance.Model is not CustomOrbModel custom)
        {
            return true;
        }

        try
        {
            if (!__instance.IsNodeReady() || !CombatManager.Instance.IsInProgress)
            {
                return false;
            }

            var traverse = Traverse.Create(__instance);
            var sprite = traverse.Field("_sprite").GetValue<Node2D>();
            var visualContainer = traverse.Field("_visualContainer").GetValue<Control>();
            var outline = traverse.Field("_outline").GetValue<TextureRect>();
            var passiveLabel = traverse.Field("_passiveLabel").GetValue<MegaLabel>();
            var evokeLabel = traverse.Field("_evokeLabel").GetValue<MegaLabel>();
            var flashParticle = traverse.Field("_flashParticle").GetValue<CpuParticles2D>();
            var labelContainer = traverse.Field("_labelContainer").GetValue<Control>();
            bool isLocal = traverse.Field("_isLocal").GetValue<bool>();

            if (sprite == null)
            {
                sprite = custom.CreateSprite();
                traverse.Field("_sprite").SetValue(sprite);
                visualContainer?.AddChildSafely(sprite);
                sprite.Position = Vector2.Zero;

                var curTween = traverse.Field("_curTween").GetValue<Tween>();
                curTween?.Kill();
                curTween = __instance.CreateTween();
                traverse.Field("_curTween").SetValue(curTween);
                curTween.TweenProperty(sprite, "scale", Vector2.One, 0.5)
                    .From(Vector2.Zero)
                    .SetTrans(Tween.TransitionType.Back)
                    .SetEase(Tween.EaseType.Out);
            }

            if (outline != null) outline.Visible = false;
            if (flashParticle != null)
            {
                flashParticle.Visible = true;
                flashParticle.Texture = custom.Icon;
            }

            if (labelContainer != null) labelContainer.Visible = isLocal;
            if (!isLocal)
            {
                __instance.Modulate = custom.DarkenedColor;
            }

            if (passiveLabel != null)
            {
                passiveLabel.Visible = !isEvoking;
                passiveLabel.SetTextAutoSize(custom.PassiveVal.ToString("0"));
            }

            if (evokeLabel != null)
            {
                evokeLabel.Visible = isEvoking;
                evokeLabel.SetTextAutoSize(custom.EvokeVal.ToString("0"));
            }

            return false;
        }
        catch (Exception e)
        {
            Log.Error($"[EnderLilies] Custom orb UpdateVisuals failed for {custom.Id}: {e}");
            return false;
        }
    }
}
