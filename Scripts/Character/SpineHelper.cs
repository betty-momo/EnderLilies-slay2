using Godot;
using System;
using System.Collections.Generic;
using EnderLilies.Scripts.Vfx;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace EnderLilies.Scripts.Utils;

public static class SpineHelper
{
    public const float DefaultAnimationMix = 0.12f;
    private static readonly HashSet<ulong> _initializedSpines = new();

    public static void PrepareLilyAnimation(Creature entity, Creature? target = null)
    {
        if (entity == null) return;
        if (entity.Player?.Character is not LilyCharacter) return;

        var nRoom = NCombatRoom.Instance;
        var nCreature = nRoom?.GetCreatureNode(entity);
        var visualsNode = nCreature?.Visuals;
        if (visualsNode == null) return;

        Node2D? spineNode = FindNodeByName(visualsNode, "Visuals") as Node2D;
        if (spineNode == null) return;
        if (!spineNode.HasMethod("get_animation_state")) return;

        SetupSkinIfNeeded(spineNode);
        FaceTargetIfNeeded(entity, spineNode, target);
    }

    public static void ConfigureAnimationMix(Resource skeletonData, float duration = DefaultAnimationMix)
    {
        // 当前扩展把混合参数放在 SpineSkeletonDataResource 上；修改后保留现有 AnimationState。
        skeletonData.Set("default_mix", duration);
    }

    private static void FaceTargetIfNeeded(Creature entity, Node2D spineNode, Creature? target)
    {
        if (target == null || target == entity) return;

        var room = NCombatRoom.Instance;
        var sourceNode = room?.GetCreatureNode(entity);
        var targetNode = room?.GetCreatureNode(target);
        if (sourceNode == null || targetNode == null) return;

        var sourceCenter = GetCreatureCenter(sourceNode);
        var targetCenter = GetCreatureCenter(targetNode);
        float magnitude = Math.Abs(spineNode.Scale.X);
        if (magnitude <= 0f) magnitude = 0.50f;

        var dx = targetCenter.X - sourceCenter.X;
        if (Math.Abs(dx) < 2f) return;

        float sign = dx >= 0f ? -1f : 1f;
        float currentSign = spineNode.Scale.X < 0f ? -1f : spineNode.Scale.X > 0f ? 1f : 0f;
        if (currentSign != 0f && currentSign == sign) return;

        spineNode.Scale = new Vector2(sign * magnitude, spineNode.Scale.Y);
        GuardianFormationManager.Get(entity.Player)?.RefreshFormation();
    }

    private static Vector2 GetCreatureCenter(NCreature creature)
    {
        try
        {
            return creature.VfxSpawnPosition;
        }
        catch
        {
        }

        try
        {
            var rect = creature.Hitbox.GetGlobalRect();
            return rect.Position + rect.Size * 0.5f;
        }
        catch
        {
            return creature.GlobalPosition;
        }
    }

    private static Node? FindNodeByName(Node parent, string name)
    {
        if (parent.Name == name) return parent;
        foreach (var child in parent.GetChildren())
        {
            var found = FindNodeByName(child, name);
            if (found != null) return found;
        }
        return null;
    }

    public static void SetupSkinIfNeeded(Node2D spineNode)
    {
        ulong id = spineNode.GetInstanceId();
        if (_initializedSpines.Contains(id)) return;

        // 惰性清理：spineNode 被 free 后 InstanceId 不会自己从集合移除，
        // 长 run / 多场战斗会缓慢累积。新增前先剔除已失效的 id。
        _initializedSpines.RemoveWhere(existing => !GodotObject.IsInstanceIdValid(existing));
        _initializedSpines.Add(id);

        var skeletonData = spineNode.Get("skeleton_data_res").As<Resource>();
        if (skeletonData != null) ConfigureAnimationMix(skeletonData);

        // 莉莉大小调整与翻转
        float scaleSize = 0.50f;
        spineNode.Scale = new Vector2(-scaleSize, scaleSize);

        // 默认按 tier 0 装皮肤；侵蚀度变高时由 LilyVisualsController 调 SetSkinForTier 覆盖
        SetSkinForTier(spineNode, 0);
    }
    
    public static void InvalidateSpineCache(Node2D spineNode)
    {
        _initializedSpines.Remove(spineNode.GetInstanceId());
    }
    
    public static void SetSkinForTier(Node2D spineNode, int tier)
    {
        try
        {
            var customSkin = spineNode.Call("new_skin", $"custom-lily-skin-t{tier}").As<GodotObject>();
            var skeleton = spineNode.Call("get_skeleton").As<GodotObject>();
            var skeletonData = skeleton.Call("get_data").As<GodotObject>();

            if (tier == 0)
            {
                // p0001_Lily 的身体和头花是分离的 skin，要手动合并成 combined skin
                var skinBody = skeletonData.Call("find_skin", "p0001_Lily").As<GodotObject>();
                var skinHead = skeletonData.Call("find_skin", "_Meat_Head_0").As<GodotObject>();
                if (skinBody != null) customSkin.Call("add_skin", skinBody);
                if (skinHead != null) customSkin.Call("add_skin", skinHead);
            }
            else
            {
                // p0002..p0006：一代 Lily.java 第 166 行 `this.s38Skeleton.setSkin(this.lilySkinNames[targetTier]);`
                // 直接穿单皮肤，名字就是 p000{tier+1}_Lily
                var skinName = $"p000{tier + 1}_Lily";
                var skinBody = skeletonData.Call("find_skin", skinName).As<GodotObject>();
                if (skinBody != null)
                {
                    customSkin.Call("add_skin", skinBody);
                }
                else
                {
                    GD.PrintErr($"[SpineHelper] Skin not found for tier {tier}: {skinName}");
                }
            }

            skeleton.Call("set_skin", customSkin);
            skeleton.Call("set_slots_to_setup_pose");
            GD.Print($"=== [SpineHelper] 换装成功: tier {tier} ===");
        }
        catch (Exception e)
        {
            GD.PrintErr($"=== [SpineHelper] SetSkinForTier({tier}) 报错: {e.Message} ===");
        }
    }
}
