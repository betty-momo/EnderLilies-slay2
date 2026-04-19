using System;
using System.Collections.Generic;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Runs;

namespace EnderLilies.Scripts.Patches;

// ============================================================================
// Lily 专属鼠标 + 星尘粒子尾迹（对应一代 LilyCursorPatch + LilyCursorTrail）
// ============================================================================
//
// 一代（LibGDX）逻辑：
//   游戏本来就没有系统 cursor，每帧在 GameCursor.render 里自己画光标贴图。
//   一代 patch GameCursor.update/render，加上粒子 + 换 cursor.png。永不失效。
//
// 二代（Godot 4）的坑：
//   Godot 默认用 OS cursor + Control.MouseDefaultCursorShape 自动切 CursorShape，
//   任何代码都可以调 Input.SetCustomMouseCursor(null, ...) 把 cursor 重置。
//   所以"只替换一次 OS cursor"的方案会被反复打断（点按钮 / 切场景 / UI 动画都可能）。
//
// 解决：一劳永逸，跟一代一模一样的思路 —— "自己画 cursor"。
//   1. Input.MouseMode = Hidden  → 系统 cursor 完全消失，**任何代码都无法 reset
//      一个不存在的东西**。
//   2. LilyCursorOverlay 每帧在 CanvasLayer 上画 cursor.png 到鼠标位置。
//      这是"游戏自己画"的等价实现。
//   3. 粒子尾迹跟一代一样：鼠标位移 > 5px 生成一个；0.6s 寿命；加法混合发光。
//
// 性能：每帧只多 1 次 DrawTexture + 粒子的 DrawRect 循环；无任何 native cursor 调用。
//
// 资源：
//   res://EnderLilies/images/ui/cursor.png    ← 缺失时保留系统 cursor + 仅粒子尾迹
// ============================================================================

[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.SetRunState))]
public static class LilyCursorAttachPatch
{
    public static void Postfix(NRunMusicController __instance, IRunState runState)
    {
        try
        {
            if (runState == null) return;
            foreach (var player in runState.Players)
            {
                if (player?.Character is LilyCharacter)
                {
                    LilyCursorController.Attach(__instance);
                    return;
                }
            }
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] LilyCursor attach failed: {e.Message}");
        }
    }
}

[HarmonyPatch(typeof(NRunMusicController), "_ExitTree")]
public static class LilyCursorDetachPatch
{
    public static void Prefix()
    {
        LilyCursorController.Detach();
    }
}

public static class LilyCursorController
{
    private const string CursorPath = "res://EnderLilies/images/ui/cursor.png";

    private static LilyCursorOverlay? _overlay;
    private static Input.MouseModeEnum _savedMouseMode;
    private static bool _mouseModeChanged;

    // 光标贴图缓存，供 overlay 每帧 DrawTexture 使用。
    internal static Texture2D? CursorTex;

    /// <summary>
    /// 是否应该隐藏系统 cursor 并自绘 —— 仅当 Lily 贴图成功加载时 true。
    /// overlay._Process 每帧读这个值来守护 MouseMode（游戏会把 MouseMode 重置回 Visible）。
    /// </summary>
    internal static bool ShouldHideSystemCursor;

    public static void Attach(Node host)
    {
        if (_overlay != null) return; // 幂等

        // 1. 载入光标贴图
        if (ResourceLoader.Exists(CursorPath))
        {
            try
            {
                CursorTex = ResourceLoader.Load<Texture2D>(CursorPath, null, ResourceLoader.CacheMode.Reuse);
            }
            catch (Exception e)
            {
                GD.PrintErr($"[EnderLilies] Cursor texture load failed: {e.Message}");
            }
        }

        // 2. 保存原始 MouseMode 以便退出时还原；立即切 Hidden
        if (CursorTex != null)
        {
            _savedMouseMode = Input.MouseMode;
            Input.MouseMode = Input.MouseModeEnum.Hidden;
            ShouldHideSystemCursor = true;
            _mouseModeChanged = true;
            GD.Print("[EnderLilies] System cursor hidden; Lily cursor drawn manually.");
        }

        // 3. overlay：每帧守护 MouseMode + 画粒子 + 画 cursor
        _overlay = new LilyCursorOverlay { Name = "LilyCursorOverlay" };
        host.AddChild(_overlay);
    }

    public static void Detach()
    {
        ShouldHideSystemCursor = false;
        if (_mouseModeChanged)
        {
            try { Input.MouseMode = _savedMouseMode; } catch { /* ignore */ }
            _mouseModeChanged = false;
        }
        CursorTex = null;

        if (_overlay != null && GodotObject.IsInstanceValid(_overlay))
        {
            _overlay.QueueFree();
        }
        _overlay = null;
    }
}

/// <summary>
/// Lily cursor + 尾迹的绘制节点。放在一个 CanvasLayer 里，用两个子 Node2D：
///   - _particleCanvas: 加法混合（发光），画星尘粒子
///   - _cursorCanvas:   默认混合，画 cursor.png 到鼠标位置（盖在粒子之上）
/// 这是一代 GameCursor.render 的等价实现。无任何 native cursor API 调用。
/// </summary>
public partial class LilyCursorOverlay : CanvasLayer
{
    private const float SpawnDistanceThreshold = 5f;
    private const float ParticleLife = 0.6f;
    private const float DriftMax = 30f;

    private readonly List<Particle> _particles = new();
    private Vector2 _currentMousePos;
    private bool _hasLast;

    private Node2D? _particleCanvas;
    private Node2D? _cursorCanvas;

    public override void _Ready()
    {
        Layer = 200; // 尽量靠上，盖过其他 UI

        // 粒子层：加法混合（一代 sb.setBlendFunction(770, 1) 的等价）
        _particleCanvas = new Node2D { Name = "Particles" };
        _particleCanvas.Material = new CanvasItemMaterial
        {
            BlendMode = CanvasItemMaterial.BlendModeEnum.Add
        };
        AddChild(_particleCanvas);
        _particleCanvas.Draw += OnParticlesDraw;

        // Cursor 层：默认混合，画在粒子上面
        _cursorCanvas = new Node2D { Name = "Cursor", ZIndex = 1 };
        AddChild(_cursorCanvas);
        _cursorCanvas.Draw += OnCursorDraw;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;

        // 0. 守护 MouseMode = Hidden —— 游戏/BaseLib 可能在某些 UI 切换时把 MouseMode
        //    改回 Visible（用户实测"系统 cursor 和 Lily cursor 同时出现"就是这种情况）。
        //    每帧一次字段比较 + 偶尔枚举赋值，开销远小于 SetCustomMouseCursor（后者涉及
        //    GPU 纹理上传）。对 Spine 动画性能无影响。
        if (LilyCursorController.ShouldHideSystemCursor && Input.MouseMode != Input.MouseModeEnum.Hidden)
        {
            Input.MouseMode = Input.MouseModeEnum.Hidden;
        }

        // 1. 读取鼠标位置并在位移 > 阈值时生成粒子
        var viewport = GetViewport();
        if (viewport != null)
        {
            var pos = viewport.GetMousePosition();
            if (_hasLast)
            {
                if (pos.DistanceTo(_currentMousePos) > SpawnDistanceThreshold)
                {
                    SpawnParticle(pos);
                }
            }
            else
            {
                _hasLast = true;
            }
            _currentMousePos = pos;
        }

        // 2. 更新每个粒子；过期移除
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Position += p.Velocity * dt;
            p.Remaining -= dt;
            if (p.Remaining <= 0f)
            {
                _particles.RemoveAt(i);
            }
            else
            {
                p.Alpha = 0.6f * (p.Remaining / ParticleLife);
                _particles[i] = p;
            }
        }

        // 3. 请求重绘两个 canvas
        _particleCanvas?.QueueRedraw();
        _cursorCanvas?.QueueRedraw();
    }

    private void SpawnParticle(Vector2 pos)
    {
        var rng = new RandomNumberGenerator();
        rng.Randomize();
        _particles.Add(new Particle
        {
            Position = pos,
            Velocity = new Vector2(rng.RandfRange(-DriftMax, DriftMax), rng.RandfRange(-DriftMax, DriftMax)),
            Size = rng.RandfRange(2f, 5f),
            Remaining = ParticleLife,
            Alpha = 0.6f
        });
    }

    private void OnParticlesDraw()
    {
        if (_particleCanvas == null) return;
        foreach (var p in _particles)
        {
            var col = new Color(1f, 1f, 1f, p.Alpha);
            var rect = new Rect2(p.Position - new Vector2(p.Size / 2f, p.Size / 2f), new Vector2(p.Size, p.Size));
            _particleCanvas.DrawRect(rect, col, filled: true);
        }
    }

    /// <summary>
    /// 每帧在鼠标位置画 cursor.png —— 对应一代 GameCursor.render 的"自己画光标"。
    /// 贴图中心对齐鼠标（跟一代 hotspot = 图标中心一致）。
    /// </summary>
    private void OnCursorDraw()
    {
        if (_cursorCanvas == null) return;
        var tex = LilyCursorController.CursorTex;
        if (tex == null) return;
        var size = new Vector2(tex.GetWidth(), tex.GetHeight());
        _cursorCanvas.DrawTexture(tex, _currentMousePos - size / 2f);
    }

    private struct Particle
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Size;
        public float Remaining;
        public float Alpha;
    }
}
