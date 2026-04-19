using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using EnderLilies.Scripts.GameActions;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Orbs;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Orbs;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Runs;

namespace EnderLilies.Scripts.Patches;

// ============================================================================
// 隐藏原版 Lily 玩家的弧形 orb 布局：tooltip/视觉都由 overlay 的固定 Slot 独占。
// NOrbManager 是 NCreature 的子节点，Visible=false 即可隐藏 orb 图标；
// 右键召唤走的是 NHandCardHolder（RightClickSummonPatch），orb 节点是否可见不影响。
// ============================================================================
[HarmonyPatch(typeof(NOrbManager), "_Ready")]
public static class NOrbManagerHidePatch
{
    public static void Postfix(NOrbManager __instance)
    {
        try
        {
            if (__instance.GetParentOrNull<NCreature>() is not { } nCreature) return;
            if (!LocalContext.IsMe(nCreature.Entity?.Player)) return;
            if (nCreature.Entity?.Player?.Character is not LilyCharacter) return;
            __instance.Visible = false;
            GD.Print("[EnderLilies] Lily NOrbManager hidden (overlay slots take over).");
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] NOrbManagerHidePatch failed: {e.Message}");
        }
    }
}

// ============================================================================
// 战斗 UI 总体 Overlay
// ============================================================================
//
// 设计：所有 Lily 专用 HUD（奥义槽 / 侵蚀 Label / 3 个 Orb Frame）统一放在一个
// Godot 场景 `lily_combat_overlay.tscn` 中，用户可在 Godot editor 里拖动调整
// 位置大小。运行时由 Harmony patch 在 NCombatUi.Activate 时 Instantiate 并 AddChild。
//
// Scene 结构（纯 Godot 类型，不含脚本）：
//   LilyCombatOverlay (Control, anchor 全屏)
//   ├── UltimateGauge (TextureRect)    ← 由 Controller 按 gauge 值切换 texture
//   ├── ErosionLabel  (Label)          ← 由 Controller 订阅 ErosionManager 更新
//   └── OrbSlotsContainer (HBoxContainer)
//       ├── OrbSlot1 (TextureRect, texture=frame.png)  ← Slot 接收左键触发奥义
//       │   └── Icon (TextureRect, 空)                 ← Controller 填 NOrb.Model.Icon
//       ├── OrbSlot2/Icon
//       └── OrbSlot3/Icon
//
// 一代巧思（见 BlackKnightOrb.render / EmptyOrbSlotPatch）：
//   - 空槽: frame alpha=0.5（半透明）
//   - 有 orb 未满奥义: frame modulate=White（正常）
//   - 有 orb 且满奥义: frame modulate=OrbModel.UltimateAccentColor（黑骑士红 / 席尔金）
//   - 左键点击满奥义槽: 触发 orb.Evoke + UltimateManager.ConsumeGauge。
// ============================================================================

[HarmonyPatch(typeof(NCombatUi), nameof(NCombatUi.Activate))]
public static class LilyCombatOverlayPatch
{
    public static void Postfix(NCombatUi __instance, CombatState state)
    {
        var me = LocalContext.GetMe(state);
        if (me?.Character is not LilyCharacter) return;
        if (__instance.GetNodeOrNull("LilyCombatOverlay") != null) return; // 幂等

        LilyCombatOverlayController.Attach(__instance, state);
    }
}

/// <summary>
/// 每次 NOrbManager 更新 orb 视觉时同步刷新 overlay 里 3 个 slot 内部的 Icon 贴图。
/// </summary>
[HarmonyPatch(typeof(NOrbManager), nameof(NOrbManager.UpdateVisuals), typeof(OrbEvokeType))]
public static class NOrbManagerSlotSyncPatch
{
    public static void Postfix(NOrbManager __instance, OrbEvokeType evokeType)
    {
        if (!__instance.IsLocal) return;
        LilyCombatOverlayController.RefreshSlots(__instance);
    }
}

/// <summary>
/// 静态 Controller：负责 Lily 战斗 overlay 的节点查找、订阅、刷新。
/// 所有显示逻辑在这里，UI 节点结构交给 tscn 让用户在 editor 里调。
/// </summary>
public static class LilyCombatOverlayController
{
    private const int GaugeFrameCount = 15;
    private static readonly string OverlayPath = "res://EnderLilies/scenes/lily_combat_overlay.tscn";

    private static Control? _overlay;
    private static TextureRect? _gauge;
    private static Label? _erosion;
    private static Player? _player;
    private static readonly TextureRect?[] _slots = new TextureRect?[3];
    private static readonly TextureRect?[] _slotIcons = new TextureRect?[3];
    // 每个 slot 当前对应的 orb model（null = 空槽）。用于点击时触发奥义，以及满奥义染色。
    private static readonly CustomOrbModel?[] _slotOrbs = new CustomOrbModel?[3];
    // 用于 NHoverTipSet 显示完整 orb hover tip（含 smart description + 动态数值）。
    private static readonly OrbModel?[] _slotModels = new OrbModel?[3];

    private static Texture2D?[]? _cachedGaugeFrames;
    private static Action<int, int>? _gaugeListener;
    private static Action<int, int>? _erosionListener;

    private static readonly FieldInfo? _orbsField =
        typeof(NOrbManager).GetField("_orbs", BindingFlags.NonPublic | BindingFlags.Instance);

    private static readonly Color EmptySlotColor = new Color(1f, 1f, 1f, 0.5f);

    public static void Attach(NCombatUi combatUi, CombatState state)
    {
        try
        {
            _player = LocalContext.GetMe(state);
            if (_player?.Character is not LilyCharacter) return;

            var ps = GD.Load<PackedScene>(OverlayPath);
            if (ps == null)
            {
                GD.PrintErr($"[EnderLilies] overlay tscn missing at {OverlayPath}");
                return;
            }

            _overlay = ps.Instantiate<Control>();
            _overlay.Name = "LilyCombatOverlay";
            combatUi.AddChild(_overlay);

            _gauge = _overlay.GetNodeOrNull<TextureRect>("UltimateGauge");
            _erosion = _overlay.GetNodeOrNull<Label>("ErosionLabel");
            // 战斗 overlay 里的 ErosionLabel 由 LilyGlobalHudController 的全局 Label 接管，
            // 这里直接隐藏避免重叠（用户不需要改 tscn 场景）。
            if (_erosion != null) _erosion.Visible = false;
            for (int i = 0; i < 3; i++)
            {
                _slots[i] = _overlay.GetNodeOrNull<TextureRect>($"OrbSlotsContainer/OrbSlot{i + 1}");
                _slotIcons[i] = _overlay.GetNodeOrNull<TextureRect>($"OrbSlotsContainer/OrbSlot{i + 1}/Icon");
                WireSlotInput(i);
            }

            GD.Print($"[EnderLilies] Overlay attached. gauge={(_gauge != null)} erosion={(_erosion != null)} " +
                     $"slots={(_slots[0] != null)}/{(_slots[1] != null)}/{(_slots[2] != null)}");

            // Listeners
            // gauge 变化既影响 gauge 图本身，也影响满/未满时 frame 的染色，所以两个都刷
            _gaugeListener = (_, _) => { RefreshGauge(); RefreshTints(); };
            UltimateManager.AddListener(_player, _gaugeListener);

            _erosionListener = (_, _) => RefreshErosion();
            ErosionManager.AddListener(_player, _erosionListener);

            // Initial refresh
            RefreshGauge();
            RefreshErosion();
            RefreshSlots(null); // slot icon 初始清空（还没召唤）

            // 战斗结束 overlay 被释放时自动清理
            _overlay.TreeExiting += Detach;
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] LilyCombatOverlayController.Attach failed: {e.Message}\n{e.StackTrace}");
        }
    }

    private static void Detach()
    {
        if (_gaugeListener != null) UltimateManager.RemoveListener(_player, _gaugeListener);
        if (_erosionListener != null) ErosionManager.RemoveListener(_player, _erosionListener);
        _gaugeListener = null;
        _erosionListener = null;
        _overlay = null;
        _gauge = null;
        _erosion = null;
        _player = null;
        for (int i = 0; i < 3; i++)
        {
            _slots[i] = null;
            _slotIcons[i] = null;
            _slotOrbs[i] = null;
            _slotModels[i] = null;
        }
    }

    /// <summary>
    /// 把 Slot 的 MouseFilter 改成 Stop 并订阅 GuiInput；Icon 的 MouseFilter 保持 Ignore，
    /// 让鼠标事件直接落到 Slot 上（避免 hover 时 Icon 吃掉）。
    /// </summary>
    private static void WireSlotInput(int idx)
    {
        var slot = _slots[idx];
        if (slot == null) return;
        slot.MouseFilter = Control.MouseFilterEnum.Stop;
        var icon = _slotIcons[idx];
        if (icon != null) icon.MouseFilter = Control.MouseFilterEnum.Ignore;

        int capturedIdx = idx;
        slot.GuiInput += ev => OnSlotInput(capturedIdx, ev);
        slot.MouseEntered += () => ShowSlotHoverTip(capturedIdx);
        slot.MouseExited += () => HideSlotHoverTip(capturedIdx);
    }

    /// <summary>
    /// 一代 BlackKnightOrb.update：满奥义 + 左键点击触发 triggerUltimate。
    /// 二代我们收到 Slot 的 GuiInput 做同样的事。
    /// </summary>
    private static void OnSlotInput(int idx, InputEvent ev)
    {
        if (ev is not InputEventMouseButton mb) return;
        if (!mb.Pressed || mb.ButtonIndex != MouseButton.Left) return;
        var orb = _slotOrbs[idx];
        if (orb == null) return;
        if (!CombatManager.Instance.IsInProgress || !CombatManager.Instance.IsPlayPhase) return;

        var player = orb.Owner;
        if (player == null) return;
        if (!LocalContext.IsMe(player)) return;
        if (!UltimateManager.IsFullFor(player)) return; // 未满：静默（tooltip 仍会显示描述）
        if (player.PlayerCombatState == null) return;
        if (idx < 0 || idx >= player.PlayerCombatState.OrbQueue.Orbs.Count) return;
        if (player.PlayerCombatState.OrbQueue.Orbs[idx].Id != orb.Id) return;

        RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(new LilyGuardianUltimateAction(player, idx));
        // 消耗事件避免穿透到下面的 UI
        _overlay?.GetViewport()?.SetInputAsHandled();
    }

    private static async Task TriggerUltimateAsync(CustomOrbModel orb, Player player)
    {
        try
        {
            if (!LocalContext.NetId.HasValue) return;
            var ctx = new HookPlayerChoiceContext(
                player, LocalContext.NetId.Value, GameActionType.CombatPlayPhaseOnly);
            orb.Trigger();
            await orb.Evoke(ctx);
        }
        catch (Exception e)
        {
            Log.Error($"[EnderLilies] Ultimate evoke failed: {e.Message}");
        }
    }

    private static void RefreshGauge()
    {
        if (_gauge == null) return;
        var frames = GetGaugeFrames();
        int gauge = UltimateManager.GetGauge(_player);
        int idx = (int)((float)gauge / UltimateManager.MaxGauge * (GaugeFrameCount - 1));
        idx = Mathf.Clamp(idx, 0, GaugeFrameCount - 1);
        if (frames[idx] != null)
        {
            _gauge.Texture = frames[idx];
        }
    }

    private static void RefreshErosion()
    {
        if (_erosion == null) return;
        _erosion.Text = $"侵蚀: {ErosionManager.GetErosion(_player)}/{ErosionManager.MaxErosion}";
    }

    /// <summary>
    /// 把 NOrbManager._orbs[i].Model.Icon 填到 overlay 里对应 Slot 的 Icon TextureRect。
    /// 若某个 slot 对应的 orb 不存在 / 为空槽（Model=null），则清空该 Icon。
    /// </summary>
    public static void RefreshSlots(NOrbManager? manager)
    {
        if (_overlay == null) return;

        List<NOrb>? orbs = null;
        if (manager != null && _orbsField != null)
        {
            orbs = _orbsField.GetValue(manager) as List<NOrb>;
        }

        for (int i = 0; i < 3; i++)
        {
            var iconRect = _slotIcons[i];
            var slot = _slots[i];

            OrbModel? model = null;
            if (orbs != null && i < orbs.Count) model = orbs[i].Model;

            _slotOrbs[i] = model as CustomOrbModel;
            _slotModels[i] = model;

            if (iconRect != null) iconRect.Texture = model?.Icon;

            // 如果 model 发生变化而用户正在 hover，先移除旧的 hover tip。
            if (slot != null) NHoverTipSet.Remove(slot);
        }

        RefreshTints();
    }

    /// <summary>
    /// 根据每个 slot 当前的 orb 情况和 UltimateManager.IsFull 更新 Modulate：
    ///   - 空槽            → alpha=0.5（一代半透明空框）
    ///   - 有 orb 未满奥义 → White（正常）
    ///   - 有 orb 且奥义满 → orb.UltimateAccentColor（黑骑士红/席尔金）
    /// </summary>
    private static void RefreshTints()
    {
        bool ultFull = UltimateManager.IsFullFor(_player);
        for (int i = 0; i < 3; i++)
        {
            var slot = _slots[i];
            if (slot == null) continue;
            var orb = _slotOrbs[i];
            if (orb == null)
            {
                slot.Modulate = EmptySlotColor;
            }
            else if (ultFull)
            {
                slot.Modulate = orb.UltimateAccentColor;
            }
            else
            {
                slot.Modulate = Colors.White;
            }
        }
    }

    /// <summary>
    /// 鼠标进入 Slot 时显示 STS2 原生 hover tip（MegaRichTextLabel 渲染 [gold]/[blue] 标签）。
    /// 优先使用 SmartDescription（含动态 Passive/Evoke 数值）；若 model 未 mutable 则回落到 DumbHoverTip。
    /// </summary>
    private static void ShowSlotHoverTip(int idx)
    {
        var slot = _slots[idx];
        if (slot == null) return;
        NHoverTipSet.Remove(slot);
        var model = _slotModels[idx];
        if (model == null) return;

        try
        {
            var tips = model.HoverTips;
            NHoverTipSet.CreateAndShow(slot, tips, HoverTip.GetHoverTipAlignment(slot));
        }
        catch
        {
            // model 可能未 mutable（Owner 未设置）——此时只显示无数值版本。
            NHoverTipSet.CreateAndShow(slot, model.DumbHoverTip, HoverTip.GetHoverTipAlignment(slot));
        }
    }

    private static void HideSlotHoverTip(int idx)
    {
        var slot = _slots[idx];
        if (slot == null) return;
        NHoverTipSet.Remove(slot);
    }

    private static Texture2D?[] GetGaugeFrames()
    {
        if (_cachedGaugeFrames != null) return _cachedGaugeFrames;
        _cachedGaugeFrames = new Texture2D?[GaugeFrameCount];
        for (int i = 0; i < GaugeFrameCount; i++)
        {
            var path = $"res://EnderLilies/images/gauge/gauge_{i}.png";
            if (ResourceLoader.Exists(path))
            {
                _cachedGaugeFrames[i] = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
            }
        }
        return _cachedGaugeFrames;
    }
}
