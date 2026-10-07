using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Logging;
using EnderLilies.Scripts.Relics;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;

namespace EnderLilies.Scripts.Managers;

/// <summary>
/// 奥义槽管理器（骨架）。一代里每打一张卡 +1 点，满槽 20 点解锁特殊奥义。
/// Phase A 只提供数据层；UI（奥义槽面板）与触发逻辑放到 Phase D。
/// </summary>
public static class UltimateManager
{
    public const int MaxGauge = 20;

    private static readonly Dictionary<ulong, int> _gaugeByPlayer = new();
    private static readonly HashSet<ulong> _pendingByPlayer = new();
    private static readonly Dictionary<ulong, List<Action<int, int>>> _listenersByPlayer = new();
    private static readonly List<Action<int, int>> _listeners = new();

    public static int Gauge => LocalContext.NetId.HasValue ? GetGauge(LocalContext.NetId.Value) : 0;
    public static bool IsFull => Gauge >= MaxGauge;

    public static int GetGauge(Player? player)
    {
        if (player == null) return 0;
        RestorePersistedGauge(player);
        return GetGauge(player.NetId);
    }

    public static int GetGauge(ulong netId) => _gaugeByPlayer.TryGetValue(netId, out var value) ? value : 0;

    public static bool IsFullFor(Player? player) => GetGauge(player) >= MaxGauge;

    public static bool IsUltimatePending(Player? player)
    {
        return player != null && _pendingByPlayer.Contains(player.NetId);
    }

    public static bool TryReserveUltimate(Player? player)
    {
        if (player == null) return false;
        RestorePersistedGauge(player);

        ulong netId = player.NetId;
        int gauge = GetGauge(netId);
        if (gauge < MaxGauge) return false;
        if (!_pendingByPlayer.Add(netId)) return false;

        NotifyListeners(netId, gauge, gauge);
        return true;
    }

    public static void ReleaseUltimateReservation(Player? player)
    {
        if (player == null) return;
        ReleaseUltimateReservation(player.NetId);
    }

    public static void ReleaseUltimateReservation(ulong netId)
    {
        if (!_pendingByPlayer.Remove(netId)) return;
        int gauge = GetGauge(netId);
        NotifyListeners(netId, gauge, gauge);
    }

    public static void AddGauge(int amount)
    {
        if (!LocalContext.NetId.HasValue) return;
        AddGauge(LocalContext.NetId.Value, amount);
    }

    public static void AddGauge(Player? player, int amount)
    {
        if (player == null || amount <= 0) return;
        SetGauge(player, GetGauge(player) + amount);
    }

    public static void AddGauge(ulong netId, int amount)
    {
        if (amount <= 0) return;
        SetGauge(netId, GetGauge(netId) + amount);
    }

    public static void ConsumeGauge()
    {
        if (!LocalContext.NetId.HasValue) return;
        SetGauge(LocalContext.NetId.Value, 0);
    }

    public static void ConsumeGauge(Player? player)
    {
        if (player == null) return;
        SetGauge(player, 0);
    }

    public static void ResetGauge()
    {
        _pendingByPlayer.Clear();
        foreach (var kv in _gaugeByPlayer.ToArray())
        {
            if (kv.Value != 0)
            {
                NotifyListeners(kv.Key, kv.Value, 0);
            }
        }
        _gaugeByPlayer.Clear();
    }

    public static void SetGauge(int value)
    {
        if (!LocalContext.NetId.HasValue) return;
        SetGauge(LocalContext.NetId.Value, value);
    }

    public static void SetGauge(Player? player, int value)
    {
        if (player == null) return;
        SetGauge(player.NetId, value);
        PersistGauge(player, GetGauge(player.NetId));
    }

    public static void SetGauge(ulong netId, int value)
    {
        int clamped = Math.Clamp(value, 0, MaxGauge);
        int old = GetGauge(netId);
        if (clamped == old && _gaugeByPlayer.ContainsKey(netId)) return;
        _gaugeByPlayer[netId] = clamped;
        NotifyListeners(netId, old, clamped);
        // 注：此前写 user://EnderLilies.cfg 会跨 run 保留，
        // 现在改为 static 字段天然跨战斗（同 run 不清零），
        // 新 run 由 RunStartResetPatch 清零。
    }

    public static void AddListener(Action<int, int> l)
    {
        if (LocalContext.NetId.HasValue)
        {
            AddListener(LocalContext.NetId.Value, l);
            return;
        }
        if (!_listeners.Contains(l)) _listeners.Add(l);
    }

    public static void AddListener(Player? player, Action<int, int> l)
    {
        if (player == null) return;
        AddListener(player.NetId, l);
    }

    public static void AddListener(ulong netId, Action<int, int> l)
    {
        if (!_listenersByPlayer.TryGetValue(netId, out var listeners))
        {
            listeners = new List<Action<int, int>>();
            _listenersByPlayer[netId] = listeners;
        }
        if (!listeners.Contains(l)) listeners.Add(l);
    }

    public static void RemoveListener(Action<int, int> l)
    {
        _listeners.Remove(l);
        foreach (var listeners in _listenersByPlayer.Values)
        {
            listeners.Remove(l);
        }
    }

    public static void RemoveListener(Player? player, Action<int, int> l)
    {
        if (player == null) return;
        if (_listenersByPlayer.TryGetValue(player.NetId, out var listeners))
        {
            listeners.Remove(l);
        }
    }

    private static void NotifyListeners(ulong netId, int oldValue, int newValue)
    {
        if (_listenersByPlayer.TryGetValue(netId, out var playerListeners))
        {
            foreach (var l in playerListeners.ToArray())
            {
                try { l(oldValue, newValue); }
                catch (Exception e) { Log.Warn($"[EnderLilies] UltimateManager listener threw (netId={netId}): {e.Message}"); }
            }
        }
        if (LocalContext.NetId == netId)
        {
            foreach (var l in _listeners.ToArray())
            {
                try { l(oldValue, newValue); }
                catch (Exception e) { Log.Warn($"[EnderLilies] UltimateManager global listener threw (netId={netId}): {e.Message}"); }
            }
        }
    }

    private static void PersistGauge(Player player, int value)
    {
        var dullAmulet = player.GetRelic<DullAmulet>();
        if (dullAmulet != null)
        {
            dullAmulet.SetSavedUltimateGauge(value);
            return;
        }
        var pureAmulet = player.GetRelic<PureAmulet>();
        if (pureAmulet != null)
        {
            pureAmulet.SetSavedUltimateGauge(value);
            return;
        }
        player.GetRelic<FullAmulet>()?.SetSavedUltimateGauge(value);
    }

    public static void RestorePersistedGauge(Player? player, bool force = false)
    {
        if (player == null) return;
        if (!force && _gaugeByPlayer.ContainsKey(player.NetId)) return;

        int saved;
        var dullAmulet = player.GetRelic<DullAmulet>();
        if (dullAmulet != null)
        {
            saved = dullAmulet.SavedUltimateGauge;
        }
        else
        {
            var pureAmulet = player.GetRelic<PureAmulet>();
            if (pureAmulet != null)
            {
                saved = pureAmulet.SavedUltimateGauge;
                SetGauge(player.NetId, Math.Clamp(saved, 0, MaxGauge));
                return;
            }

            var fullAmulet = player.GetRelic<FullAmulet>();
            if (fullAmulet == null) return;
            saved = fullAmulet.SavedUltimateGauge;
        }

        SetGauge(player.NetId, Math.Clamp(saved, 0, MaxGauge));
    }
}
