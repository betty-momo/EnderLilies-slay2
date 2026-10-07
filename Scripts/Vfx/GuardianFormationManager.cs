using System;
using System.Collections.Generic;
using System.Linq;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Powers;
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
    private readonly Dictionary<string, TemporarySpineState> _temporarySpines = new();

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
        PlaySimpleSpineAnimation(
            spine,
            WesternMerchantAttackAnim,
            loop: false,
            returnToIdle: true,
            idleAnim: WesternMerchantTemporarySpine.IdleAnim,
            source: "WesternMerchantAttack");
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
        PlaySimpleSpineAnimation(
            spine,
            animation,
            loop,
            returnToIdle,
            spec.IdleAnim,
            source);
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

        try
        {
            var animState = spine.Call("get_animation_state").As<GodotObject>();
            if (animState == null) return;

            ApplyGuardianAnimationFacing(spine, guardian, animation);
            // set_animation(name, loop=false, track=0)
            animState.Call("set_animation", animation, loop, 0);
            // add_animation(name, delay=0, loop=true, track=0) 让 idle 在 attack 播完后自动接上
            if (returnToIdle)
            {
                animState.Call("add_animation", guardian.DefaultSpineAnim, 0.0f, true, 0);
            }
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] GuardianFormation: PlayGuardianAnimation failed for {guardian.Id}: {e.Message}");
        }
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
            guardian.UltimateSpineScale);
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
        AddChild(ultimateSpine);

        Node2D? baseSpine = null;
        if (guardian.HideFormationSpineDuringUltimate
            && _spawnedSpines.TryGetValue(guardian, out var existing)
            && IsInstanceValid(existing))
        {
            baseSpine = existing;
            baseSpine.Visible = false;
        }

        var deferredSpine = ultimateSpine;
        var deferredBaseSpine = baseSpine;
        Callable.From(() =>
        {
            if (!IsInstanceValid(deferredSpine)) return;
            ApplySkins(deferredSpine, guardian.Id.ToString(), guardian.UltimateSpineSkins, guardian.UltimateSpineSkin);
            PlayGuardianOneShot(deferredSpine, guardian, guardian.UltimateSpineAnim!, false, false, "UltimateSpine");
        }).CallDeferred();

        var timer = GetTree()?.CreateTimer(guardian.UltimateSpineDuration);
        if (timer != null)
        {
            timer.Timeout += () =>
            {
                if (IsInstanceValid(deferredSpine)) deferredSpine.QueueFree();
                if (deferredBaseSpine != null && IsInstanceValid(deferredBaseSpine)) deferredBaseSpine.Visible = true;
            };
        }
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
        PlayGuardianOneShot(spine, blackKnight, anim, loop, returnToIdle, $"Owner{trigger}");
    }

    private void PlayGuardianOneShot(
        Node2D spine,
        AbstractGuardianOrb guardian,
        string anim,
        bool loop,
        bool returnToIdle,
        string source)
    {
        try
        {
            var animState = spine.Call("get_animation_state").As<GodotObject>();
            if (animState == null) return;

            var skeleton = spine.Call("get_skeleton").As<GodotObject>();
            var skeletonData = skeleton?.Call("get_data").As<GodotObject>();
            if (skeletonData != null && !HasAnimation(skeletonData, anim))
            {
                GD.PrintErr($"[EnderLilies] GuardianFormation: {source} animation not found for {guardian.Id}: {anim}");
                return;
            }

            ApplyGuardianAnimationFacing(spine, guardian, anim);
            animState.Call("set_animation", anim, loop, 0);
            if (returnToIdle)
            {
                animState.Call("add_animation", guardian.DefaultSpineAnim, 0.0f, true, 0);
            }
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] GuardianFormation: {source} animation failed for {guardian.Id}: {e.Message}");
        }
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

        // 2. 移除已不存在的 Spine 节点
        var currentGuardianSet = new HashSet<AbstractGuardianOrb>(orderedGuardians);
        foreach (var key in _spawnedSpines.Keys.ToList())
        {
            if (!currentGuardianSet.Contains(key))
            {
                _spawnedSpines[key].QueueFree();
                _spawnedSpines.Remove(key);
                _guardianIdleFacing.Remove(key);
            }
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
                    // 必须先 AddChild，再 CallDeferred 应用 skin + 动画：
                    // 和 LilyFlower 一样，SpineSprite 在 _enter_tree 之前 get_skeleton /
                    // get_animation_state 可能返回未就绪对象，skin find 会静默失败、动画
                    // set_animation 也不生效 → 所有 slot 处于 setup pose 的空 attachment
                    // 状态 → 画面看起来什么都没有，只有游戏强制重绘（如放弃跑图时 die 动画）
                    // 才能短暂触发残影。
                    spine.Name = $"{spine.Name}_{i}";
                    AddChild(spine);
                    _spawnedSpines[guardian] = spine;
                    _guardianIdleFacing[guardian] = true;
                    ConnectGuardianAnimationFacing(spine, guardian);

                    // 延迟到下一帧再设 skin / 动画 —— 此时 spine-godot 的内部 skeleton
                    // 已经完全绑定 skeleton_data_res，find_skin / set_animation 都能正常工作。
                    var deferredSpine = spine;
                    var deferredGuardian = guardian;
                    Callable.From(() =>
                    {
                        if (!IsInstanceValid(deferredSpine)) return;
                        ApplyGuardianSkins(deferredSpine, deferredGuardian);
                        PlayGuardianIdle(deferredSpine, deferredGuardian);
                    }).CallDeferred();
                }
            }
            if (spine != null)
            {
                spine.Position = finalPos;
                spine.ZIndex = slot.ZIndex + guardian.FormationZIndexOffset;
                // 每次 rebuild 同步一次朝向（战斗中 Lily 翻转会反映到守护者）
                var s = guardian.SpineScale * slot.ScaleMultiplier * guardian.FormationScaleMultiplier;
                bool idleFacing = !_guardianIdleFacing.TryGetValue(guardian, out bool isIdle) || isIdle;
                float flipSign = GetGuardianFlipSign(guardian, idleFacing);
                spine.Scale = new Vector2(flipSign * s, s);
            }

        }

        UpdateGuardianDrawOrder(orderedGuardians);
        SyncWesternMerchantPowerState();
    }

    private void UpdateGuardianDrawOrder(IReadOnlyList<AbstractGuardianOrb> orderedGuardians)
    {
        // All formation spines stay at the same canvas Z so the entire formation remains
        // behind Lily. Within that layer, draw higher (farther) slots first and lower
        // (nearer) slots last. This keeps slot 0's initial Black Knight in front of a
        // guardian occupying slot 1 instead of letting summon/insertion order decide.
        var backToFront = orderedGuardians
            .Select((guardian, index) => new
            {
                Index = index,
                Spine = _spawnedSpines.TryGetValue(guardian, out var spine) ? spine : null
            })
            .Where(entry => entry.Spine != null && IsInstanceValid(entry.Spine))
            .OrderBy(entry => entry.Spine!.ZIndex)
            .ThenBy(entry => entry.Spine!.Position.Y)
            .ThenByDescending(entry => entry.Index)
            .ToList();

        for (int i = 0; i < backToFront.Count; i++)
        {
            var spine = backToFront[i].Spine!;
            if (ReferenceEquals(spine.GetParent(), this))
            {
                MoveChild(spine, i);
            }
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
        var guardians = new List<AbstractGuardianOrb>();
        var seen = new HashSet<string>();

        if (_player?.PlayerCombatState == null) return guardians;
        foreach (var model in _player.PlayerCombatState.OrbQueue.Orbs)
        {
            if (model is not AbstractGuardianOrb guardian) continue;
            var key = guardian.FormationKey;
            if (!string.IsNullOrEmpty(key) && !seen.Add(key)) continue;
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
    /// 播放守护者 idle 动画，和 SpineHelper 一样做完整的鲁棒性检查：
    ///   1. 动画存在就直接播
    ///   2. 不存在 → 尝试 fallback 到 "idle"（去掉命名空间前缀）
    ///   3. 还不存在 → 枚举所有可用动画名打印日志，方便用户核对 DefaultSpineAnim 常量
    ///
    /// 对应一代 CielOrb.java line 31 / BlackKnightOrb.java line 48 的 setAnimation 调用。
    /// </summary>
    private void PlayGuardianIdle(Node2D spine, AbstractGuardianOrb guardian)
    {
        try
        {
            var animState = spine.Call("get_animation_state").As<GodotObject>();
            if (animState == null)
            {
                GD.PrintErr($"[EnderLilies] GuardianFormation: get_animation_state returned null for {guardian.Id}");
                return;
            }
            var skeleton = spine.Call("get_skeleton").As<GodotObject>();
            var skeletonData = skeleton?.Call("get_data").As<GodotObject>();

            string want = guardian.DefaultSpineAnim;
            string? chosen = null;

            if (skeletonData != null && HasAnimation(skeletonData, want))
            {
                chosen = want;
            }
            else
            {
                // Fallback：DefaultSpineAnim 一般长 "e5020_Old_Sister/idle"，
                // 取 '/' 后面的 "idle" 再试一次
                int slash = want.LastIndexOf('/');
                if (slash >= 0 && slash < want.Length - 1)
                {
                    var shortName = want.Substring(slash + 1);
                    if (skeletonData != null && HasAnimation(skeletonData, shortName))
                    {
                        chosen = shortName;
                        GD.Print($"[EnderLilies] GuardianFormation: anim '{want}' not found for {guardian.Id}, fallback to '{shortName}'.");
                    }
                }
            }

            if (chosen != null)
            {
                ApplyGuardianAnimationFacing(spine, guardian, chosen);
                animState.Call("set_animation", chosen, true, 0);
                return;
            }

            // 一个都没找到 → 枚举所有动画名方便用户核对
            GD.PrintErr($"[EnderLilies] GuardianFormation: idle animation not found for {guardian.Id} (wanted '{want}').");
            if (skeletonData != null)
            {
                try
                {
                    var animsVariant = skeletonData.Call("get_animations");
                    var allAnims = animsVariant.AsGodotArray();
                    var names = new List<string>();
                    for (int i = 0; i < allAnims.Count; i++)
                    {
                        var a = allAnims[i].As<GodotObject>();
                        if (a == null) continue;
                        names.Add(a.Call("get_name").AsString());
                    }
                    GD.Print($"[EnderLilies] GuardianFormation: actual anims = [{string.Join(", ", names)}]");
                }
                catch (Exception e)
                {
                    GD.PrintErr($"[EnderLilies] GuardianFormation: enumerate anims failed: {e.Message}");
                }
            }
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] GuardianFormation: PlayGuardianIdle failed for {guardian.Id}: {e.Message}");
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

    private void ConnectGuardianAnimationFacing(Node2D spine, AbstractGuardianOrb guardian)
    {
        Callable onStarted = Callable.From<GodotObject, GodotObject, GodotObject>((_, _, trackEntry) =>
        {
            if (!IsInstanceValid(spine)) return;

            string? animation = GetTrackEntryAnimationName(trackEntry);
            if (animation != null)
            {
                ApplyGuardianAnimationFacing(spine, guardian, animation);
            }
        });
        spine.Connect("animation_started", onStarted);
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

    private static string? GetTrackEntryAnimationName(GodotObject? trackEntry)
    {
        try
        {
            var animation = trackEntry?.Call("get_animation").As<GodotObject>();
            return animation?.Call("get_name").AsString();
        }
        catch
        {
            return null;
        }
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
        // 初始进入默认待机，因此同时应用该动画自己的朝向修正。
        float flipSign = GetGuardianFlipSign(guardian, idle: true);
        var scale = guardian.SpineScale;
        sprite.Scale = new Vector2(flipSign * scale, scale);

        try
        {
            sprite.Set("skeleton_data_res", data);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] GuardianFormation: set skeleton_data_res failed: {e.Message}");
            return sprite;
        }

        // skin + idle 动画延迟到 AddChild 后的下一帧再应用（见 RebuildFormation）。
        // 这里只返回已绑定 skeleton_data_res 的裸 SpineSprite。
        return sprite;
    }

    private Node2D? CreateSpineNode(string? dataPath, string nodeName, float spineScale)
    {
        if (string.IsNullOrEmpty(dataPath) || !ResourceLoader.Exists(dataPath))
        {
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

        sprite.Name = nodeName;
        float flipSign = GetLilyFlipSign();
        sprite.Scale = new Vector2(flipSign * spineScale, spineScale);

        try
        {
            sprite.Set("skeleton_data_res", data);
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

        var spine = CreateSpineNode(spec.DataPath, spec.NodeName, spec.Scale);
        if (spine == null) return null;

        AddChild(spine);
        _temporarySpines[spec.Key] = new TemporarySpineState(spec, spine);
        PositionTemporarySpine(spec, spine);

        var deferredSpine = spine;
        var deferredSpec = spec;
        Callable.From(() =>
        {
            if (!IsInstanceValid(deferredSpine)) return;
            if (deferredSpec.Skins is { Length: > 0 })
            {
                ApplySkins(deferredSpine, deferredSpec.Key, deferredSpec.Skins, null);
            }
            PlaySimpleSpineAnimation(
                deferredSpine,
                deferredSpec.IdleAnim,
                loop: true,
                returnToIdle: false,
                idleAnim: deferredSpec.IdleAnim,
                source: $"{deferredSpec.Key}Idle");
        }).CallDeferred();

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

    private static void PlaySimpleSpineAnimation(
        Node2D spine,
        string anim,
        bool loop,
        bool returnToIdle,
        string idleAnim,
        string source)
    {
        try
        {
            var animState = spine.Call("get_animation_state").As<GodotObject>();
            if (animState == null) return;

            var skeleton = spine.Call("get_skeleton").As<GodotObject>();
            var skeletonData = skeleton?.Call("get_data").As<GodotObject>();
            if (skeletonData != null && !HasAnimation(skeletonData, anim))
            {
                GD.PrintErr($"[EnderLilies] GuardianFormation: {source} animation not found: {anim}");
                return;
            }

            animState.Call("set_animation", anim, loop, 0);
            if (returnToIdle)
            {
                animState.Call("add_animation", idleAnim, 0.0f, true, 0);
            }
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] GuardianFormation: {source} animation failed: {e.Message}");
        }
    }

    private static void ApplyGuardianSkins(Node2D sprite, AbstractGuardianOrb guardian)
    {
        ApplySkins(sprite, guardian.Id.ToString(), guardian.ModSpineSkins, guardian.ModSpineSkin);
    }

    private static void ApplySkins(Node2D sprite, string sourceId, string[]? skins, string? singleSkin)
    {
        if (skins == null && !string.IsNullOrEmpty(singleSkin))
        {
            skins = new[] { singleSkin! };
        }
        if (skins == null || skins.Length == 0) return;

        try
        {
            var customSkin = sprite.Call("new_skin", $"combined-{sourceId}").As<GodotObject>();
            var skeleton = sprite.Call("get_skeleton").As<GodotObject>();
            var skeletonData = skeleton.Call("get_data").As<GodotObject>();
            int appliedCount = 0;
            bool anyMissing = false;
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
                    GD.PrintErr($"[EnderLilies] GuardianFormation: skin not found: {name} (orb {sourceId})");
                    anyMissing = true;
                }
            }

            // 当有 skin 找不到时，枚举 .skel 里**实际存在**的所有 skin 名字，方便用户
            // 核对 BlackKnightOrb.ModSpineSkins / CielGuardianOrb.ModSpineSkin 常量。
            // Spine-Godot 的 SpineSkeletonData.get_skins() 返回 Array[SpineSkin]。
            if (anyMissing)
            {
                try
                {
                    var allSkinsVariant = skeletonData.Call("get_skins");
                    var allSkins = allSkinsVariant.AsGodotArray();
                    var actualNames = new List<string>();
                    for (int i = 0; i < allSkins.Count; i++)
                    {
                        var s = allSkins[i].As<GodotObject>();
                        if (s == null) continue;
                        var n = s.Call("get_name").AsString();
                        actualNames.Add(n);
                    }
                    GD.Print($"[EnderLilies] GuardianFormation: skeleton (orb {sourceId}) actual skins = [{string.Join(", ", actualNames)}]");
                }
                catch (Exception e)
                {
                    GD.PrintErr($"[EnderLilies] GuardianFormation: failed to enumerate skins: {e.Message}");
                }
            }

            if (appliedCount > 0)
            {
                skeleton.Call("set_skin", customSkin);
                skeleton.Call("set_slots_to_setup_pose");
            }
            else
            {
                // 一个都没应用 → 尝试 "default" skin 作为兜底，避免整个角色看不见
                var defaultSkin = skeletonData.Call("find_skin", "default").As<GodotObject>();
                if (defaultSkin != null)
                {
                    skeleton.Call("set_skin", defaultSkin);
                    skeleton.Call("set_slots_to_setup_pose");
                    GD.Print($"[EnderLilies] GuardianFormation: fell back to 'default' skin for {sourceId}.");
                }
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
