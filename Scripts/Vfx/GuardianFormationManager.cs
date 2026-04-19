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
    // 一代 Lily 和守护者都是 0.5x 净渲染比例（Lily.java 用 `json.setScale(1.0/2.0)=0.5`，
    // 守护者用 `1.0/2.2`/`1.0/2.0`；二代 SpineSprite Scale=0.5 等效）。
    // 所以直接用一代原位置 + ZIndex=-1 的前后遮挡关系即可，方便未来多守护者同台。
    private static readonly Vector2[] FormationPositions =
    {
        new(-80f, -20f),   // 槽 0（一代 x=-80, y=+20 向上）
        new(-160f, -30f),  // 槽 1（一代 x=-160, y=+30 向上）
        new(-40f, -10f),   // 槽 2（一代 x=-40, y=+10 向上）
    };

    /// <summary>
    /// FORMATION 坐标整体缩放（对应一代 Settings.scale）。用户反馈"要靠 Lily 更近"，
    /// 从 1.0 下调到 0.65 → 守护者从 Lily 边缘拉近约 35%（X 从 -80→-52, -160→-104, -40→-26）。
    /// 还能保持和一代相同的 "3 槽前中后" 视觉层次，只是整体更贴近 Lily。
    /// </summary>
    private const float FormationScale = 0.65f;

    // 注意：守护者 SpineSprite 的缩放现在由 <see cref="AbstractGuardianOrb.SpineScale"/> 逐个 Orb 决定，
    // 对应一代 loadSpine38 的 2.0f / 2.2f 不同常量（Ciel=0.5, BlackKnight=0.38）。

    private Player? _player;
    private Node2D? _lilySpineSprite;
    private bool _subscribed;

    /// <summary>key = orb 实例，value = SpineSprite 节点。</summary>
    private readonly Dictionary<AbstractGuardianOrb, Node2D> _spawnedSpines = new();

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

    /// <summary>
    /// 给指定 guardian 播放攻击动画一次，播完自动队列回 idle。
    /// 对应一代 triggerUltimate() 里的：
    /// <code>s38State.setAnimation(0, attack, false); s38State.addAnimation(0, idle, true, 0f);</code>
    /// 幂等：若 guardian 没生成 spine（资源未转换）或 AttackSpineAnim 为 null 则 no-op。
    /// </summary>
    public void PlayAttackAnimation(AbstractGuardianOrb guardian)
    {
        if (guardian.AttackSpineAnim == null) return;
        if (!_spawnedSpines.TryGetValue(guardian, out var spine) || !IsInstanceValid(spine)) return;

        try
        {
            var animState = spine.Call("get_animation_state").As<GodotObject>();
            if (animState == null) return;

            // set_animation(name, loop=false, track=0)
            animState.Call("set_animation", guardian.AttackSpineAnim, false, 0);
            // add_animation(name, delay=0, loop=true, track=0) 让 idle 在 attack 播完后自动接上
            animState.Call("add_animation", guardian.DefaultSpineAnim, 0.0f, true, 0);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] GuardianFormation: PlayAttackAnimation failed for {guardian.Id}: {e.Message}");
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
    ///   - activeIndex 累加（clamp 到 FormationPositions.Length - 1）
    ///   - FORMATION[pos] * scale + FlyOffsetY 定位
    /// </summary>
    private void RebuildFormation()
    {
        if (_player?.PlayerCombatState == null) return;

        // 1. 收集当前应显示的 guardian（去重 + 保序）
        var orderedGuardians = new List<AbstractGuardianOrb>();
        foreach (var model in _player.PlayerCombatState.OrbQueue.Orbs)
        {
            if (model is not AbstractGuardianOrb guardian) continue;
            orderedGuardians.Add(guardian);
        }

        // 2. 移除已不存在的 Spine 节点
        var currentGuardianSet = new HashSet<AbstractGuardianOrb>(orderedGuardians);
        foreach (var key in _spawnedSpines.Keys.ToList())
        {
            if (!currentGuardianSet.Contains(key))
            {
                _spawnedSpines[key].QueueFree();
                _spawnedSpines.Remove(key);
            }
        }

        // 3. 为每个 guardian 确保节点存在并定位
        float flipSign = GetLilyFlipSign();
        for (int i = 0; i < orderedGuardians.Count; i++)
        {
            var guardian = orderedGuardians[i];
            int slotIndex = Math.Min(i, FormationPositions.Length - 1);
            var basePos = FormationPositions[slotIndex] * FormationScale;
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
                // 每次 rebuild 同步一次朝向（战斗中 Lily 翻转会反映到守护者）
                var s = guardian.SpineScale;
                spine.Scale = new Vector2(flipSign * s, s);
            }

        }

    }

    /// <summary>
    /// 播放守护者 idle 动画，和 SpineHelper 一样做完整的鲁棒性检查：
    ///   1. 动画存在就直接播
    ///   2. 不存在 → 尝试 fallback 到 "idle"（去掉命名空间前缀）
    ///   3. 还不存在 → 枚举所有可用动画名打印日志，方便用户核对 DefaultSpineAnim 常量
    ///
    /// 对应一代 CielOrb.java line 31 / BlackKnightOrb.java line 48 的 setAnimation 调用。
    /// </summary>
    private static void PlayGuardianIdle(Node2D spine, AbstractGuardianOrb guardian)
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
                    GD.PrintErr($"[EnderLilies] GuardianFormation: skin not found: {name} (orb {guardian.Id})");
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
                    GD.Print($"[EnderLilies] GuardianFormation: skeleton (orb {guardian.Id}) actual skins = [{string.Join(", ", actualNames)}]");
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
                    GD.Print($"[EnderLilies] GuardianFormation: fell back to 'default' skin for {guardian.Id}.");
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
