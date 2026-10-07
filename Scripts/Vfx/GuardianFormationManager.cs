using System;
using System.Collections.Generic;
using System.Linq;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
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
    private readonly struct GuardianFormationSlot
    {
        public readonly Vector2 Offset;
        public readonly float ScaleMultiplier;
        public readonly int ZIndex;

        public GuardianFormationSlot(Vector2 offset, float scaleMultiplier = 1f, int zIndex = 0)
        {
            Offset = offset;
            ScaleMultiplier = scaleMultiplier;
            ZIndex = zIndex;
        }
    }

    public readonly struct TemporarySpineSpec
    {
        public readonly string Key;
        public readonly string DataPath;
        public readonly string NodeName;
        public readonly string IdleAnim;
        public readonly string[]? Skins;
        public readonly float Scale;
        public readonly Vector2 FormationOffset;
        public readonly int ZIndex;

        public TemporarySpineSpec(
            string key,
            string dataPath,
            string nodeName,
            string idleAnim,
            string[]? skins,
            float scale,
            Vector2 formationOffset,
            int zIndex = 0)
        {
            Key = key;
            DataPath = dataPath;
            NodeName = nodeName;
            IdleAnim = idleAnim;
            Skins = skins;
            Scale = scale;
            FormationOffset = formationOffset;
            ZIndex = zIndex;
        }
    }

    private sealed class TemporarySpineState
    {
        public TemporarySpineSpec Spec;
        public readonly Node2D Spine;

        public TemporarySpineState(TemporarySpineSpec spec, Node2D spine)
        {
            Spec = spec;
            Spine = spine;
        }
    }

    private sealed class UltimateSpineState(Node2D spine, Node2D? baseSpine)
    {
        public readonly Node2D Spine = spine;
        public readonly Node2D? BaseSpine = baseSpine;
        public bool Started;
    }

    // 一代 Lily.java:39-40 的 FORMATION 坐标（相对 Lily 中心）。
    // 一代 y 向上为正，二代 Godot y 向下为正，这里 y 值取反。
    // 一代 Lily 和守护者都是 0.5x 净渲染比例（Lily.java 用 `json.setScale(1.0/2.0)=0.5`，
    // 守护者用 `1.0/2.2`/`1.0/2.0`；二代 SpineSprite Scale=0.5 等效）。
    // 所以直接用一代原位置 + ZIndex=-1 的前后遮挡关系即可，方便未来多守护者同台。
    private static readonly GuardianFormationSlot[] FormationSlots =
    {
        new(new Vector2(-80f, -20f)),   // 槽 0（一代 x=-80, y=+20 向上）
        new(new Vector2(-160f, -30f)),  // 槽 1（一代 x=-160, y=+30 向上）
        new(new Vector2(-40f, -10f)),   // 槽 2（一代 x=-40, y=+10 向上）
    };

    // 超出槽位上限时继续向左上错开，避免所有额外守护者堆在第 3 槽。
    private static readonly Vector2 OverflowSlotStep = new(-36f, -10f);

    /// <summary>
    /// FORMATION 坐标整体缩放（对应一代 Settings.scale）。用户反馈"要靠 Lily 更近"，
    /// 从 1.0 下调到 0.65 → 守护者从 Lily 边缘拉近约 35%（X 从 -80→-52, -160→-104, -40→-26）。
    /// 还能保持和一代相同的 "3 槽前中后" 视觉层次，只是整体更贴近 Lily。
    /// </summary>
    private const float FormationScale = 0.65f;
    private const string WesternMerchantSpineDataPath = "res://EnderLilies/spine/guardians/s2102_Crow_spine_data.tres";
    private const string WesternMerchantSkin = "s2102_Crow";
    private const string WesternMerchantIdleAnim = "s2102_Crow/fly_idle";
    private const string WesternMerchantAttackAnim = "s2102_Crow/attack_B_Lv3";
    private const float WesternMerchantSpineScale = 0.34f;
    private static readonly TemporarySpineSpec WesternMerchantTemporarySpine = new(
        key: "WesternMerchant",
        dataPath: WesternMerchantSpineDataPath,
        nodeName: "WesternMerchantCrow",
        idleAnim: WesternMerchantIdleAnim,
        skins: new[] { WesternMerchantSkin },
        scale: WesternMerchantSpineScale,
        formationOffset: new Vector2(-60f, -360f));

    // 注意：守护者 SpineSprite 的缩放现在由 <see cref="AbstractGuardianOrb.SpineScale"/> 逐个 Orb 决定，
    // 对应一代 loadSpine38 的 2.0f / 2.2f 不同常量（Ciel=0.5, BlackKnight=0.38）。

    private Player? _player;
    private Node2D? _lilySpineSprite;
    private bool _subscribed;

    /// <summary>key = orb 实例，value = SpineSprite 节点。</summary>
    private readonly Dictionary<AbstractGuardianOrb, Node2D> _spawnedSpines = new();
    private readonly Dictionary<AbstractGuardianOrb, bool> _guardianIdleFacing = new();
    private readonly HashSet<AbstractGuardianOrb> _sequenceHiddenGuardians = new();
    private readonly Dictionary<string, TemporarySpineState> _temporarySpines = new();
    private readonly Dictionary<AbstractGuardianOrb, UltimateSpineState> _ultimateSpines = new();
    private readonly List<AbstractGuardianOrb> _orderedGuardians = new();
    private readonly HashSet<string> _seenGuardianKeys = new();
    private readonly HashSet<AbstractGuardianOrb> _currentGuardians = new();
    private readonly List<AbstractGuardianOrb> _removedGuardians = new();
    private readonly List<(Node2D Spine, int Index)> _drawOrder = new();

    /// <summary>
    /// 当前战斗场景里的 manager 实例（每场战斗唯一）。Orb 的 Evoke() 可通过它
    /// 触发攻击动画（对应一代 orb.s38State.setAnimation(attack) 的等价调用）。
    /// </summary>
    public static GuardianFormationManager? Instance { get; private set; }
    private static readonly Dictionary<ulong, GuardianFormationManager> Instances = new();

    public void Initialize(Player player, Node2D? lilySpineSprite = null)
    {
        _player = player;
        _lilySpineSprite = lilySpineSprite;

        // 【关键】不用 ZIndex=-1。ZIndex=-1 不是"只在 Lily 后面"，而是"在所有 Z=0 的东西后面"，
        // 包括战斗房间的 **背景/地面**，会把守护者整个盖掉。
        // 正确方案：ZIndex=0，依赖 scene tree 顺序实现"背景→守护者→Lily→花"的画家算法。
        // LilyVisualsController 会在 AddChild 后调 MoveChild(this, 0) 把 manager 移到
        // _flowerParent 的首位，保证守护者画在 Lily Visuals 之前（即：被 Lily 遮挡）。
        ZIndex = 0;
        Instance = this;
        Instances[player.NetId] = this;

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
        if (Instance == this) Instance = null;
        if (_player != null && Instances.TryGetValue(_player.NetId, out var instance) && instance == this)
        {
            Instances.Remove(_player.NetId);
        }
    }

    public static GuardianFormationManager? Get(Player? player)
    {
        if (player == null) return null;
        return Instances.TryGetValue(player.NetId, out var manager) ? manager : null;
    }

    public static void PlayAttackAnimation(Player? player, AbstractGuardianOrb guardian)
    {
        Get(player)?.PlayAttackAnimation(guardian);
    }

    public static void PlayGuardianAnimation(
        Player? player,
        AbstractGuardianOrb guardian,
        string animation,
        bool loop = false,
        bool returnToIdle = true)
    {
        Get(player)?.PlayGuardianAnimation(guardian, animation, loop, returnToIdle);
    }

    public static void PlayUltimateAnimation(Player? player, AbstractGuardianOrb guardian)
    {
        Get(player)?.PlayUltimateAnimation(guardian);
    }

    public static void PlayBlackKnightOwnerAnimation(Player? player, BlackKnightOwnerAnimationTrigger trigger)
    {
        Get(player)?.PlayBlackKnightOwnerAnimation(trigger);
    }

    public static bool TryGetGuardianBubbleAnchor(Player? player, AbstractGuardianOrb guardian, out Vector2 globalPosition)
    {
        globalPosition = Vector2.Zero;
        return Get(player)?.TryGetGuardianBubbleAnchor(guardian, out globalPosition) == true;
    }

    public static bool TryGetGuardianGroundOrigin(
        Player? player,
        AbstractGuardianOrb guardian,
        out Vector2 globalPosition,
        out float lilyFlipSign)
    {
        globalPosition = Vector2.Zero;
        lilyFlipSign = -1f;
        var manager = Get(player);
        if (manager == null) return false;
        lilyFlipSign = manager.GetLilyFlipSign();
        return manager.TryGetGuardianGroundOrigin(guardian, out globalPosition);
    }

    public static void SetGuardianSequenceHidden(
        Player? player,
        AbstractGuardianOrb guardian,
        bool hidden,
        double fadeSeconds = 0.08)
    {
        Get(player)?.SetGuardianSequenceHidden(guardian, hidden, fadeSeconds);
    }

    public static void ShowWesternMerchant(Player? player)
    {
        Get(player)?.ShowWesternMerchant();
    }

    public static void HideWesternMerchant(Player? player)
    {
        Get(player)?.HideWesternMerchant();
    }

    public static void PlayWesternMerchantAttack(Player? player)
    {
        Get(player)?.PlayWesternMerchantAttack();
    }

    public static void ShowTemporary(Player? player, TemporarySpineSpec spec)
    {
        Get(player)?.ShowTemporarySpine(spec);
    }

    public static void HideTemporary(Player? player, string key)
    {
        Get(player)?.HideTemporarySpine(key);
    }

    public static void PlayTemporaryAnimation(
        Player? player,
        TemporarySpineSpec spec,
        string animation,
        bool loop = false,
        bool returnToIdle = true,
        string? source = null)
    {
        Get(player)?.PlayTemporarySpineAnimation(spec, animation, loop, returnToIdle, source ?? $"{spec.Key}Animation");
    }

    public void ShowWesternMerchant()
    {
        ShowTemporarySpine(WesternMerchantTemporarySpine);
    }

    public void HideWesternMerchant()
    {
        HideTemporarySpine(WesternMerchantTemporarySpine.Key);
    }

    public void PlayWesternMerchantAttack()
    {
        var spine = ShowTemporarySpine(WesternMerchantTemporarySpine);
        if (spine == null || !IsInstanceValid(spine))
        {
            return;
        }

        PositionTemporarySpine(WesternMerchantTemporarySpine, spine);
        SpineAnimationPlayer.Get(spine).Play(
            WesternMerchantAttackAnim,
            loop: false,
            idle: WesternMerchantTemporarySpine.IdleAnim);
    }

    private void PlayTemporarySpineAnimation(
        TemporarySpineSpec spec,
        string animation,
        bool loop,
        bool returnToIdle,
        string source)
    {
        var spine = ShowTemporarySpine(spec);
        if (spine == null || !IsInstanceValid(spine)) return;

        PositionTemporarySpine(spec, spine);
        SpineAnimationPlayer.Get(spine).Play(animation, loop, returnToIdle ? spec.IdleAnim : null);
    }

    public bool TryGetGuardianBubbleAnchor(AbstractGuardianOrb guardian, out Vector2 globalPosition)
    {
        globalPosition = Vector2.Zero;
        if (_player?.PlayerCombatState == null) return false;

        if (_spawnedSpines.TryGetValue(guardian, out var spine) && IsInstanceValid(spine))
        {
            globalPosition = spine.GlobalPosition + new Vector2(0f, -96f);
            return true;
        }

        var orderedGuardians = GetOrderedUniqueGuardians();
        int index = orderedGuardians.FindIndex(g => ReferenceEquals(g, guardian));
        if (index < 0) return false;

        var slot = GetFormationSlot(index);
        var basePos = (slot.Offset + guardian.FormationOffset) * FormationScale;
        var finalPos = new Vector2(basePos.X, basePos.Y - guardian.FlyOffsetY * FormationScale);
        globalPosition = ToGlobal(finalPos + new Vector2(0f, -96f));
        return true;
    }

    public bool TryGetGuardianGroundOrigin(AbstractGuardianOrb guardian, out Vector2 globalPosition)
    {
        globalPosition = Vector2.Zero;
        if (_player?.PlayerCombatState == null) return false;

        if (_spawnedSpines.TryGetValue(guardian, out var spine) && IsInstanceValid(spine))
        {
            globalPosition = spine.GlobalPosition;
            return true;
        }

        var orderedGuardians = GetOrderedUniqueGuardians();
        int index = orderedGuardians.FindIndex(g => ReferenceEquals(g, guardian));
        if (index < 0) return false;

        var slot = GetFormationSlot(index);
        var basePos = (slot.Offset + guardian.FormationOffset) * FormationScale;
        var finalPos = new Vector2(basePos.X, basePos.Y - guardian.FlyOffsetY * FormationScale);
        globalPosition = ToGlobal(finalPos);
        return true;
    }

    public void SetGuardianSequenceHidden(AbstractGuardianOrb guardian, bool hidden, double fadeSeconds = 0.08)
    {
        if (hidden)
        {
            _sequenceHiddenGuardians.Add(guardian);
        }
        else
        {
            _sequenceHiddenGuardians.Remove(guardian);
        }

        if (!_spawnedSpines.TryGetValue(guardian, out var spine) || !IsInstanceValid(spine)) return;

        float targetAlpha = hidden ? 0f : 1f;
        if (fadeSeconds <= 0.001)
        {
            var mod = spine.Modulate;
            mod.A = targetAlpha;
            spine.Modulate = mod;
            return;
        }

        var tween = spine.CreateTween();
        tween.TweenProperty(spine, "modulate:a", targetAlpha, fadeSeconds)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(hidden ? Tween.EaseType.In : Tween.EaseType.Out);
    }

    /// <summary>
    /// 给指定 guardian 播放攻击动画一次，播完自动队列回 idle。
    /// 对应一代 triggerUltimate() 里的：
    /// <code>s38State.setAnimation(0, attack, false); s38State.addAnimation(0, idle, true, 0f);</code>
    /// 幂等：若 guardian 没生成 spine（资源未转换）或 AttackSpineAnim 为 null 则 no-op。
    /// </summary>
    public void PlayAttackAnimation(AbstractGuardianOrb guardian)
    {
        string? attackAnim = guardian.PickAttackSpineAnim();
        if (attackAnim == null) return;

        PlayGuardianAnimation(guardian, attackAnim, loop: false, returnToIdle: true);
    }

    public void PlayGuardianAnimation(AbstractGuardianOrb guardian, string animation, bool loop = false, bool returnToIdle = true)
    {
        if (string.IsNullOrEmpty(animation)) return;
        if (!_spawnedSpines.TryGetValue(guardian, out var spine) || !IsInstanceValid(spine)) return;

        PlayGuardianOneShot(spine, guardian, animation, loop, returnToIdle);
    }

    public void PlayUltimateAnimation(AbstractGuardianOrb guardian)
    {
        if (string.IsNullOrEmpty(guardian.UltimateSpineDataPath)
            || string.IsNullOrEmpty(guardian.UltimateSpineAnim))
        {
            PlayAttackAnimation(guardian);
            return;
        }

        var slotState = GetFormationVisualState(guardian);
        if (slotState == null)
        {
            PlayAttackAnimation(guardian);
            return;
        }

        var ultimateSpine = CreateSpineNode(
            guardian.UltimateSpineDataPath,
            $"GuardianUltimate_{SanitizeName(guardian.Id.ToString())}",
            guardian.UltimateSpineScale,
            guardian.UltimateSpineSkins,
            guardian.UltimateSpineSkin);
        if (ultimateSpine == null)
        {
            PlayAttackAnimation(guardian);
            return;
        }

        var (position, zIndex, slotScaleMultiplier) = slotState.Value;
        float flipSign = GetLilyFlipSign();
        float scale = guardian.UltimateSpineScale * slotScaleMultiplier * guardian.FormationScaleMultiplier;
        ultimateSpine.Position = position + guardian.UltimateSpineOffset * FormationScale;
        ultimateSpine.ZIndex = zIndex + guardian.FormationZIndexOffset + 1;
        ultimateSpine.Scale = new Vector2(flipSign * scale, scale);
        Node2D? baseSpine = null;
        if (guardian.HideFormationSpineDuringUltimate
            && _spawnedSpines.TryGetValue(guardian, out var existing)
            && IsInstanceValid(existing))
        {
            baseSpine = existing;
        }

        if (_ultimateSpines.TryGetValue(guardian, out var previous)) FinishUltimate(guardian, previous);
        var state = new UltimateSpineState(ultimateSpine, baseSpine);
        _ultimateSpines[guardian] = state;
        var playback = SpineAnimationPlayer.Get(ultimateSpine);
        var watchdog = new Godot.Timer { OneShot = true };
        ultimateSpine.AddChild(watchdog);
        watchdog.Timeout += () => FinishUltimate(guardian, state);
        playback.AnimationStarted += _ =>
        {
            if (state.Started) return;
            state.Started = true;
            if (state.BaseSpine != null && IsInstanceValid(state.BaseSpine)) state.BaseSpine.Visible = false;
            // Completion is authoritative. This timer only handles a missing signal or a stalled sprite.
            double duration = playback.CurrentAnimationDuration ?? guardian.UltimateSpineDuration;
            watchdog.Start(Math.Max(duration, guardian.UltimateSpineDuration) * 2 + 0.5);
        };
        playback.Completed += () => FinishUltimate(guardian, state);
        playback.Cancelled += () => FinishUltimate(guardian, state);
        ultimateSpine.TreeExiting += () => FinishUltimate(guardian, state, freeSpine: false);
        PlayGuardianOneShot(ultimateSpine, guardian, guardian.UltimateSpineAnim!, false, false);
        AddChild(ultimateSpine);
        if (!state.Started) watchdog.Start(Math.Max(10, guardian.UltimateSpineDuration));
    }

    private void FinishUltimate(AbstractGuardianOrb guardian, UltimateSpineState state, bool freeSpine = true)
    {
        // An old completion/timeout must never reveal the base model underneath a newer ultimate.
        if (!_ultimateSpines.TryGetValue(guardian, out var current) || !ReferenceEquals(state, current)) return;
        _ultimateSpines.Remove(guardian);
        if (state.BaseSpine != null && IsInstanceValid(state.BaseSpine)) state.BaseSpine.Visible = true;
        if (freeSpine && IsInstanceValid(state.Spine) && !state.Spine.IsQueuedForDeletion()) state.Spine.QueueFree();
    }

    public void PlayBlackKnightOwnerAnimation(BlackKnightOwnerAnimationTrigger trigger)
    {
        var blackKnight = GetOrderedUniqueGuardians().OfType<BlackKnightOrb>().FirstOrDefault();
        if (blackKnight == null) return;
        if (!_spawnedSpines.TryGetValue(blackKnight, out var spine) || !IsInstanceValid(spine)) return;

        string? anim = blackKnight.PickOwnerAnimation(trigger);
        if (anim == null) return;

        bool returnToIdle = trigger != BlackKnightOwnerAnimationTrigger.Death;
        bool loop = trigger == BlackKnightOwnerAnimationTrigger.Death;
        PlayGuardianOneShot(spine, blackKnight, anim, loop, returnToIdle);
    }

    private void PlayGuardianOneShot(
        Node2D spine,
        AbstractGuardianOrb guardian,
        string anim,
        bool loop,
        bool returnToIdle)
    {
        SpineAnimationPlayer.Get(spine).Play(anim, loop, returnToIdle ? guardian.DefaultSpineAnim : null);
    }

    private void OnCombatStateChanged(CombatState _)
    {
        RebuildFormation();
    }

    public void RefreshFormation()
    {
        RebuildFormation();
    }

    /// <summary>
    /// 完全按一代 <c>Lily.renderGuardiansInBatch</c> 的逻辑：
    ///   - HashSet 去重同 ID
    ///   - activeIndex 累加（按 FormationSlots 取槽位，超过上限后错位延展）
    ///   - FORMATION[pos] * scale + FlyOffsetY 定位
    /// </summary>
    private void RebuildFormation()
    {
        if (_player?.PlayerCombatState == null) return;

        // 1. 收集当前应显示的 guardian（去重 + 保序）
        var orderedGuardians = GetOrderedUniqueGuardians();
        bool drawOrderChanged = false;

        // 2. 移除已不存在的 Spine 节点
        _currentGuardians.Clear();
        foreach (var guardian in orderedGuardians) _currentGuardians.Add(guardian);
        _removedGuardians.Clear();
        foreach (var entry in _spawnedSpines)
        {
            if (!_currentGuardians.Contains(entry.Key) || !IsInstanceValid(entry.Value))
            {
                _removedGuardians.Add(entry.Key);
            }
        }
        foreach (var guardian in _removedGuardians)
        {
            if (_ultimateSpines.TryGetValue(guardian, out var ultimate)) FinishUltimate(guardian, ultimate);
            var spine = _spawnedSpines[guardian];
            if (IsInstanceValid(spine)) spine.QueueFree();
            _spawnedSpines.Remove(guardian);
            _guardianIdleFacing.Remove(guardian);
            _sequenceHiddenGuardians.Remove(guardian);
            drawOrderChanged = true;
        }

        // 3. 为每个 guardian 确保节点存在并定位
        for (int i = 0; i < orderedGuardians.Count; i++)
        {
            var guardian = orderedGuardians[i];
            var slot = GetFormationSlot(i);
            var basePos = (slot.Offset + guardian.FormationOffset) * FormationScale;
            // 飞行怪 Y 抬高：一代 baseY + flyOffsetY；二代 y 向下，flyOffsetY 正值 = 向上 = 减 y
            var finalPos = new Vector2(basePos.X, basePos.Y - guardian.FlyOffsetY * FormationScale);

            if (!_spawnedSpines.TryGetValue(guardian, out var spine))
            {
                spine = CreateGuardianSpine(guardian);
                if (spine != null)
                {
                    spine.Name = $"{spine.Name}_{i}";
                    _spawnedSpines[guardian] = spine;
                    _guardianIdleFacing[guardian] = true;
                    PlayGuardianIdle(spine, guardian);
                    AddChild(spine);
                    drawOrderChanged = true;
                }
            }
            if (spine != null)
            {
                int zIndex = slot.ZIndex + guardian.FormationZIndexOffset;
                if (spine.Position != finalPos || spine.ZIndex != zIndex)
                {
                    spine.Position = finalPos;
                    spine.ZIndex = zIndex;
                    drawOrderChanged = true;
                }
                // 每次 rebuild 同步一次朝向（战斗中 Lily 翻转会反映到守护者）
                var s = guardian.SpineScale * slot.ScaleMultiplier * guardian.FormationScaleMultiplier;
                bool idleFacing = !_guardianIdleFacing.TryGetValue(guardian, out bool isIdle) || isIdle;
                float flipSign = GetGuardianFlipSign(guardian, idleFacing);
                var scale = new Vector2(flipSign * s, s);
                if (spine.Scale != scale) spine.Scale = scale;
                if (_sequenceHiddenGuardians.Contains(guardian) && spine.Modulate.A > 0.01f)
                {
                    var mod = spine.Modulate;
                    mod.A = 0f;
                    spine.Modulate = mod;
                }
            }

        }

        if (drawOrderChanged) UpdateGuardianDrawOrder(orderedGuardians);
        foreach (var temporary in _temporarySpines.Values) PositionTemporarySpine(temporary.Spec, temporary.Spine);
        SyncWesternMerchantPowerState();
    }

    private void UpdateGuardianDrawOrder(IReadOnlyList<AbstractGuardianOrb> orderedGuardians)
    {
        // All formation spines stay at the same canvas Z so the entire formation remains
        // behind Lily. Within that layer, draw higher (farther) slots first and lower
        // (nearer) slots last. This keeps slot 0's initial Black Knight in front of a
        // guardian occupying slot 1 instead of letting summon/insertion order decide.
        _drawOrder.Clear();
        for (int i = 0; i < orderedGuardians.Count; i++)
        {
            if (_spawnedSpines.TryGetValue(orderedGuardians[i], out var spine) && IsInstanceValid(spine))
            {
                _drawOrder.Add((spine, i));
            }
        }
        _drawOrder.Sort(static (a, b) =>
        {
            int result = a.Spine.ZIndex.CompareTo(b.Spine.ZIndex);
            if (result == 0) result = a.Spine.Position.Y.CompareTo(b.Spine.Position.Y);
            return result != 0 ? result : b.Index.CompareTo(a.Index);
        });
        for (int i = 0; i < _drawOrder.Count; i++)
        {
            var spine = _drawOrder[i].Spine;
            if (ReferenceEquals(spine.GetParent(), this) && spine.GetIndex() != i) MoveChild(spine, i);
        }
    }

    private void SyncWesternMerchantPowerState()
    {
        var creature = _player?.Creature;
        bool shouldShow = creature != null
            && creature.IsAlive
            && (creature.GetPower<WesternMerchantPower>()?.Amount ?? 0) > 0;

        if (shouldShow)
        {
            ShowWesternMerchant();
        }
        else
        {
            HideWesternMerchant();
        }
    }

    private List<AbstractGuardianOrb> GetOrderedUniqueGuardians()
    {
        var guardians = _orderedGuardians;
        guardians.Clear();
        _seenGuardianKeys.Clear();

        if (_player?.PlayerCombatState == null) return guardians;
        foreach (var model in _player.PlayerCombatState.OrbQueue.Orbs)
        {
            if (model is not AbstractGuardianOrb guardian) continue;
            var key = guardian.FormationKey;
            if (!string.IsNullOrEmpty(key) && !_seenGuardianKeys.Add(key)) continue;
            guardians.Add(guardian);
        }

        return guardians;
    }

    private static GuardianFormationSlot GetFormationSlot(int index)
    {
        if (index < FormationSlots.Length) return FormationSlots[index];

        var last = FormationSlots[^1];
        var overflow = index - FormationSlots.Length + 1;
        return new GuardianFormationSlot(
            last.Offset + OverflowSlotStep * overflow,
            last.ScaleMultiplier,
            last.ZIndex);
    }

    private (Vector2 Position, int ZIndex, float SlotScaleMultiplier)? GetFormationVisualState(AbstractGuardianOrb guardian)
    {
        if (_player?.PlayerCombatState == null) return null;

        if (_spawnedSpines.TryGetValue(guardian, out var spine) && IsInstanceValid(spine))
        {
            return (spine.Position, spine.ZIndex, 1f);
        }

        var orderedGuardians = GetOrderedUniqueGuardians();
        int index = orderedGuardians.FindIndex(g => ReferenceEquals(g, guardian));
        if (index < 0) return null;

        var slot = GetFormationSlot(index);
        var basePos = (slot.Offset + guardian.FormationOffset) * FormationScale;
        var finalPos = new Vector2(basePos.X, basePos.Y - guardian.FlyOffsetY * FormationScale);
        return (finalPos, slot.ZIndex, slot.ScaleMultiplier);
    }

    /// <summary>
    /// 播放守护者 idle；实际的就绪等待、动画存在检查和 fallback 由 SpineAnimationPlayer 负责。
    /// </summary>
    private void PlayGuardianIdle(Node2D spine, AbstractGuardianOrb guardian)
    {
        ApplyGuardianAnimationFacing(spine, guardian, guardian.DefaultSpineAnim);
        SpineAnimationPlayer.Get(spine).Play(guardian.DefaultSpineAnim, loop: true, allowShortName: true);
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

    private float GetGuardianFlipSign(AbstractGuardianOrb guardian, bool idle)
    {
        return GetLilyFlipSign() * (idle ? guardian.IdleSpineFacingMultiplier : 1f);
    }

    private void ApplyGuardianAnimationFacing(Node2D spine, AbstractGuardianOrb guardian, string animation)
    {
        bool idle = IsGuardianIdleAnimation(guardian, animation);
        if (_spawnedSpines.TryGetValue(guardian, out var formationSpine)
            && ReferenceEquals(formationSpine, spine))
        {
            _guardianIdleFacing[guardian] = idle;
        }

        float scaleX = Mathf.Abs(spine.Scale.X);
        float scaleY = Mathf.Abs(spine.Scale.Y);
        if (Mathf.IsZeroApprox(scaleX)) scaleX = guardian.SpineScale;
        if (Mathf.IsZeroApprox(scaleY)) scaleY = guardian.SpineScale;
        spine.Scale = new Vector2(GetGuardianFlipSign(guardian, idle) * scaleX, scaleY);
    }

    private static bool IsGuardianIdleAnimation(AbstractGuardianOrb guardian, string animation)
    {
        string idle = guardian.DefaultSpineAnim;
        if (string.Equals(animation, idle, StringComparison.Ordinal)) return true;

        int slash = idle.LastIndexOf('/');
        return slash >= 0
            && string.Equals(animation, idle[(slash + 1)..], StringComparison.Ordinal);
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
        SpineHelper.ConfigureAnimationMix(data);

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
        // 初始进入默认待机，因此同时应用该动画自己的朝向修正。
        float flipSign = GetGuardianFlipSign(guardian, idle: true);
        var scale = guardian.SpineScale;
        sprite.Scale = new Vector2(flipSign * scale, scale);

        try
        {
            sprite.Set("skeleton_data_res", data);
            var player = SpineAnimationPlayer.Attach(sprite, guardian.Id.ToString(), guardian.ModSpineSkins, guardian.ModSpineSkin);
            player.AnimationStarted += animation => ApplyGuardianAnimationFacing(sprite, guardian, animation);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] GuardianFormation: set skeleton_data_res failed: {e.Message}");
            return sprite;
        }

        // Skin 和动画由 SpineAnimationPlayer 在 Spine 就绪后应用。
        // 这里只返回已绑定 skeleton_data_res 的裸 SpineSprite。
        return sprite;
    }

    private Node2D? CreateSpineNode(string? dataPath, string nodeName, float spineScale, string[]? skins = null, string? singleSkin = null)
    {
        if (string.IsNullOrEmpty(dataPath) || !ResourceLoader.Exists(dataPath))
        {
            return null;
        }

        var data = ResourceLoader.Load<Resource>(dataPath);
        if (data == null) return null;
        SpineHelper.ConfigureAnimationMix(data);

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

        sprite.Name = nodeName;
        float flipSign = GetLilyFlipSign();
        sprite.Scale = new Vector2(flipSign * spineScale, spineScale);

        try
        {
            sprite.Set("skeleton_data_res", data);
            SpineAnimationPlayer.Attach(sprite, nodeName, skins, singleSkin);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] GuardianFormation: set skeleton_data_res failed: {e.Message}");
            return sprite;
        }

        return sprite;
    }

    private Node2D? ShowTemporarySpine(TemporarySpineSpec spec)
    {
        if (_player?.PlayerCombatState == null) return null;

        if (_temporarySpines.TryGetValue(spec.Key, out var existing))
        {
            if (IsInstanceValid(existing.Spine))
            {
                existing.Spec = spec;
                PositionTemporarySpine(spec, existing.Spine);
                return existing.Spine;
            }

            _temporarySpines.Remove(spec.Key);
        }

        var spine = CreateSpineNode(spec.DataPath, spec.NodeName, spec.Scale, spec.Skins);
        if (spine == null) return null;

        AddChild(spine);
        _temporarySpines[spec.Key] = new TemporarySpineState(spec, spine);
        PositionTemporarySpine(spec, spine);

        SpineAnimationPlayer.Get(spine).Play(spec.IdleAnim, loop: true);

        return spine;
    }

    private void HideTemporarySpine(string key)
    {
        if (!_temporarySpines.TryGetValue(key, out var state)) return;
        if (IsInstanceValid(state.Spine))
        {
            state.Spine.QueueFree();
        }
        _temporarySpines.Remove(key);
    }

    private void PositionTemporarySpine(TemporarySpineSpec spec, Node2D spine)
    {
        if (!IsInstanceValid(spine)) return;

        var position = spec.FormationOffset * FormationScale;
        spine.Position = position;
        spine.ZIndex = spec.ZIndex;

        float flipSign = GetLilyFlipSign();
        spine.Scale = new Vector2(
            flipSign * spec.Scale,
            spec.Scale);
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
