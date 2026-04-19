using System;
using System.Collections.Generic;
using EnderLilies.Scripts.Config;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace EnderLilies.Scripts.Patches;

// ============================================================================
// Lily 能量球 —— 完全对应一代 Lily.java 的 CustomPlayer ORB 配置
// ============================================================================
//
// 一代（StS1 basemod CustomPlayer）的 ORB 配置（D:\slay test\slay\..\Lily.java）：
//
//   ORB_TEXTURES = {
//       "layer5.png", "layer4.png", "layer3.png", "layer2.png", "layer1.png", "layer0.png",
//       "layer5d.png", "layer4d.png", "layer3d.png", "layer2d.png", "layer1d.png"
//   };                                 // 6 light + 5 dark，共 11 张
//   LAYER_SPEED = { -40, -32, 20, -20, 0, -10,   -8, 5, -5, 0 };
//                   <-- light 6 -->              <-- dark 4 -->  （一代只给 10 个速度）
//
//   super(name, ..., ORB_TEXTURES, "vfx.png", LAYER_SPEED, ...);
//
// 一代 basemod CustomEnergyOrbInterface 的行为：
//   - 能量 > 0：画 6 张 light（layer5 底 → layer0 顶），每层按 LIGHT_SPEED 自转
//   - 能量 = 0：画 5 张 dark（layer5d 底 → layer1d）+ layer0 light 顶层
//               （dark 没有 layer0d，所以 layer0 共用 light 版）
//   - 能量增加时（回合开始 / 获得能量）：spawn 一个 vfx.png flash
//       flash 初始 scale=1, alpha=1，每帧 scale += 0.03, alpha -= 0.03，消失
//       → 这就是"每回合发个光"的效果
//
// 二代实现：
//   LilyEnergyCounterController (Node2D, 位置 (64,64) = 128×128 能量球中心)
//   每帧 _Process 累加所有层的旋转角度 + 更新 VFX flash + QueueRedraw
//   _Draw 按能量状态选择 light 或 dark 画 6 层 + 画所有 active flash
//   订阅 PlayerCombatState.EnergyChanged：能量增加时 spawn 新 flash
// ============================================================================

[HarmonyPatch(typeof(NEnergyCounter), "_Ready")]
public static class LilyEnergyCounterPatch
{
    public static void Postfix(NEnergyCounter __instance)
    {
        try
        {
            var player = Traverse.Create(__instance).Field("_player").GetValue<Player>();
            if (player?.Character is not LilyCharacter) return;
            if (__instance.HasNode("LilyEnergyCounterController")) return;

            var ctrl = new LilyEnergyCounterController { Name = "LilyEnergyCounterController" };
            __instance.AddChild(ctrl);
            // 关键：Controller 是 Node2D 自绘 orb；Godot 按子节点顺序绘制，最后 AddChild 的
            // 会画在最上层。把 Controller 移到第一位，让 Layers/EnergyVfx*/Label 都画在 orb 上面
            // （尤其 Label 才是能量数字文字，一定要在 orb 之上）。
            __instance.MoveChild(ctrl, 0);
            ctrl.Initialize(player);
            GD.Print("[EnderLilies] LilyEnergyCounterController attached.");
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] LilyEnergyCounterPatch failed: {e.Message}");
        }
    }
}

/// <summary>
/// 完全按一代 Lily CustomPlayer 的 ORB 机制自绘能量球。
/// 放在 NEnergyCounter（Control, 128×128）下，position = (64, 64) 是表盘中心。
/// </summary>
public partial class LilyEnergyCounterController : Node2D
{
    // ---- LAYER_SPEED 映射（按用户视觉反馈最终版）----
    // 用户反馈：layer0（最内层外框）+ layer5（最外层外框）都不旋转，只有中间层旋转。
    // 一代的 basemod 实际也可能只让中间 4 层转，外两圈静止作为"固定参考"。
    // Light 层速度：索引 = layer0..layer5
    //   layer0 = 0（外框，不转）
    //   layer1 = 6（微动）
    //   layer2 = -20
    //   layer3 = 20
    //   layer4 = -32
    //   layer5 = 0（外框，不转）
    private static readonly float[] LightSpeedsDegPerSec = { 0f, 6f, -20f, 20f, -32f, 0f };
    // Dark 层速度：索引 0=layer1d, 1=layer2d, 2=layer3d, 3=layer4d, 4=layer5d
    //   layer5d = 0（外框，不转）
    private static readonly float[] DarkSpeedsDegPerSec  = { 4f, -4f, -5f, 5f, 0f };

    private Player? _player;

    // 6 张 light（索引 = layer 号 0..5）
    private readonly Texture2D?[] _lightLayers = new Texture2D?[6];
    // 5 张 dark（索引 0 = layer1d，索引 4 = layer5d）
    private readonly Texture2D?[] _darkLayers = new Texture2D?[5];
    // VFX flash 贴图（一代 vfx.png）
    private Texture2D? _vfxTexture;

    // 累积旋转角度（弧度）
    private readonly float[] _lightAngles = new float[6];
    private readonly float[] _darkAngles = new float[5];

    // 活跃的 VFX flash 列表（一代允许多个叠加）
    private readonly List<Flash> _flashes = new();

    private bool _subscribed;

    public void Initialize(Player player)
    {
        _player = player;
        Position = new Vector2(64f, 64f);

        string basePath = LilyAssetPaths.EnergyOrbDirectory;
        // 加载 light
        for (int i = 0; i < 6; i++)
        {
            _lightLayers[i] = TryLoad($"{basePath}layer{i}.png");
        }
        // 加载 dark（文件名 layer1d..layer5d，index 0..4）
        for (int i = 0; i < 5; i++)
        {
            _darkLayers[i] = TryLoad($"{basePath}layer{i + 1}d.png");
        }
        _vfxTexture = TryLoad($"{basePath}vfx.png");

        if (player.PlayerCombatState != null)
        {
            player.PlayerCombatState.EnergyChanged += OnEnergyChanged;
            _subscribed = true;
        }
    }

    private static Texture2D? TryLoad(string path)
    {
        try
        {
            return ResourceLoader.Load<Texture2D>(path);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] Failed to load orb texture {path}: {e.Message}");
            return null;
        }
    }

    public override void _ExitTree()
    {
        if (_subscribed && _player?.PlayerCombatState != null)
        {
            _player.PlayerCombatState.EnergyChanged -= OnEnergyChanged;
            _subscribed = false;
        }
    }

    /// <summary>
    /// 能量增加（回合开始 / 加能量 / 潜能量卡）→ spawn 一个 flash。
    /// 对应一代 basemod CustomEnergyOrbInterface 的 energy vfx 行为。
    /// 每增加 1 点能量 spawn 1 个 flash；从 0 回到 3 会连续 spawn 3 个，
    /// 叠加起来视觉上"饱满明显"。
    /// </summary>
    private void OnEnergyChanged(int oldEnergy, int newEnergy)
    {
        if (newEnergy > oldEnergy && _vfxTexture != null)
        {
            int delta = newEnergy - oldEnergy;
            // 一代能量一般每次 +1，从 0 回到 3 会连续触发 3 次 EnergyChanged；
            // 但若游戏一次性把 Energy 从 0 设到 3（Setter 里 oldEnergy=0/new=3），
            // 我们这里要补 spawn 多个 flash 对应一代"每 +1 点能量一次 flash"的视觉。
            for (int i = 0; i < delta; i++)
            {
                // vfx.png 本身是 256×256，orb 是 128×128。
                // 用户想要扩散最终 "比能量框大一圈多些" ≈ 150~160px → Scale ≈ 0.6
                // 初始 Scale=0.35（256×0.35=90px，比 orb 小，从中心冒出）
                _flashes.Add(new Flash
                {
                    Scale = 0.35f,
                    Alpha = 1.0f,
                    HoldTime = 0.15f,          // 先保持满 alpha 0.15s 再开始衰减（饱满段）
                });
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_player?.PlayerCombatState == null) return;

        float dt = (float)delta;

        // 6 层 light 旋转
        for (int i = 0; i < 6; i++)
        {
            _lightAngles[i] += Mathf.DegToRad(LightSpeedsDegPerSec[i] * dt);
        }
        // 5 层 dark 旋转
        for (int i = 0; i < 5; i++)
        {
            _darkAngles[i] += Mathf.DegToRad(DarkSpeedsDegPerSec[i] * dt);
        }

        // 更新 VFX flash（延长 + 扩大版）：
        //   vfx.png 256×256，orb 128×128。
        //   用户反馈前版寿命偏短、范围偏小 → 放慢 alpha 衰减 + 加快 scale 增长。
        //   Alpha 衰减 0.5/s → 寿命 = Hold 0.15s + decay 2.0s ≈ 2.15s（比前版 1.26s 长 70%）
        //   Scale 增长 0.25/s → 最终 Scale = 0.35 + 0.25 × 2.15 ≈ 0.88
        //     → 最终扩散 256 × 0.88 ≈ 225px，比 orb 128 大 ~1.75 圈（明显比前版 154px 大）
        const float ScaleGrowPerSec = 0.25f;
        const float AlphaDecayPerSec = 0.5f;
        for (int i = _flashes.Count - 1; i >= 0; i--)
        {
            var f = _flashes[i];
            f.Scale += ScaleGrowPerSec * dt;
            if (f.HoldTime > 0f)
            {
                f.HoldTime -= dt;    // 先撑一会儿满 alpha
            }
            else
            {
                f.Alpha -= AlphaDecayPerSec * dt;
            }
            if (f.Alpha <= 0f)
            {
                _flashes.RemoveAt(i);
            }
            else
            {
                _flashes[i] = f;
            }
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_player?.PlayerCombatState == null) return;
        bool hasEnergy = _player.PlayerCombatState.Energy > 0;

        if (hasEnergy)
        {
            // 画 6 张 light，底 → 顶：layer5 → layer4 → ... → layer0
            for (int i = 5; i >= 0; i--)
            {
                DrawLayer(_lightLayers[i], _lightAngles[i]);
            }
        }
        else
        {
            // 画 5 张 dark 底 → 顶：layer5d → layer4d → ... → layer1d
            // dark 数组索引：0=layer1d, 1=layer2d, 2=layer3d, 3=layer4d, 4=layer5d
            // 所以底 → 顶顺序：index 4 → 3 → 2 → 1 → 0
            for (int i = 4; i >= 0; i--)
            {
                DrawLayer(_darkLayers[i], _darkAngles[i]);
            }
            // layer0 (light) 作为顶层（dark 版没 layer0）
            DrawLayer(_lightLayers[0], _lightAngles[0]);
        }

        // 画所有活跃的 VFX flash（在 orb 之上，居中、带 scale）
        if (_vfxTexture != null && _flashes.Count > 0)
        {
            var texSize = new Vector2(_vfxTexture.GetWidth(), _vfxTexture.GetHeight());
            foreach (var f in _flashes)
            {
                DrawSetTransform(Vector2.Zero, 0f, new Vector2(f.Scale, f.Scale));
                DrawTexture(_vfxTexture, -texSize * 0.5f, new Color(1f, 1f, 1f, f.Alpha));
            }
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }

    /// <summary>以中心对齐 + 指定旋转角度绘制一张贴图。</summary>
    private void DrawLayer(Texture2D? tex, float angleRad)
    {
        if (tex == null) return;
        DrawSetTransform(Vector2.Zero, angleRad, Vector2.One);
        var size = new Vector2(tex.GetWidth(), tex.GetHeight());
        DrawTexture(tex, -size * 0.5f, Colors.White);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private struct Flash
    {
        public float Scale;
        public float Alpha;
        public float HoldTime; // 保持满 alpha 的剩余秒数；衰减前的"饱满段"
    }
}
