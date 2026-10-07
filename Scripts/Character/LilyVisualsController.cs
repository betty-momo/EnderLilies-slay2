using System;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Utils;
using EnderLilies.Scripts.Vfx;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace EnderLilies.Scripts.Character;

// ============================================================================
// Lily 侵蚀度 → 皮肤切换 + 花床系统 总控 Controller
// ============================================================================
//
// 移植自一代 Lily.java 的 changeLilyForm + renderFlowerLayer 逻辑：
//   formTier = clamp(erosion / 10, 0..5)
//     tier 0 (erosion 0-9)   → p0001_Lily skel + 合并头花 skin
//     tier 1-5 (erosion 10-) → p000{tier+1}_Lily skel + 单皮肤
//   redFlowerCount = erosion / 10 (0..6)
//     按 index 决定前 N 朵花变红
//
// 生命周期：
//   LilyReadyPatch.Postfix 调用 AttachIfNeeded(nCreature) →
//     Controller 作为 nCreature 的子节点运行（和 NCreature 同生命周期）
//     _ExitTree 自动从 ErosionManager 注销监听
// ============================================================================

public partial class LilyVisualsController : Node
{
    /// <summary>一代 p000X_Lily.json 对应的 tres 路径格式。X = tier+1，范围 2..6。</summary>
    private const string TierSkelDataPathFormat = "res://EnderLilies/spine/lily_erosion/p000{0}_lily_spine_data.tres";

    private Node2D? _spineSprite;
    private Node? _flowerParent;
    private LilyFlowerBed? _flowerBed;
    private GuardianFormationManager? _guardianFormation;
    private Player? _player;
    private int _currentTier = -1;
    private bool _subscribed;

    /// <summary>幂等 attach —— 同一个 NCreature 多次 _Ready 也不会重复挂。</summary>
    public static void AttachIfNeeded(NCreature creature)
    {
        if (creature.HasNode(nameof(LilyVisualsController))) return;
        var ctrl = new LilyVisualsController { Name = nameof(LilyVisualsController) };
        creature.AddChild(ctrl);
        ctrl.Initialize(creature);
    }

    private void Initialize(NCreature creature)
    {
        _spineSprite = FindSpineSprite(creature);
        if (_spineSprite == null)
        {
            GD.PrintErr("[EnderLilies] LilyVisualsController: SpineSprite node not found under NCreature.");
            return;
        }

        _player = creature.Entity?.Player;

        // 订阅侵蚀度变化（Listener 签名：old, new）
        ErosionManager.AddListener(_player, OnErosionChanged);
        _subscribed = true;

        // 初始化当前 tier 皮肤
        ApplyTier(ComputeTier(ErosionManager.GetErosion(_player)));

        // 把花床挂在 SpineSprite 的父节点下（和 Visuals 同层级，共享坐标空间）
        _flowerParent = _spineSprite.GetParent();
        if (_flowerParent != null)
        {
            _flowerBed = new LilyFlowerBed { Name = nameof(LilyFlowerBed) };
            _flowerParent.AddChild(_flowerBed);
            _flowerBed.Initialize(ErosionManager.GetErosion(_player));

            // 一代 Lily.renderGuardiansInBatch 的移植：守护者 Spine 放 Lily 身旁 FORMATION 位置
            var player = _player;
            if (player != null)
            {
                _guardianFormation = new GuardianFormationManager { Name = nameof(GuardianFormationManager) };
                _flowerParent.AddChild(_guardianFormation);
                // 【关键】把守护者移到 _flowerParent 的 **首位**，让它在 Lily Visuals 之前绘制。
                // 画家算法：先画 guardian → 再画 Lily Visuals（盖在 guardian 上）→ 最后画 FlowerBed（盖所有）
                // 这样 Lily mesh 不透明处会正常遮挡 guardian，Lily mesh 透明处 guardian 会从背后露出 ——
                // 等价于一代 renderGuardiansInBatch() → renderLilySpineInBatch() → renderFlowerLayer(fg) 的顺序。
                _flowerParent.MoveChild(_guardianFormation, 0);
                // 传 Lily SpineSprite，让守护者朝向自动跟随（对应一代 player.flipHorizontal）
                _guardianFormation.Initialize(player, _spineSprite);
            }
        }
    }

    public override void _ExitTree()
    {
        if (_subscribed)
        {
            ErosionManager.RemoveListener(_player, OnErosionChanged);
            _subscribed = false;
        }
    }

    private void OnErosionChanged(int oldValue, int newValue)
    {
        if (_player?.Creature?.IsDead == true)
        {
            _flowerBed?.SetRedCount(newValue / 10);
            return;
        }

        ApplyTier(ComputeTier(newValue));
        _flowerBed?.SetRedCount(newValue / 10);
    }

    private static int ComputeTier(int erosion) => Math.Clamp(erosion / 10, 0, 5);

    /// <summary>
    /// 切换到指定 tier。若对应 tres 不存在（用户尚未转换 skel），保持当前 tier 不变。
    /// </summary>
    private void ApplyTier(int tier)
    {
        if (tier == _currentTier || _spineSprite == null) return;

        if (tier > 0)
        {
            var path = string.Format(TierSkelDataPathFormat, tier + 1);
            if (!ResourceLoader.Exists(path))
            {
                GD.Print($"[EnderLilies] Tier {tier} skin not converted yet: {path} (keeping tier {_currentTier}).");
                return; // 不更新 _currentTier，下次 erosion 触发会再试
            }
            var newData = ResourceLoader.Load<Resource>(path);
            if (newData == null)
            {
                GD.PrintErr($"[EnderLilies] Failed to load tier {tier} tres: {path}");
                return;
            }
            try
            {
                _spineSprite.Set("skeleton_data_res", newData);
                // 【重要】不能在这里调 SpineHelper.InvalidateSpineCache：
                // 清空 cache 后下次 PlayLilyAnim → SetupSkinIfNeeded 会硬编码跑 SetSkinForTier(0)，
                // 在已经换到 p0002_Lily.skel 上查找 "p0001_Lily" skin → null → set_skin(空)
                // → 所有 slot attachment 清空 → 模型消失。
                // Node2D.Scale 换 skel 后不会重置，无需重做 setup；skin 由紧接着的
                // SetSkinForTier(tier) 直接覆盖。
            }
            catch (Exception e)
            {
                GD.PrintErr($"[EnderLilies] set skeleton_data_res failed: {e.Message}");
                return;
            }
        }

        int oldTier = _currentTier;
        _currentTier = tier;
        SpineHelper.SetSkinForTier(_spineSprite, tier);

        if (_player?.Creature?.IsDead == true) return;

        // 换 skeleton_data_res 后 AnimationState 会重置，需要重新播 idle
        try
        {
            var animState = _spineSprite.Call("get_animation_state").As<GodotObject>();
            animState?.Call("set_animation", "locomotion/idle", true, 0);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] replay idle after tier switch failed: {e.Message}");
        }

        // 首次设 tier（oldTier == -1）不算升级；只有在侵蚀度"往上走"时才播放爆气特效
        if (oldTier >= 0 && tier > oldTier)
        {
            PlayTierUpEffect();
        }
    }

    /// <summary>
    /// 对应一代 Lily.changeLilyForm 里 playEffect=true 的三件套：
    ///   1) 音效 GHOST_ORB_IGNITE_1 → 二代用 FMOD 近似路径（找不到 silent skip）
    ///   2) VerticalAuraEffect(Color.PURPLE) 紫色光柱 → 自己画 ColorRect 渐隐
    ///   3) ScreenShake MED/SHORT → NGame.ScreenShake(Medium, Short)
    /// </summary>
    private void PlayTierUpEffect()
    {
        // 屏幕抖动
        try
        {
            NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] ScreenShake failed: {e.Message}");
        }

        // 紫色光柱（ColorRect 竖直条 + Tween 淡出放大）
        SpawnPurpleAura();

        // 音效：二代用 FMOD 路径，没找到精确对应；先尝试一个常见的"能量爆发"SFX，失败则 silent
        // （一代路径 GHOST_ORB_IGNITE_1 是 StS1 libgdx 资源，二代 FMOD 不兼容，需手动挑选替代）
        try
        {
            SfxCmd.Play("event:/sfx/actions/damage/damage_impact_small");
        }
        catch { /* silent fallback */ }
    }

    private void SpawnPurpleAura()
    {
        if (_flowerParent == null) return;

        // 紫色半透明竖条（相对 Lily 中心向上延伸）
        const float beamWidth = 80f;
        const float beamHeight = 420f;
        var beam = new ColorRect
        {
            Name = "TierUpPurpleAura",
            Color = new Color(0.62f, 0.12f, 0.98f, 0.75f),
            Size = new Vector2(beamWidth, beamHeight),
            Position = new Vector2(-beamWidth * 0.5f, -beamHeight),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            PivotOffset = new Vector2(beamWidth * 0.5f, beamHeight), // 底边中心为旋转/缩放轴
        };
        // Lily Visuals 父节点是 Node2D；ColorRect 是 Control，可以作为 Node2D 的子节点（一般 Canvas 层下都行）
        _flowerParent.AddChild(beam);

        // Tween 扩散 + 淡出（~0.8s）
        var tween = beam.CreateTween().SetParallel();
        tween.TweenProperty(beam, "modulate:a", 0f, 0.8).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(beam, "scale", new Vector2(1.4f, 1.15f), 0.8).SetEase(Tween.EaseType.Out);
        tween.Chain().TweenCallback(Callable.From(beam.QueueFree));
    }

    /// <summary>
    /// 向下递归找带 <c>get_animation_state</c> 方法的 Node2D（即 spine-godot 的 SpineSprite）。
    /// 直接走 <c>NCreature.Visuals</c> 字段再向下找名为 "Visuals" 的节点也行，但用 HasMethod
    /// 探测更稳：自定义视觉 wrapper 下的节点层级可能有变动。
    /// </summary>
    private static Node2D? FindSpineSprite(Node root)
    {
        if (root is Node2D n2d && n2d.HasMethod("get_animation_state")) return n2d;
        foreach (var child in root.GetChildren())
        {
            var hit = FindSpineSprite(child);
            if (hit != null) return hit;
        }
        return null;
    }
}
