using System;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.RestSite;

namespace EnderLilies.Scripts.Patches;

// ============================================================================
// 火堆角色场景根节点包装
//
// 背景：
//   NRestSiteCharacter.Create 用 Instantiate<NRestSiteCharacter>() 实例化
//   tscn 根节点，要求根就是 NRestSiteCharacter 类型。但 BaseLib 0.2.6 **没**
//   给 NRestSiteCharacter 注册 node factory（只有 Control / NCreatureVisuals /
//   NMerchantCharacter / NEnergyCounter），所以 mod 的 lily_rest_site.tscn
//   根节点只能是普通 Node2D —— Instantiate<NRestSiteCharacter>() 抛
//   InvalidCastException（见 log line 483-488）。
//
// 修复：
//   Prefix 拦截 Create，自己走一遍：
//     1. Instantiate 为通用 Node（不做 cast）
//     2. new NRestSiteCharacter() 作为 wrapper
//     3. 把 tscn 根的所有直接子节点 reparent 到 wrapper
//     4. 把这些子节点（及其后代）的 Owner 从 tscn 根改为 wrapper —— 这样
//        `get_node("%Hitbox")` 等 unique_name_in_owner 查询继续可用
//     5. 保留 tscn 根的 transform（position / scale / rotation）到 wrapper
//     6. 设置 Player / _characterIndex（原版也在 AddChild 前设好，不会触发 _Ready）
//     7. tscn 根 QueueFree 释放
//
// 商店那边（NMerchantCharacter）不用包装，因为 BaseLib 已经给它注册了 factory，
// BaseLib 内部会把根节点替换为 NMerchantCharacter 实例。
// ============================================================================
[HarmonyPatch(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter.Create))]
public static class NRestSiteCharacterCreatePatch
{
    private static readonly FieldInfo? _characterIndexField =
        AccessTools.Field(typeof(NRestSiteCharacter), "_characterIndex");

    private static readonly PropertyInfo? _playerProperty =
        AccessTools.Property(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter.Player));

    public static bool Prefix(Player player, int characterIndex, ref NRestSiteCharacter __result)
    {
        // 只接管 Lily，其他角色走原版流程
        if (player?.Character is not LilyCharacter) return true;

        try
        {
            var scene = PreloadManager.Cache.GetScene(player.Character.RestSiteAnimPath);
            var tscnRoot = scene.Instantiate(PackedScene.GenEditState.Disabled);

            // 理想分支：BaseLib 若某天支持 NRestSiteCharacter factory，根就直接是它
            if (tscnRoot is NRestSiteCharacter direct)
            {
                _playerProperty?.SetValue(direct, player);
                _characterIndexField?.SetValue(direct, characterIndex);
                __result = direct;
                GD.Print("[EnderLilies] NRestSiteCharacter.Create: tscn root already is NRestSiteCharacter.");
                return false;
            }

            // 实际分支：需要包装
            var wrapper = new NRestSiteCharacter { Name = tscnRoot.Name };
            if (tscnRoot is Node2D t2d)
            {
                wrapper.Position = t2d.Position;
                wrapper.Scale = t2d.Scale;
                wrapper.Rotation = t2d.Rotation;
            }

            // reparent 所有直接子节点到 wrapper
            foreach (var child in tscnRoot.GetChildren().ToArray())
            {
                tscnRoot.RemoveChild(child);
                wrapper.AddChild(child);
            }

            // 把子树 owner 从 tscnRoot 改为 wrapper（保 unique_name_in_owner 可用）
            RewireOwners(wrapper, oldOwner: tscnRoot, newOwner: wrapper);

            tscnRoot.QueueFree();

            _playerProperty?.SetValue(wrapper, player);
            _characterIndexField?.SetValue(wrapper, characterIndex);
            __result = wrapper;

            GD.Print($"[EnderLilies] NRestSiteCharacter.Create wrapped tscn root " +
                     $"for Lily (characterIndex={characterIndex}, children={wrapper.GetChildCount()}).");
            return false;
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] NRestSiteCharacter.Create patch failed: {e.Message}\n{e.StackTrace}");
            return true; // 让原版继续跑（会再抛，至少原错可见）
        }
    }

    private static void RewireOwners(Node node, Node oldOwner, Node newOwner)
    {
        foreach (var child in node.GetChildren())
        {
            if (child.Owner == oldOwner || child.Owner == null)
            {
                try { child.Owner = newOwner; }
                catch { /* 某些节点不接受 SetOwner；忽略 */ }
            }
            RewireOwners(child, oldOwner, newOwner);
        }
    }
}
