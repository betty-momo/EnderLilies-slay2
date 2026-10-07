using System;
using System.Collections.Generic;
using System.Reflection;
using EnderLilies.Scripts.GameActions;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Vfx;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Orbs;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;

namespace EnderLilies.Scripts.Patches;

// ============================================================================
// 隐藏原版 Lily 玩家的弧形 orb 布局：tooltip/视觉都由 overlay 的固定 Slot 独占。
// NOrbManager 是 NCreature 的子节点，Visible=false 即可隐藏 orb 图标。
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

[HarmonyPatch(typeof(NOrbManager), "OnCombatSetup")]
public static class NOrbManagerInitialGuardianSyncPatch
{
    public static void Postfix(NOrbManager __instance)
    {
        LilyNativeOrbManagerSync.SyncExistingQueueModels(__instance);
    }
}

[HarmonyPatch(typeof(NOrbManager), nameof(NOrbManager.AddOrbAnim))]
public static class NOrbManagerAddOrbAnimSyncPatch
{
    public static void Prefix(NOrbManager __instance)
    {
        LilyNativeOrbManagerSync.EnsureSlotNodes(__instance);
    }
}

[HarmonyPatch(typeof(NOrbManager), nameof(NOrbManager.EvokeOrbAnim))]
public static class NOrbManagerMissingEvokeAnchorPatch
{
    public static bool Prefix(NOrbManager __instance, OrbModel orb)
    {
        return LilyNativeOrbManagerSync.EnsureEvokeAnchor(__instance, orb);
    }
}

internal static class LilyNativeOrbManagerSync
{
    private static readonly FieldInfo? OrbsField =
        typeof(NOrbManager).GetField("_orbs", BindingFlags.NonPublic | BindingFlags.Instance);

    public static void SyncExistingQueueModels(NOrbManager manager)
    {
        if (!TryGetLilyOrbState(manager, out var player, out var queueOrbs, out var nativeOrbs)) return;
        if (player?.PlayerCombatState?.OrbQueue == null) return;

        EnsureSlotNodes(manager, nativeOrbs, player.PlayerCombatState.OrbQueue.Capacity);
        if (!TryGetLilyOrbState(manager, out _, out queueOrbs, out nativeOrbs)) return;

        for (int i = 0; i < queueOrbs.Count; i++)
        {
            var model = queueOrbs[i];
            if (nativeOrbs.Any(nativeOrb => HasModel(nativeOrb, model))) continue;

            var slot = FindReusableSlot(nativeOrbs, queueOrbs, i);
            if (slot == null) continue;

            AssignModel(slot, model);
        }
    }

    public static void EnsureSlotNodes(NOrbManager manager)
    {
        if (!TryGetLilyOrbState(manager, out var player, out _, out var nativeOrbs)) return;
        if (player?.PlayerCombatState?.OrbQueue == null) return;
        EnsureSlotNodes(manager, nativeOrbs, player.PlayerCombatState.OrbQueue.Capacity);
    }

    public static bool EnsureEvokeAnchor(NOrbManager manager, OrbModel orb)
    {
        var player = GetPlayer(manager);
        if (player?.Character is not LilyCharacter) return true;
        if (orb is not AbstractGuardianOrb) return true;
        if (player.PlayerCombatState?.OrbQueue == null) return true;
        if (!TryGetNativeOrbs(manager, out var nativeOrbs)) return true;
        if (nativeOrbs.Any(nativeOrb => HasModel(nativeOrb, orb))) return true;

        EnsureSlotNodes(manager, nativeOrbs, player.PlayerCombatState.OrbQueue.Capacity);
        if (!TryGetNativeOrbs(manager, out nativeOrbs)) return true;

        var queueOrbs = player.PlayerCombatState.OrbQueue.Orbs;
        var reusable = FindReusableSlot(nativeOrbs, queueOrbs);
        if (reusable != null)
        {
            AssignModel(reusable, orb);
            return true;
        }

        GD.PrintErr($"[EnderLilies] Missing native NOrb anchor for evoked guardian {orb.Id}; skipping native evoke animation to keep action flow alive.");
        return false;
    }

    private static void EnsureSlotNodes(NOrbManager manager, List<NOrb> nativeOrbs, int capacity)
    {
        int missing = Math.Max(0, capacity - nativeOrbs.Count);
        if (missing > 0)
        {
            manager.AddSlotAnim(missing);
        }
    }

    private static bool TryGetLilyOrbState(
        NOrbManager manager,
        out Player? player,
        out IReadOnlyList<OrbModel> queueOrbs,
        out List<NOrb> nativeOrbs)
    {
        player = null;
        queueOrbs = Array.Empty<OrbModel>();
        nativeOrbs = new List<NOrb>();

        player = GetPlayer(manager);
        if (player?.Character is not LilyCharacter) return false;
        var orbQueue = player.PlayerCombatState?.OrbQueue;
        if (orbQueue == null) return false;
        if (!TryGetNativeOrbs(manager, out nativeOrbs)) return false;

        queueOrbs = orbQueue.Orbs;
        return true;
    }

    private static bool TryGetNativeOrbs(NOrbManager manager, out List<NOrb> nativeOrbs)
    {
        nativeOrbs = new List<NOrb>();
        if (OrbsField?.GetValue(manager) is not List<NOrb> list) return false;
        nativeOrbs = list;
        return true;
    }

    private static Player? GetPlayer(NOrbManager manager)
    {
        return manager.GetParentOrNull<NCreature>()?.Entity?.Player;
    }

    private static bool HasModel(NOrb? nativeOrb, OrbModel model)
    {
        if (nativeOrb == null) return false;
        return ReferenceEquals(nativeOrb.Model, model);
    }

    private static NOrb? FindReusableSlot(
        List<NOrb> nativeOrbs,
        IReadOnlyList<OrbModel> queueOrbs,
        int preferredIndex = -1)
    {
        var preferred = preferredIndex >= 0 && preferredIndex < nativeOrbs.Count
            ? nativeOrbs[preferredIndex]
            : null;
        if (CanReuseSlot(preferred, queueOrbs)) return preferred;

        return nativeOrbs.FirstOrDefault(nativeOrb => CanReuseSlot(nativeOrb, queueOrbs));
    }

    private static bool CanReuseSlot(NOrb? nativeOrb, IReadOnlyList<OrbModel> queueOrbs)
    {
        if (nativeOrb == null) return false;
        var model = nativeOrb.Model;
        return model == null || !queueOrbs.Any(queueOrb => ReferenceEquals(queueOrb, model));
    }

    private static void AssignModel(NOrb nativeOrb, OrbModel model)
    {
        nativeOrb.ReplaceOrb(model);
    }
}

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

[HarmonyPatch(typeof(NCombatUi), "_Input")]
public static class LilyCombatOverlayHotkeyPatch
{
    public static void Postfix(InputEvent inputEvent)
    {
        LilyCombatOverlayController.HandleHotkeyInput(inputEvent);
    }
}

/// <summary>
/// 每次 NOrbManager 更新 orb 视觉时同步刷新 overlay 里 6 个 slot 内部的 Icon 贴图。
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
    private const int MaxOrbSlots = 6;
    private const int VisibleOrbSlots = 3;
    private static readonly string OverlayPath = "res://EnderLilies/scenes/lily_combat_overlay.tscn";

    private static Control? _overlay;
    private static Label? _pageLabel;
    private static TextureRect? _gaugeLeft;
    private static TextureRect? _gaugeRight;
    private static Label? _erosion;
    private static ElaineTopCardPreviewBubble? _elainePreview;
    private static Player? _player;
    private static readonly TextureRect?[] _slots = new TextureRect?[MaxOrbSlots];
    private static readonly TextureRect?[] _slotIcons = new TextureRect?[MaxOrbSlots];
    private static readonly Label?[] _slotKeyLabels = new Label?[MaxOrbSlots];
    private static readonly CustomOrbModel?[] _slotOrbs = new CustomOrbModel?[MaxOrbSlots];
    private static readonly OrbModel?[] _slotModels = new OrbModel?[MaxOrbSlots];
    private static readonly Key[] SlotHotkeys = { Key.F, Key.G, Key.H };
    private static readonly string[] SlotHotkeyLabels = { "F", "G", "H" };
    private const Key PageToggleHotkey = Key.J;
    private const int UltimateInputSuppressMs = 150;
    private static int _visiblePage;
    private static readonly HashSet<Key> _pressedUltimateHotkeys = new();
    private static bool _ultimateHotkeyChordConsumed;
    private static long _ultimateInputSuppressedUntilMs;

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
            UltimateManager.RestorePersistedGauge(_player);

            var ps = GD.Load<PackedScene>(OverlayPath);
            if (ps == null)
            {
                GD.PrintErr($"[EnderLilies] overlay tscn missing at {OverlayPath}");
                return;
            }

            _overlay = ps.Instantiate<Control>();
            _overlay.Name = "LilyCombatOverlay";
            combatUi.AddChild(_overlay);

            _visiblePage = 0;
            _pageLabel = _overlay.GetNodeOrNull<Label>("OrbPageLabel");
            WirePageLabelInput();
            _gaugeLeft = _overlay.GetNodeOrNull<TextureRect>("UltimateGaugeLeft");
            _gaugeRight = _overlay.GetNodeOrNull<TextureRect>("UltimateGaugeRight");
            _erosion = _overlay.GetNodeOrNull<Label>("ErosionLabel");
            if (_erosion != null) _erosion.Visible = false;
            _elainePreview = new ElaineTopCardPreviewBubble { Name = "ElaineTopCardPreviewBubble" };
            _overlay.AddChild(_elainePreview);
            _elainePreview.Initialize(_player);
            
            for (int i = 0; i < MaxOrbSlots; i++)
            {
                _slots[i] = _overlay.GetNodeOrNull<TextureRect>($"OrbSlotsContainer/OrbSlot{i + 1}");
                _slotIcons[i] = _overlay.GetNodeOrNull<TextureRect>($"OrbSlotsContainer/OrbSlot{i + 1}/Icon");
                _slotKeyLabels[i] = _overlay.GetNodeOrNull<Label>($"OrbSlotsContainer/OrbSlot{i + 1}/KeyLabel");
                if (_slotKeyLabels[i] != null) _slotKeyLabels[i]!.Text = SlotHotkeyLabels[i % VisibleOrbSlots];
                WireSlotInput(i);
            }

            GD.Print($"[EnderLilies] LilyCombatOverlayController attached. " +
                     $"gaugeLeft={(_gaugeLeft != null)} gaugeRight={(_gaugeRight != null)}");

            _gaugeListener = (_, _) => { RefreshGauge(); RefreshTints(); };
            UltimateManager.AddListener(_player, _gaugeListener);

            _erosionListener = (_, _) => RefreshErosion();
            ErosionManager.AddListener(_player, _erosionListener);

            RefreshGauge();
            RefreshErosion();
            RefreshSlots(null);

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
        _pageLabel = null;
        _gaugeLeft = null;
        _gaugeRight = null;
        _erosion = null;
        _elainePreview = null;
        _player = null;
        _pressedUltimateHotkeys.Clear();
        _ultimateHotkeyChordConsumed = false;
        _ultimateInputSuppressedUntilMs = 0;
        for (int i = 0; i < MaxOrbSlots; i++)
        {
            _slots[i] = null;
            _slotIcons[i] = null;
            _slotKeyLabels[i] = null;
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
        TryTriggerUltimate(GetActualSlotIndex(idx));
    }

    private static void WirePageLabelInput()
    {
        if (_pageLabel == null) return;
        _pageLabel.MouseFilter = Control.MouseFilterEnum.Stop;
        _pageLabel.GuiInput += OnPageLabelInput;
    }

    private static void OnPageLabelInput(InputEvent ev)
    {
        if (ev is not InputEventMouseButton mb) return;
        if (!mb.Pressed || mb.ButtonIndex != MouseButton.Left) return;
        if (!HasSecondPage()) return;

        ToggleVisiblePage();
        _overlay?.GetViewport()?.SetInputAsHandled();
    }

    public static void HandleHotkeyInput(InputEvent inputEvent)
    {
        if (_overlay == null) return;
        if (inputEvent is not InputEventKey keyEvent) return;

        int slotHotkeyIndex = GetSlotHotkeyIndex(keyEvent.Keycode);
        if (slotHotkeyIndex >= 0)
        {
            TrackUltimateHotkeyChord(keyEvent);
            if (!keyEvent.Pressed || keyEvent.IsEcho()) return;

            if (_ultimateHotkeyChordConsumed
                || IsUltimateInputSuppressed()
                || UltimateManager.IsUltimatePending(_player))
            {
                _overlay?.GetViewport()?.SetInputAsHandled();
                return;
            }

            if (TryTriggerUltimate(GetActualSlotIndex(slotHotkeyIndex)))
            {
                _ultimateHotkeyChordConsumed = true;
            }
            return;
        }

        if (!keyEvent.Pressed || keyEvent.IsEcho()) return;

        if (keyEvent.Keycode == PageToggleHotkey && HasSecondPage())
        {
            ToggleVisiblePage();
            _overlay?.GetViewport()?.SetInputAsHandled();
            return;
        }
    }

    private static bool TryTriggerUltimate(int idx)
    {
        if (IsUltimateInputSuppressed()) return false;
        if (idx < 0 || idx >= MaxOrbSlots) return false;
        var orb = _slotOrbs[idx];
        if (orb == null) return false;
        if (orb is not AbstractGuardianOrb guardianOrb) return false;
        if (!CombatManager.Instance.IsInProgress
            || CombatManager.Instance.IsEnemyTurnStarted
            || CombatManager.Instance.EndingPlayerTurnPhaseOne
            || CombatManager.Instance.EndingPlayerTurnPhaseTwo)
        {
            return false;
        }

        var player = orb.Owner;
        if (player == null) return false;
        if (!LocalContext.IsMe(player)) return false;
        if (UltimateManager.IsUltimatePending(player)) return false;
        if (player.PlayerCombatState == null) return false;
        int gauge = UltimateManager.GetGauge(player);
        if (gauge < UltimateManager.MaxGauge) return false;
        if (!UltimateManager.IsFullFor(player)) return false; // 未满：静默（tooltip 仍会显示描述）
        if (player.PlayerCombatState == null) return false;
        if (idx >= player.PlayerCombatState.OrbQueue.Orbs.Count) return false;
        if (player.PlayerCombatState.OrbQueue.Orbs[idx].Id != orb.Id) return false;
        if (!UltimateManager.TryReserveUltimate(player)) return false;

        try
        {
            var targetIds = guardianOrb.CreateUltimateTargetIds();
            if (!LilyGuardianUltimateNet.Request(player, idx, orb.Id, targetIds))
            {
                if (RunManager.Instance.NetService.Type.IsMultiplayer())
                {
                    UltimateManager.ReleaseUltimateReservation(player);
                    return false;
                }

                RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(
                    new LilyGuardianUltimateAction(player, idx, orb.Id, targetIds));
            }
            SuppressUltimateInputBriefly();
        }
        catch
        {
            UltimateManager.ReleaseUltimateReservation(player);
            throw;
        }
        _overlay?.GetViewport()?.SetInputAsHandled();
        return true;
    }

    private static int GetSlotHotkeyIndex(Key key)
    {
        for (int i = 0; i < SlotHotkeys.Length; i++)
        {
            if (key == SlotHotkeys[i]) return i;
        }
        return -1;
    }

    private static void TrackUltimateHotkeyChord(InputEventKey keyEvent)
    {
        if (keyEvent.Pressed)
        {
            if (!keyEvent.IsEcho()) _pressedUltimateHotkeys.Add(keyEvent.Keycode);
            return;
        }

        _pressedUltimateHotkeys.Remove(keyEvent.Keycode);
        if (_pressedUltimateHotkeys.Count == 0)
        {
            _ultimateHotkeyChordConsumed = false;
        }
    }

    private static bool IsUltimateInputSuppressed()
    {
        return System.Environment.TickCount64 < _ultimateInputSuppressedUntilMs;
    }

    private static void SuppressUltimateInputBriefly()
    {
        _ultimateInputSuppressedUntilMs = System.Environment.TickCount64 + UltimateInputSuppressMs;
    }

    private static void RefreshGauge()
    {
        if (_gaugeLeft == null) return;
        var frames = GetGaugeFrames();
        int gauge = UltimateManager.GetGauge(_player);
        int idx = (int)((float)gauge / UltimateManager.MaxGauge * (GaugeFrameCount - 1));
        idx = Mathf.Clamp(idx, 0, GaugeFrameCount - 1);
        if (frames[idx] != null)
        {
            _gaugeLeft.Texture = frames[idx];
            // If dual-gauge is fully supported later, we'd update _gaugeRight here as well.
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
        var queueOrbs = _player?.PlayerCombatState?.OrbQueue.Orbs;
        int maxOrbs = Math.Clamp(queueOrbs?.Count ?? 0, VisibleOrbSlots, MaxOrbSlots);

        for (int i = 0; i < MaxOrbSlots; i++)
        {
            OrbModel? model = null;
            if (queueOrbs != null && i < queueOrbs.Count) model = queueOrbs[i];
            else if (orbs != null && i < orbs.Count) model = orbs[i].Model;

            _slotOrbs[i] = model as CustomOrbModel;
            _slotModels[i] = model;
        }

        if (!HasSecondPage())
        {
            _visiblePage = 0;
        }

        for (int i = 0; i < MaxOrbSlots; i++)
        {
            var iconRect = _slotIcons[i];
            var slot = _slots[i];
            int actualIdx = i < VisibleOrbSlots ? GetActualSlotIndex(i) : -1;
            bool visible = actualIdx >= 0 && actualIdx < maxOrbs;
            var model = visible ? _slotModels[actualIdx] : null;

            if (iconRect != null) iconRect.Texture = model?.Icon;

            if (slot != null) 
            {
                // 控制槽位是否显示（基于最大奥义上限）
                slot.Visible = visible;
                // 如果 model 发生变化而用户正在 hover，先移除旧的 hover tip。
                NHoverTipSet.Remove(slot);
            }
        }

        RefreshPageLabel();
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
        bool ultFull = UltimateManager.IsFullFor(_player) && !UltimateManager.IsUltimatePending(_player);
        for (int i = 0; i < VisibleOrbSlots; i++)
        {
            var slot = _slots[i];
            if (slot == null) continue;
            var orb = _slotOrbs[GetActualSlotIndex(i)];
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
        var model = _slotModels[GetActualSlotIndex(idx)];
        if (model == null) return;

        try
        {
            var tips = CreateSlotHoverTips(model);
            NHoverTipSet.CreateAndShow(slot, tips, HoverTip.GetHoverTipAlignment(slot));
        }
        catch
        {
            // model 可能未 mutable（Owner 未设置）——此时只显示无数值版本。
            NHoverTipSet.CreateAndShow(slot, model.DumbHoverTip, HoverTip.GetHoverTipAlignment(slot));
        }
    }

    private static IEnumerable<IHoverTip> CreateSlotHoverTips(OrbModel model)
    {
        if (model is BlackWitchElaineOrb elaine && model.HasSmartDescription && model.IsMutable)
        {
            var description = model.SmartDescription;
            description.Add("energyPrefix", model.Owner.Character.CardPool.Title);
            description.Add("Passive", model.PassiveVal);
            description.Add("Evoke", model.EvokeVal);
            description.Add("Weak", elaine.WeakAmount);
            description.Add("Block", elaine.BlockAmount);
            description.Add("StrengthDexterity", elaine.StrengthDexterityAmount);
            return new IHoverTip[] { new HoverTip(model, description) };
        }

        return model.HoverTips;
    }

    private static void HideSlotHoverTip(int idx)
    {
        var slot = _slots[idx];
        if (slot == null) return;
        NHoverTipSet.Remove(slot);
    }

    private static int GetActualSlotIndex(int visibleIdx)
    {
        return _visiblePage * VisibleOrbSlots + visibleIdx;
    }

    private static bool HasSecondPage()
    {
        var queueOrbs = _player?.PlayerCombatState?.OrbQueue.Orbs;
        return queueOrbs != null && queueOrbs.Count > VisibleOrbSlots;
    }

    private static void ToggleVisiblePage()
    {
        _visiblePage = _visiblePage == 0 ? 1 : 0;
        RefreshSlots(null);
    }

    private static void RefreshPageLabel()
    {
        if (_pageLabel == null) return;
        if (!HasSecondPage())
        {
            _pageLabel.Visible = false;
            return;
        }

        _pageLabel.Visible = true;
        _pageLabel.Text = _visiblePage == 0 ? "J 1-3" : "J 4-6";
    }

    public static bool TryGetElaineVisibleSlotAnchor(out Vector2 globalPosition)
    {
        globalPosition = Vector2.Zero;
        for (int i = 0; i < VisibleOrbSlots; i++)
        {
            int actualIdx = GetActualSlotIndex(i);
            if (actualIdx < 0 || actualIdx >= MaxOrbSlots) continue;
            if (_slotModels[actualIdx] is not BlackWitchElaineOrb) continue;

            var slot = _slots[i];
            if (slot == null || !slot.Visible) return false;

            globalPosition = slot.GlobalPosition + new Vector2(slot.Size.X * 0.5f, 0f);
            return true;
        }

        return false;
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

public partial class ElaineTopCardPreviewBubble : Control
{
    private static readonly Vector2 BubbleSize = new(82f, 62f);
    private static readonly Color BubbleColor = new(0.055f, 0.045f, 0.07f, 0.88f);
    private static readonly Color BorderColor = new(1f, 0.9f, 0.68f, 0.78f);
    private static readonly Color AttackColor = new(0.95f, 0.35f, 0.28f, 0.96f);
    private static readonly Color SkillColor = new(0.35f, 0.7f, 1f, 0.96f);
    private static readonly Color PowerColor = new(0.82f, 0.58f, 1f, 0.96f);
    private static readonly Color OtherColor = new(0.82f, 0.82f, 0.76f, 0.9f);
    private static readonly Dictionary<string, Texture2D?> TextureCache = new();

    private Player? _player;
    private TextureRect? _portraitRect;
    private CardModel? _lastTopCard;
    private bool _lastHadElaine;

    public void Initialize(Player? player)
    {
        _player = player;
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = BubbleSize;
        Size = BubbleSize;
        ZIndex = 4090;
        BuildUi();
        Refresh(force: true);
    }

    public override void _Process(double delta)
    {
        Refresh(force: false);
    }

    private void BuildUi()
    {
        var tailShadow = new ColorRect
        {
            Name = "TailShadow",
            Color = BorderColor,
            MouseFilter = MouseFilterEnum.Ignore
        };
        tailShadow.Size = new Vector2(15f, 15f);
        tailShadow.Position = new Vector2((BubbleSize.X - tailShadow.Size.X) * 0.5f, BubbleSize.Y - 8f);
        tailShadow.PivotOffset = tailShadow.Size * 0.5f;
        tailShadow.RotationDegrees = 45f;
        AddChild(tailShadow);

        var tail = new ColorRect
        {
            Name = "Tail",
            Color = BubbleColor,
            MouseFilter = MouseFilterEnum.Ignore
        };
        tail.Size = new Vector2(12f, 12f);
        tail.Position = new Vector2((BubbleSize.X - tail.Size.X) * 0.5f, BubbleSize.Y - 7f);
        tail.PivotOffset = tail.Size * 0.5f;
        tail.RotationDegrees = 45f;
        AddChild(tail);

        var background = new Panel
        {
            Name = "Background",
            MouseFilter = MouseFilterEnum.Ignore
        };
        var style = new StyleBoxFlat
        {
            BgColor = BubbleColor,
            BorderColor = BorderColor,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 7,
            CornerRadiusTopRight = 7,
            CornerRadiusBottomLeft = 7,
            CornerRadiusBottomRight = 7
        };
        background.AddThemeStyleboxOverride("panel", style);
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(background);

        var accent = new ColorRect
        {
            Name = "Accent",
            Color = OtherColor,
            MouseFilter = MouseFilterEnum.Ignore
        };
        accent.SetAnchorsPreset(LayoutPreset.LeftWide);
        accent.OffsetLeft = 3f;
        accent.OffsetTop = 7f;
        accent.OffsetRight = 7f;
        accent.OffsetBottom = -7f;
        AddChild(accent);

        _portraitRect = new TextureRect
        {
            Name = "Portrait",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _portraitRect.SetAnchorsPreset(LayoutPreset.FullRect);
        _portraitRect.OffsetLeft = 11f;
        _portraitRect.OffsetTop = 7f;
        _portraitRect.OffsetRight = -7f;
        _portraitRect.OffsetBottom = -7f;
        AddChild(_portraitRect);
    }

    private void Refresh(bool force)
    {
        bool hasElaine = GetElaineGuardian() != null;
        var topCard = hasElaine && _player != null
            ? PileType.Draw.GetPile(_player).Cards.FirstOrDefault()
            : null;

        if (!hasElaine || !LilyCombatOverlayController.TryGetElaineVisibleSlotAnchor(out var anchor))
        {
            Visible = false;
            _lastHadElaine = false;
            _lastTopCard = null;
            return;
        }

        Visible = true;
        GlobalPosition = anchor + new Vector2(-BubbleSize.X * 0.5f, -BubbleSize.Y - 12f);

        if (!force && _lastHadElaine && ReferenceEquals(_lastTopCard, topCard)) return;
        _lastHadElaine = true;
        _lastTopCard = topCard;

        if (topCard == null)
        {
            SetAccent(OtherColor);
            SetPortrait(null);
            return;
        }

        SetAccent(ColorFor(topCard.Type));
        SetPortrait(LoadPortrait(topCard));
    }

    private BlackWitchElaineOrb? GetElaineGuardian()
    {
        return _player?.PlayerCombatState?.OrbQueue.Orbs.OfType<BlackWitchElaineOrb>().FirstOrDefault();
    }

    private void SetAccent(Color color)
    {
        if (GetNodeOrNull<ColorRect>("Accent") is { } accent) accent.Color = color;
    }

    private void SetPortrait(Texture2D? texture)
    {
        if (_portraitRect != null) _portraitRect.Texture = texture;
    }

    private static Texture2D? LoadPortrait(CardModel card)
    {
        string? path = null;
        try
        {
            path = card.PortraitPath;
        }
        catch
        {
        }

        if (string.IsNullOrWhiteSpace(path)) return null;
        if (TextureCache.TryGetValue(path, out var cached)) return cached;

        Texture2D? texture = null;
        if (ResourceLoader.Exists(path))
        {
            texture = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        }
        TextureCache[path] = texture;
        return texture;
    }

    private static Color ColorFor(CardType type)
    {
        return type switch
        {
            CardType.Attack => AttackColor,
            CardType.Skill => SkillColor,
            CardType.Power => PowerColor,
            _ => OtherColor
        };
    }

}
