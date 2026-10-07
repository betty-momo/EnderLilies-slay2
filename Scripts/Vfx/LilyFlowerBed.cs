using System;
using System.Collections.Generic;
using Godot;

namespace EnderLilies.Scripts.Vfx;

// ============================================================================
// Lily 花床系统 —— 对应一代 Lily.java 的 6 朵 LilyFlower + renderFlowerLayer
// ============================================================================
//
// 一代布局（initFlowerSystem）：
//   3 朵背景（y 轴上方，scale 较小）+ 3 朵前景（y 轴下方，scale 较大）
//   每朵初始白花，按 ErosionManager.getErosion() / 10 决定前 N 朵变红。
//
// 二代 2D 场景没有真正的前后景层，用 ZIndex ±1 模拟：
//   - 前景花 ZIndex = 1（在 Lily 贴图之上）
//   - 背景花 ZIndex = -1（在 Lily 贴图之下）
//
// 白红花切换：一代通过 open_to_close → close_to_open 动画过渡；
// 二代暂时简化为 Visible 直接切换（动画过渡等资源到位后再 Phase 2 加）。
// ============================================================================

public partial class LilyFlowerBed : Node2D
{
    private static readonly bool EnableDebugDump = false;

    // 一代 Lily.java initFlowerSystem 里的 6 朵花 (x, y, scale, foreground)
    // y 值沿用一代（向上为正），二代 Godot 坐标 y 向下为正，Initialize 里取反。
    //
    // 【二代适配调整】：
    // 二代 Lily SpineSprite 的 mesh（衣服/披风 attachment）实际覆盖比 Bounds 的
    // ±124 宽很多，实测 x=±210 还在 mesh 内。继续外扩花会飞到屏幕边缘不现实。
    // 所以 Fg 字段仍然保留（标记哪些花在脚前"近景"位置），但 ZIndex 不再区分前后，
    // 统一 z=0 让 6 朵花都走 scene tree 顺序画在 Lily 之上（牺牲"花在 Lily 后"的
    // 深度层次，换取 6 朵都可见）。详见 Initialize 里 ZIndex 赋值。
    //
    // 前景中下花 Y：一代 -30（Godot +30 脚底下方）被二代血条挡，上移到 -10。
    private static readonly (float X, float Y, float Scale, bool Fg)[] FlowerLayout =
    {
        // 回滚到基于一代原位置的方案（前景花在 Lily 脚下），微调：
        // - 背景左：X 往右靠一点 + scale 加大 (用户: "后面左边调大往右靠一点点")
        // - 背景右上：scale 加大，和中右那朵小的形成对比营造密集感
        //   (用户: "后面右边上面那朵调大一点点，和靠近的那朵小的形成对比")
        // - 前景 3 朵：Y 上移 +10 px 避开血条 (用户: "下面三朵花上调一点点点点")
        (-120f,  40f, 0.95f, false),  // 背景 · 左（X -140→-120，scale 0.8→0.95）
        ( 140f,  30f, 0.9f,  false),  // 背景 · 右上（scale 0.7→0.9）
        (  65f,  25f, 0.6f,  false),  // 背景 · 中右（保持 0.6，和上朵形成大小对比）
        (-100f,   5f, 1.1f,  true ),  // 前景 · 左（Y 一代 -5 → +5，Godot 上移 10 px）
        (  80f, -10f, 1.2f,  true ),  // 前景 · 右（Y 一代 -20 → -10）
        ( -20f,   0f, 0.9f,  true ),  // 前景 · 中（Y 一代 -10 → 0）
    };

    private const string WhiteDataPath = "res://EnderLilies/spine/flowers/white_spine_data.tres";
    private const string RedDataPath   = "res://EnderLilies/spine/flowers/red_spine_data.tres";

    private readonly List<LilyFlower> _flowers = new();
    private bool _initialized;

    public void Initialize(int initialErosion)
    {
        if (_initialized) return;

        var whiteData = TryLoad(WhiteDataPath);
        var redData = TryLoad(RedDataPath);
        if (whiteData == null || redData == null)
        {
            GD.Print("[EnderLilies] LilyFlowerBed: flower spine data not converted yet. Skipping.");
            return;
        }

        // 一代 LilyFlower 数据加载时用 json.setScale(Settings.renderScale / 2.0) = 0.5
        // 把整个 skel 缩到设计尺寸的一半；二代用户直接导出 skel 没做这层缩放，所以
        // 二代 flower spine 数据比一代大 2 倍。必须在 Flower sprite 上乘 0.5 补偿，
        // 才能让花的显示尺寸和 Lily SpineSprite (Scale=0.5) 匹配。
        //
        // 位置用 pos.X/pos.Y 原始屏幕像素（对应一代 offsetX * Settings.scale 语义），
        // 不要让 FlowerBed 整体缩放，否则 x=-140 会被压到 -70 塞进 Lily 身体里。
        const float DataScaleCompensation = 0.5f;

        foreach (var pos in FlowerLayout)
        {
            int flowerIndex = _flowers.Count;
            // ZIndex 全部 = 0（不再区分前后景）：
            //   二代 Lily mesh 比 Bounds 宽得多（x=±210 还在 mesh 内），背景花 z=-2
            //   会被完全遮住。用 z=0 + scene tree 顺序让 6 朵都画在 Lily 之上：
            //   LilyFlowerBed 是 Visuals 下最后 AddChild，同 z=0 时内部子节点晚于
            //   SpineSprite 绘制，所以都在 Lily 身体前方。
            //   HealthBar 在 Creature Control 更晚兄弟位置，整个 Visuals 子树画完
            //   才画它，所以不会被花挡（对应之前"血条不挡"的修复）。
            float finalScale = pos.Scale * DataScaleCompensation;
            var flower = new LilyFlower
            {
                Name = $"Flower_{flowerIndex}",
                Position = new Vector2(pos.X, -pos.Y),  // 一代 y 向上 → 二代 y 向下（原始像素）
                Scale = new Vector2(finalScale, finalScale),  // 0.6~1.2 × 0.5 = 0.3~0.6
                ZIndex = 0,
                // 6 朵花按顺序摊开相位，再给一点随机量，避免随机数聚在一起导致看起来没错峰。
                IdleTimeOffset = flowerIndex * 0.5f + (float)(GD.Randf() * 0.18f),
            };
            AddChild(flower);
            flower.Initialize(whiteData, redData);
            _flowers.Add(flower);
        }

        SetRedCount(initialErosion / 10);
        _initialized = true;
        GD.Print($"[EnderLilies] LilyFlowerBed initialized with {_flowers.Count} flowers.");

        // Spine skeleton 初始化是异步的，CallDeferred 一帧可能 get_global_bounds 仍空。
        // 用 2 秒延迟 Timer 确保 skeleton 完成 first-pose 再 dump。
        if (EnableDebugDump)
        {
            var timer = new Godot.Timer { WaitTime = 2.0, OneShot = true, Autostart = true };
            AddChild(timer);
            timer.Timeout += () => { DumpFlowerDebug(); timer.QueueFree(); };
        }
    }

    private void DumpFlowerDebug()
    {
        GD.Print("========== [LilyFlowerBed DEBUG] ==========");

        var parent = GetParent() as Node2D;
        if (parent != null)
        {
            GD.Print($"  [Parent NCreatureVisuals] name={parent.Name} GlobalPos={parent.GlobalPosition} Scale={parent.Scale}");
        }

        // runtime 添加的节点没 owner，%Visuals unique name 解析不了，改用直接路径
        // LilyFlowerBed 的父节点是 NCreatureVisuals（lily_visuals.tscn 根节点）
        // SpineSprite 节点名为 "Visuals"（见 lily_visuals.tscn）
        var spine = parent?.GetNodeOrNull<Node2D>("Visuals");
        if (spine != null)
        {
            GD.Print($"  [Lily SpineSprite] GlobalPos={spine.GlobalPosition} Scale={spine.Scale} ZIndex={spine.ZIndex}");
            // spine-godot 的 SpineSprite 有 get_global_bounds() 方法返回 Rect2
            try
            {
                var boundsObj = spine.Call("get_global_bounds");
                GD.Print($"    SpineSprite.get_global_bounds() = {boundsObj}");
            }
            catch (Exception ex)
            {
                GD.Print($"    SpineSprite.get_global_bounds() 调用失败: {ex.Message}");
            }
        }
        else
        {
            GD.Print("  [Lily SpineSprite] 没找到 'Visuals' 节点！");
        }

        // Bounds Control 是 lily_visuals.tscn 里定义 Lily 身体的逻辑包围盒
        var boundsCtrl = parent?.GetNodeOrNull<Control>("Bounds");
        if (boundsCtrl != null)
        {
            var rect = boundsCtrl.GetGlobalRect();
            GD.Print($"  [Bounds Control] GlobalRect pos={rect.Position} size={rect.Size} end={rect.End}");
        }

        GD.Print($"  [LilyFlowerBed self] GlobalPos={GlobalPosition} Scale={Scale} ZIndex={ZIndex}");
        for (int i = 0; i < _flowers.Count; i++)
        {
            var f = _flowers[i];
            var layout = FlowerLayout[i];
            GD.Print($"    Flower[{i}] fg={layout.Fg} LocalPos={f.Position} GlobalPos={f.GlobalPosition} Scale={f.Scale} ZIndex={f.ZIndex}");
            // 尝试拿白花 SpineSprite 的 get_global_bounds
            var whiteSprite = f.GetNodeOrNull<Node2D>("White");
            if (whiteSprite != null)
            {
                try
                {
                    var b = whiteSprite.Call("get_global_bounds");
                    GD.Print($"        white SpineSprite bounds={b}");
                }
                catch { }
            }
        }
        GD.Print("===========================================");
    }

    /// <summary>前 <paramref name="redCount"/> 朵变红，其余白。redCount clamp 到 0..6。</summary>
    public void SetRedCount(int redCount)
    {
        redCount = Math.Clamp(redCount, 0, _flowers.Count);
        for (int i = 0; i < _flowers.Count; i++)
        {
            _flowers[i].SetRed(i < redCount);
        }
    }

    private static Resource? TryLoad(string path)
        => ResourceLoader.Exists(path) ? ResourceLoader.Load<Resource>(path) : null;
}

/// <summary>
/// 单朵花。内含两个 SpineSprite 子节点（white / red）。
/// 切换颜色时走一代的 open_to_close → close_to_open → open_idle 过渡动画（而不是瞬切）。
/// 过渡时机完全由 Spine 动画自己决定（监听 animation_completed signal + 链式 add_animation），
/// 不需要硬编码时长。
/// </summary>
public partial class LilyFlower : Node2D
{
    private const float IdleDelayScale = 1.0f;
    private const float IdleTimeScale = 1.6f;

    private Node2D? _whiteSprite;
    private Node2D? _redSprite;
    private bool _isRed;
    private bool _inTransition;
    private int _idleRetryCount;

    /// <summary>
    /// 本朵花的 idle 动画起始时间偏移（秒），构造时由 <see cref="LilyFlowerBed"/> 传入。
    /// 不同花取不同偏移让 6 朵花 idle 错峰播放，避免"像同一朵复制"。
    /// </summary>
    public float IdleTimeOffset { get; set; }

    public void Initialize(Resource whiteData, Resource redData)
    {
        _whiteSprite = InstantiateSpineSprite(whiteData, "White");
        _redSprite = InstantiateSpineSprite(redData, "Red");
        if (_redSprite != null) _redSprite.Visible = false;

        // SpineSprite 刚 AddChild 时 animation_state 可能还没完全就绪，延迟一帧再 set_animation
        CallDeferred(nameof(PlayIdleAnim));
    }

    private Node2D? InstantiateSpineSprite(Resource data, string childName)
    {
        try
        {
            var sprite = (Node2D)ClassDB.Instantiate("SpineSprite");
            sprite.Name = childName;
            sprite.Set("skeleton_data_res", data);
            AddChild(sprite);

            // 给 open_to_close → close_to_open 之间加上 0.2s 交叉淡化（mix），避免动画之间硬切"太快"。
            // Spine-Godot API: SpineSprite.get_animation_state_data().set_default_mix(float)
            try
            {
                var stateData = sprite.Call("get_animation_state_data").As<GodotObject>();
                stateData?.Call("set_default_mix", 0.2f);
            }
            catch { /* spine-godot 版本差异时 silent fallback */ }

            return sprite;
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] LilyFlower.InstantiateSpineSprite({childName}) failed: {e.Message}");
            return null;
        }
    }

    private void PlayIdleAnim()
    {
        var whiteReady = PlayAnim(_whiteSprite, "open_idle", loop: true, timeScale: IdleTimeScale);
        var redReady = PlayAnim(_redSprite, "open_idle", loop: true, timeScale: IdleTimeScale);
        if ((!whiteReady || !redReady) && _idleRetryCount++ < 10)
        {
            CallDeferred(nameof(PlayIdleAnim));
            return;
        }

        if (whiteReady || redReady)
        {
            var timer = GetTree()?.CreateTimer(IdleTimeOffset * IdleDelayScale);
            if (timer != null)
            {
                timer.Timeout += RestartIdleForPhaseOffset;
            }
        }
    }

    private void RestartIdleForPhaseOffset()
    {
        if (!IsInstanceValid(this)) return;
        PlayAnim(_whiteSprite, "open_idle", loop: true, timeScale: IdleTimeScale);
        PlayAnim(_redSprite, "open_idle", loop: true, timeScale: IdleTimeScale);
    }

    private static bool PlayAnim(Node2D? sprite, string animName, bool loop, float timeScale = 1.0f)
    {
        if (!TryGetAnimationState(sprite, animName, out var animState)) return false;
        try
        {
            // spine-godot: set_animation(name, loop, track=0)
            var trackEntry = animState!.Call("set_animation", animName, loop, 0).As<GodotObject>();
            if (trackEntry != null && Math.Abs(timeScale - 1.0f) > 0.001f)
            {
                trackEntry.Call("set_time_scale", timeScale);
            }
            return true;
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] LilyFlower.PlayAnim({animName}) failed: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// 在已有动画结束后自动接播下一个（Spine 内建队列）。用于 close_to_open 播完 → open_idle loop。
    /// </summary>
    private static bool QueueAnim(Node2D? sprite, string animName, bool loop)
    {
        if (!TryGetAnimationState(sprite, animName, out var animState)) return false;
        try
        {
            // spine-godot: add_animation(name, delay=0, loop, track=0)
            animState!.Call("add_animation", animName, 0.0f, loop, 0);
            return true;
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] LilyFlower.QueueAnim({animName}) failed: {e.Message}");
            return false;
        }
    }

    private static bool TryGetAnimationState(Node2D? sprite, string animName, out GodotObject? animState)
    {
        animState = null;
        if (sprite == null || !IsInstanceValid(sprite)) return false;

        try
        {
            var skeleton = sprite!.Call("get_skeleton").As<GodotObject>();
            var data = skeleton?.Call("get_data").As<GodotObject>();
            if (data == null || !HasAnimation(data, animName)) return false;

            animState = sprite.Call("get_animation_state").As<GodotObject>();
            return animState != null;
        }
        catch
        {
            return false;
        }
    }

    private static bool HasAnimation(GodotObject skeletonData, string animName)
    {
        try
        {
            return skeletonData.Call("find_animation", animName).As<GodotObject>() != null;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 一代 LilyFlower.setTargetColor 的完整移植：
    ///   1) 正显示的花 set_animation(open_to_close, loop=false)
    ///   2) 监听 closing SpineSprite 的 animation_completed signal（OneShot）
    ///   3) 信号触发 → Visible 切换 + opening.set_animation(close_to_open, false) + add_animation(open_idle, loop=true)
    ///      Spine 引擎自己按动画实际时长衔接 close_to_open → open_idle
    /// 整条链路完全由 Spine 动画时长驱动，没有硬编码 delay。
    /// </summary>
    public void SetRed(bool red)
    {
        if (red == _isRed || _inTransition) return;
        if (_whiteSprite == null || _redSprite == null)
        {
            // 兜底：Spine 没加载成功时退回瞬切
            _isRed = red;
            _whiteSprite?.SetDeferred("visible", !red);
            _redSprite?.SetDeferred("visible", red);
            return;
        }

        _inTransition = true;

        var closing = _isRed ? _redSprite : _whiteSprite;
        var opening = _isRed ? _whiteSprite : _redSprite;

        // Stage 1: 当前花闭合（动画时长由 Spine 决定）
        if (!PlayAnim(closing, "open_to_close", loop: false))
        {
            _isRed = red;
            _whiteSprite.Visible = !red;
            _redSprite.Visible = red;
            _inTransition = false;
            return;
        }

        // Stage 2: 监听 closing 的 animation_completed signal（OneShot：收到一次后自动解绑）
        // spine-godot animation_completed 回调参数: (SpineSprite, SpineAnimationState, SpineTrackEntry)
        Callable onCompleted = Callable.From<GodotObject, GodotObject, GodotObject>((_, _, _) =>
        {
            if (!IsInstanceValid(this)) return;

            closing.Visible = false;
            opening.Visible = true;

            // Stage 3: 新花打开 + 自动接 open_idle loop（Spine 引擎内部队列自己处理衔接）
            PlayAnim(opening, "close_to_open", loop: false);
            QueueAnim(opening, "open_idle", loop: true);

            _isRed = red;
            _inTransition = false;
        });
        closing.Connect("animation_completed", onCompleted, (uint)ConnectFlags.OneShot);
    }
}
