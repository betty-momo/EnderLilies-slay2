using Godot;
using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace EnderLilies.Scripts.Utils;

public static class SpineHelper
{
    private static HashSet<ulong> _initializedSpines = new HashSet<ulong>();

    public static void PlayLilyAnim(Creature entity, string animName, bool loop = false)
    {
        if (entity == null) return;

        var nRoom = NCombatRoom.Instance; 
        var nCreature = nRoom?.GetCreatureNode(entity);
        var visualsNode = nCreature?.Visuals;
        if (visualsNode == null) return;

        Node2D spineNode = FindNodeByName(visualsNode, "Visuals") as Node2D;
        if (spineNode == null) return;

        SetupSkinIfNeeded(spineNode);

        try 
        {
            var animState = spineNode.Call("get_animation_state").As<GodotObject>();
            if (animState != null) 
            {
                animState.Call("set_animation", 0, animName, loop);
                if (!loop) 
                {
                    animState.Call("add_animation", 0, "locomotion/idle", true, 0.0f);
                }
            }
        } 
        catch (Exception e) 
        {
            GD.PrintErr("[SpineHelper] 播放动画报错: " + e.Message);
        }
    }

    private static Node FindNodeByName(Node parent, string name)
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

        try 
        {
            // 1. 核心破局点：让 spine_sprite 自己创建皮肤，锁死内存！
            var customSkin = spineNode.Call("new_skin", "custom-lily-skin").As<GodotObject>();
            
            var skeleton = spineNode.Call("get_skeleton").As<GodotObject>();
            var skeletonData = skeleton.Call("get_data").As<GodotObject>(); // 获取骨骼数据

            // 2. 找到身体和头花
            var skinBody = skeletonData.Call("find_skin", "p0001_Lily").As<GodotObject>();
            var skinHead = skeletonData.Call("find_skin", "_Meat_Head_0").As<GodotObject>();

            // 3. 组装
            if (skinBody != null) customSkin.Call("add_skin", skinBody);
            if (skinHead != null) customSkin.Call("add_skin", skinHead);

            // 4. 穿上神装！
            skeleton.Call("set_skin", customSkin);
            skeleton.Call("set_slots_to_setup_pose");

            GD.Print("=== [SpineHelper] 官方 API 换装成功！单节点完美组合头花与身体！ ===");
        }
        catch (Exception e)
        {
            GD.PrintErr("=== [SpineHelper] 组合皮肤换装报错: " + e.Message + " ===");
        }
    }
}