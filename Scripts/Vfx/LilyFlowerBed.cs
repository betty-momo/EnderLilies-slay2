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
    // 一代 Lily.java initFlowerSystem 里的 6 朵花 (x, y, scale, foreground)
    // y 值沿用一代（向上为正），二代 Godot 坐标 y 向下为正，Initialize 里取反。
    private static readonly (float X, float Y, float Scale, bool Fg)[] FlowerLayout =
    {
        (-140f,  40f, 0.8f, false),  // 背景 · 左上
        ( 140f,  30f, 0.7f, false),  // 背景 · 右上
        (  65f,  25f, 0.6f, false),  // 背景 · 中右
        (-100f,  -5f, 1.1f, true ),  // 前景 · 左下
        (  80f, -20f, 1.2f, true ),  // 前景 · 右下
        ( -20f, -30f, 0.9f, true ),  // 前景 · 中下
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

        foreach (var pos in FlowerLayout)
        {
            // ZIndex 层级（一代渲染顺序：背景花 → 守护者 → Lily → 前景花）：
            //   -2 = 背景花（最底）
            //   -1 = 守护者 SpineSprite (GuardianFormationManager)
            //    0 = Lily SpineSprite（默认）
            //   +1 = 前景花（最顶，遮挡 Lily 身体前部）
            var flower = new LilyFlower
            {
                Name = $"Flower_{_flowers.Count}",
                Position = new Vector2(pos.X, -pos.Y),  // 一代 y 向上 → 二代 y 向下
                Scale = new Vector2(pos.Scale, pos.Scale),
                ZIndex = pos.Fg ? 1 : -2,
            };
            AddChild(flower);
            flower.Initialize(whiteData, redData);
            _flowers.Add(flower);
        }

        SetRedCount(initialErosion / 10);
        _initialized = true;
        GD.Print($"[EnderLilies] LilyFlowerBed initialized with {_flowers.Count} flowers.");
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
    private Node2D? _whiteSprite;
    private Node2D? _redSprite;
    private bool _isRed;
    private bool _inTransition;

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
        PlayAnim(_whiteSprite, "open_idle", loop: true);
        PlayAnim(_redSprite, "open_idle", loop: true);
    }

    private static void PlayAnim(Node2D? sprite, string animName, bool loop)
    {
        if (sprite == null) return;
        try
        {
            var animState = sprite.Call("get_animation_state").As<GodotObject>();
            // spine-godot: set_animation(name, loop, track=0)
            animState?.Call("set_animation", animName, loop, 0);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] LilyFlower.PlayAnim({animName}) failed: {e.Message}");
        }
    }

    /// <summary>
    /// 在已有动画结束后自动接播下一个（Spine 内建队列）。用于 close_to_open 播完 → open_idle loop。
    /// </summary>
    private static void QueueAnim(Node2D? sprite, string animName, bool loop)
    {
        if (sprite == null) return;
        try
        {
            var animState = sprite.Call("get_animation_state").As<GodotObject>();
            // spine-godot: add_animation(name, delay=0, loop, track=0)
            animState?.Call("add_animation", animName, 0.0f, loop, 0);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] LilyFlower.QueueAnim({animName}) failed: {e.Message}");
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
        PlayAnim(closing, "open_to_close", loop: false);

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
