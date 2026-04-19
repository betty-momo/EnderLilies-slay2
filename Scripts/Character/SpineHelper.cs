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
    private static HashSet<ulong> _initializedSpines = new HashSet<ulong>();

    public static void PlayLilyAnim(Creature entity, string animName, bool loop = false, Creature? target = null)
    {
        if (entity == null) return;

        var nRoom = NCombatRoom.Instance; 
        var nCreature = nRoom?.GetCreatureNode(entity);
        var visualsNode = nCreature?.Visuals;
        if (visualsNode == null) return;

        Node2D? spineNode = FindNodeByName(visualsNode, "Visuals") as Node2D;
        if (spineNode == null) return;

        SetupSkinIfNeeded(spineNode);
        FaceTargetIfNeeded(entity, spineNode, target);

        try 
        {
            // 【关键保护】tier ≥ 1 换到 p0002..p0006.skel（一代 STS1 资源）后，动画集和二代原生的
            // p0001_Lily.skel 不一致 —— 二代用的 "ATTACKS/attack_SP/..." / "EVENTS/event_pain" 等路径
            // 在一代 skel 里都不存在。如果直接 set_animation 不存在的动画，spine-godot 会把所有 slot
            // pose 清空 → Lily 模型直接消失。必须先 find_animation 验证。
            var skeleton = spineNode.Call("get_skeleton").As<GodotObject>();
            var skeletonData = skeleton?.Call("get_data").As<GodotObject>();
            if (skeletonData != null && !HasAnimation(skeletonData, animName))
            {
                // 目标动画不存在 → 尝试 fallback 到 idle；连 idle 都没有就彻底 skip（保持当前 pose）
                if (HasAnimation(skeletonData, "locomotion/idle"))
                {
                    GD.Print($"[SpineHelper] Animation '{animName}' not in current skel; falling back to locomotion/idle.");
                    animName = "locomotion/idle";
                    loop = true;
                }
                else
                {
                    GD.Print($"[SpineHelper] Neither '{animName}' nor 'locomotion/idle' in current skel; skipping.");
                    return;
                }
            }

            var animState = spineNode.Call("get_animation_state").As<GodotObject>();
            if (animState != null) 
            {
                // Spine-Godot API（Godot 4 / spine-godot plugin）:
                //   set_animation(name: String, loop: bool, track_id: int = 0)
                //   add_animation(name: String, delay: float, loop: bool, track_id: int = 0)
                // 之前参数顺序反了 → Spine 把 0 当成 animation name → 报 "Can not find animation: 0"
                animState.Call("set_animation", animName, loop, 0);
                if (!loop && skeletonData != null && HasAnimation(skeletonData, "locomotion/idle")) 
                {
                    animState.Call("add_animation", "locomotion/idle", 0.0f, true, 0);
                }
            }
        } 
        catch (Exception e) 
        {
            GD.PrintErr("[SpineHelper] 播放动画报错: " + e.Message);
        }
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

        float sign = targetCenter.X >= sourceCenter.X ? -1f : 1f;
        spineNode.Scale = new Vector2(sign * magnitude, spineNode.Scale.Y);
        GuardianFormationManager.Get(entity.Player)?.RefreshFormation();
    }

    private static Vector2 GetCreatureCenter(NCreature creature)
    {
        try
        {
            var rect = creature.Hitbox.GetGlobalRect();
            return rect.Position + rect.Size * 0.5f;
        }
        catch
        {
            return creature.VfxSpawnPosition;
        }
    }

    /// <summary>spine-godot: SpineSkeletonData.find_animation(name) 返回 null/SpineAnimation。</summary>
    private static bool HasAnimation(GodotObject skeletonData, string animName)
    {
        try
        {
            var anim = skeletonData.Call("find_animation", animName).As<GodotObject>();
            return anim != null;
        }
        catch
        {
            return false;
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

        _initializedSpines.Add(id);

        // 莉莉大小调整与翻转
        float scaleSize = 0.50f;
        spineNode.Scale = new Vector2(-scaleSize, scaleSize);

        // 默认按 tier 0 装皮肤；侵蚀度变高时由 LilyVisualsController 调 SetSkinForTier 覆盖
        SetSkinForTier(spineNode, 0);
    }

    /// <summary>
    /// 清除 sprite 的"已初始化"缓存 —— 当 <c>skeleton_data_res</c> 被整体替换后（比如
    /// 侵蚀度切换到更高 tier 加载了 p0002~p0006 的 skel），旧的 skeleton 被丢弃，
    /// 必须让 <see cref="SetupSkinIfNeeded"/> 重跑以应用 Scale/Skin。
    /// </summary>
    public static void InvalidateSpineCache(Node2D spineNode)
    {
        _initializedSpines.Remove(spineNode.GetInstanceId());
    }

    /// <summary>
    /// 按侵蚀度 tier 应用莉莉皮肤。对应一代 Lily.java 的 changeLilyForm：
    ///   tier 0 (侵蚀 0-9)  → p0001_Lily + _Meat_Head_0（头花分离，需要合并）
    ///   tier 1-5 (侵蚀 10-59) → p000{tier+1}_Lily 单一皮肤（已包含头饰，不需合并）
    ///
    /// 注意：tier ≥ 1 时骨架可能是另一套 skel（p0002..p0006），调用前 LilyVisualsController
    /// 会先把 <c>skeleton_data_res</c> 换成对应 tres。此方法只负责 find_skin + set_skin。
    /// </summary>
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