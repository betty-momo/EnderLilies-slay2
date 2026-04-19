using System;
using System.Collections.Generic;
using System.Linq;
using EnderLilies.Scripts.Orbs;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;

namespace EnderLilies.Scripts.Vfx;

// ============================================================================
// Lily 守护者阵型管理器
// ============================================================================
//
// 完整移植一代 Lily.java 的 `renderGuardiansInBatch`：
//   - 按一代 FORMATION_X/Y 坐标在 Lily 身旁画守护者 Spine
//   - 同 ID 去重（复制人不抢占阵型位置、不画在屏幕上）
//   - 支持 flyOffsetY（飞行怪 Y 轴抬高）
//
// 架构：
//   挂在 LilyVisualsController 的父节点下（和 Lily SpineSprite 同层）。
//   订阅 CombatManager.Instance.StateTracker.CombatStateChanged，每次状态变化
//   重建 SpineSprite 集合：
//     - 新增的 AbstractGuardianOrb（去重后）→ 创建 SpineSprite 节点
//     - 消失的 Orb ID → 销毁对应 SpineSprite
//     - 位置按 activeIndex 在 FORMATION 数组里取槽位 + FlyOffsetY
// ============================================================================

public partial class GuardianFormationManager : Node2D
{
    // 一代 Lily.java:39-40 的 FORMATION 坐标（相对 Lily 中心）。
    // 一代 y 向上为正，二代 Godot y 向下为正，这里 y 值取反。
    // scale 用一代 Settings.scale（大致等于 1.0），具体值由 SpineHelper 设的 0.5 决定，
    // 可以在用户测试后微调 FormationScale 常量。
    private static readonly Vector2[] FormationPositions =
    {
        new(-80f, -20f),   // 槽 0（一代 x=-80, y=+20 向上）
        new(-160f, -30f),  // 槽 1（一代 x=-160, y=+30 向上）
        new(-40f, -10f),   // 槽 2（一代 x=-40, y=+10 向上）
    };

    /// <summary>
    /// FORMATION 坐标整体缩放（对应一代 Settings.scale）。二代 Lily Visuals 被 SpineHelper 缩放
    /// 到 0.5，所以 manager 本身不缩放 = 1.0；若视觉偏差可以调这个值。
    /// </summary>
    private const float FormationScale = 1.0f;

    /// <summary>守护者 SpineSprite 的缩放（和一代 AbstractGuardianOrb loadSpine38 的 2.2f / 2.0f 对应）。</summary>
    private const float GuardianSpineScale = 0.5f;

    private Player? _player;
    private Node2D? _lilySpineSprite;
    private bool _subscribed;

    /// <summary>key = orb.Id.ToString()，value = SpineSprite 节点。同 ID 只保留一个（复制人去重）。</summary>
    private readonly Dictionary<string, Node2D> _spawnedSpines = new();

    public void Initialize(Player player, Node2D? lilySpineSprite = null)
    {
        _player = player;
        _lilySpineSprite = lilySpineSprite;

        // 一代渲染顺序里守护者在 Lily **后面**（被 Lily 遮挡）。
        // 二代用 ZIndex = -1（低于 Lily SpineSprite 默认 0），保证守护者永远画在 Lily 后。
        ZIndex = -1;

        CombatManager.Instance.StateTracker.CombatStateChanged += OnCombatStateChanged;
        _subscribed = true;
        RebuildFormation();
    }

    public override void _ExitTree()
    {
        if (_subscribed)
        {
            CombatManager.Instance.StateTracker.CombatStateChanged -= OnCombatStateChanged;
            _subscribed = false;
        }
    }

    private void OnCombatStateChanged(CombatState _)
    {
        RebuildFormation();
    }

    /// <summary>
    /// 完全按一代 <c>Lily.renderGuardiansInBatch</c> 的逻辑：
    ///   - HashSet 去重同 ID
    ///   - activeIndex 累加（clamp 到 FormationPositions.Length - 1）
    ///   - FORMATION[pos] * scale + FlyOffsetY 定位
    /// </summary>
    private void RebuildFormation()
    {
        if (_player?.PlayerCombatState == null) return;

        // 1. 收集当前应显示的 guardian（去重 + 保序）
        var seenIds = new HashSet<string>();
        var orderedGuardians = new List<(AbstractGuardianOrb Orb, string IdStr)>();
        foreach (var model in _player.PlayerCombatState.OrbQueue.Orbs)
        {
            if (model is not AbstractGuardianOrb guardian) continue;
            var idStr = model.Id.ToString();
            if (seenIds.Contains(idStr)) continue; // 一代 `renderedIDs.contains(orb.ID)` 拦截
            seenIds.Add(idStr);
            orderedGuardians.Add((guardian, idStr));
        }

        // 2. 移除已不存在的 Spine 节点
        var currentIdSet = new HashSet<string>(orderedGuardians.Select(x => x.IdStr));
        foreach (var key in _spawnedSpines.Keys.ToList())
        {
            if (!currentIdSet.Contains(key))
            {
                _spawnedSpines[key].QueueFree();
                _spawnedSpines.Remove(key);
            }
        }

        // 3. 为每个 guardian 确保节点存在并定位
        float flipSign = GetLilyFlipSign();
        for (int i = 0; i < orderedGuardians.Count; i++)
        {
            var (guardian, idStr) = orderedGuardians[i];
            int slotIndex = Math.Min(i, FormationPositions.Length - 1);
            var basePos = FormationPositions[slotIndex] * FormationScale;
            // 飞行怪 Y 抬高：一代 baseY + flyOffsetY；二代 y 向下，flyOffsetY 正值 = 向上 = 减 y
            var finalPos = new Vector2(basePos.X, basePos.Y - guardian.FlyOffsetY * FormationScale);

            if (!_spawnedSpines.TryGetValue(idStr, out var spine))
            {
                spine = CreateGuardianSpine(guardian);
                if (spine != null)
                {
                    AddChild(spine);
                    _spawnedSpines[idStr] = spine;
                }
            }
            if (spine != null)
            {
                spine.Position = finalPos;
                // 每次 rebuild 同步一次朝向（战斗中 Lily 翻转会反映到守护者）
                spine.Scale = new Vector2(flipSign * GuardianSpineScale, GuardianSpineScale);
            }
        }
    }

    /// <summary>
    /// 获取 Lily 当前的水平翻转符号（+1 / -1）。对应一代
    /// <c>AbstractDungeon.player.flipHorizontal ? 1f : -1f</c>。
    /// 默认取 Lily SpineSprite.Scale.X 的符号；若没引用则回退 -1（Lily 默认向右看）。
    /// </summary>
    private float GetLilyFlipSign()
    {
        if (_lilySpineSprite == null) return -1f;
        float sx = _lilySpineSprite.Scale.X;
        return sx == 0f ? -1f : Mathf.Sign(sx);
    }

    private Node2D? CreateGuardianSpine(AbstractGuardianOrb guardian)
    {
        var dataPath = guardian.ModSpineDataPath;
        if (string.IsNullOrEmpty(dataPath) || !ResourceLoader.Exists(dataPath))
        {
            // Spine 还没转换 / 创建 tres → 不显示（Orb 槽那边也只是静态图，整体回退到"无视觉"）
            return null;
        }
        var data = ResourceLoader.Load<Resource>(dataPath);
        if (data == null) return null;

        Node2D sprite;
        try
        {
            sprite = (Node2D)ClassDB.Instantiate("SpineSprite");
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] GuardianFormation: SpineSprite instantiate failed: {e.Message}");
            return null;
        }

        sprite.Name = $"Guardian_{SanitizeName(guardian.Id.ToString())}";
        // 跟随 Lily 的朝向（对应一代 `setScaleX(flipHorizontal ? 1f : -1f)`）
        float flipSign = GetLilyFlipSign();
        sprite.Scale = new Vector2(flipSign * GuardianSpineScale, GuardianSpineScale);

        try
        {
            sprite.Set("skeleton_data_res", data);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] GuardianFormation: set skeleton_data_res failed: {e.Message}");
            return sprite;
        }

        // 应用合并皮肤（支持一代 BlackKnight 的 base+cloak 模式）
        ApplyGuardianSkins(sprite, guardian);

        // 播放 idle 动画
        try
        {
            var animState = sprite.Call("get_animation_state").As<GodotObject>();
            animState?.Call("set_animation", guardian.DefaultSpineAnim, true, 0);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] GuardianFormation: play idle failed: {e.Message}");
        }

        return sprite;
    }

    private static void ApplyGuardianSkins(Node2D sprite, AbstractGuardianOrb guardian)
    {
        string[]? skins = guardian.ModSpineSkins;
        if (skins == null && !string.IsNullOrEmpty(guardian.ModSpineSkin))
        {
            skins = new[] { guardian.ModSpineSkin! };
        }
        if (skins == null || skins.Length == 0) return;

        try
        {
            var customSkin = sprite.Call("new_skin", $"combined-{guardian.Id}").As<GodotObject>();
            var skeleton = sprite.Call("get_skeleton").As<GodotObject>();
            var skeletonData = skeleton.Call("get_data").As<GodotObject>();
            int appliedCount = 0;
            foreach (var name in skins)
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
                    GD.PrintErr($"[EnderLilies] GuardianFormation: skin not found: {name} (orb {guardian.Id})");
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
            GD.PrintErr($"[EnderLilies] GuardianFormation: apply skins failed: {e.Message}");
        }
    }

    private static string SanitizeName(string raw)
    {
        // Godot Node.Name 不允许 '/', ':', '@', '?', '%' 等字符；全部换成 '_'
        var chars = raw.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (c == '/' || c == ':' || c == '@' || c == '?' || c == '%' || c == '.') chars[i] = '_';
        }
        return new string(chars);
    }
}
