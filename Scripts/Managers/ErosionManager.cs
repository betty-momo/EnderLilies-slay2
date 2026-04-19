using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;

namespace EnderLilies.Scripts.Managers;

/// <summary>
/// 全局侵蚀度管理器（一代 ErosionManager 的 STS2 等价）。
/// 负责：
///   1. 维护一个 0–60 的侵蚀度计数
///   2. 在战斗开始时给玩家施加对应层数的 ErosionPower
///   3. 广播侵蚀度变化（给后续的形态切换 / 污染牌生成等逻辑用）
///
/// 暂不跨 run 持久化（Phase A 范畴）。Phase D 再考虑接入 BaseLib.Config 或 CustomSingletonModel。
/// </summary>
public static class ErosionManager
{
    public const int MaxErosion = 60;

    private static readonly Dictionary<ulong, int> _erosionByPlayer = new();
    private static readonly Dictionary<ulong, List<Action<int, int>>> _listenersByPlayer = new();
    private static readonly List<Action<int, int>> _listeners = new();

    public static int Erosion => LocalContext.NetId.HasValue ? GetErosion(LocalContext.NetId.Value) : 0;

    public static bool IsMax => Erosion >= MaxErosion;

    public static int GetErosion(Player? player) => player == null ? 0 : GetErosion(player.NetId);

    public static int GetErosion(ulong netId) => _erosionByPlayer.TryGetValue(netId, out var value) ? value : 0;

    public static void AddErosion(int amount)
    {
        if (!LocalContext.NetId.HasValue) return;
        AddErosion(LocalContext.NetId.Value, amount);
    }

    public static void AddErosion(Player? player, int amount)
    {
        if (player == null) return;
        AddErosion(player.NetId, amount);
    }

    public static void AddErosion(ulong netId, int amount)
    {
        if (amount <= 0) return;
        SetErosion(netId, GetErosion(netId) + amount);
    }

    public static void ReduceErosion(int amount)
    {
        if (!LocalContext.NetId.HasValue) return;
        ReduceErosion(LocalContext.NetId.Value, amount);
    }

    public static void ReduceErosion(Player? player, int amount)
    {
        if (player == null) return;
        ReduceErosion(player.NetId, amount);
    }

    public static void ReduceErosion(ulong netId, int amount)
    {
        if (amount <= 0) return;
        SetErosion(netId, GetErosion(netId) - amount);
    }

    public static void SetErosion(int value)
    {
        if (!LocalContext.NetId.HasValue) return;
        SetErosion(LocalContext.NetId.Value, value);
    }

    public static void SetErosion(Player? player, int value)
    {
        if (player == null) return;
        SetErosion(player.NetId, value);
    }

    public static void SetErosion(ulong netId, int value)
    {
        int clamped = Math.Clamp(value, 0, MaxErosion);
        int current = GetErosion(netId);
        if (clamped == current) return;

        _erosionByPlayer[netId] = clamped;
        NotifyListeners(netId, current, clamped);
        // 注：此前写 user://EnderLilies.cfg 会跨 run 保留，
        // 现在改为 static 字段天然跨战斗（同 run 不清零），
        // 新 run 由 RunStartResetPatch 清零。
    }

    public static void ResetErosion()
    {
        foreach (var kv in _erosionByPlayer.ToArray())
        {
            if (kv.Value != 0)
            {
                NotifyListeners(kv.Key, kv.Value, 0);
            }
        }
        _erosionByPlayer.Clear();
    }

    /// <summary>
    /// 订阅侵蚀度变化（oldValue, newValue）。形态切换、污染牌生成等逻辑都可以挂这里。
    /// </summary>
    public static void AddListener(Action<int, int> listener)
    {
        if (LocalContext.NetId.HasValue)
        {
            AddListener(LocalContext.NetId.Value, listener);
            return;
        }
        if (!_listeners.Contains(listener)) _listeners.Add(listener);
    }

    public static void AddListener(Player? player, Action<int, int> listener)
    {
        if (player == null) return;
        AddListener(player.NetId, listener);
    }

    public static void AddListener(ulong netId, Action<int, int> listener)
    {
        if (!_listenersByPlayer.TryGetValue(netId, out var listeners))
        {
            listeners = new List<Action<int, int>>();
            _listenersByPlayer[netId] = listeners;
        }
        if (!listeners.Contains(listener)) listeners.Add(listener);
    }

    public static void RemoveListener(Action<int, int> listener)
    {
        _listeners.Remove(listener);
        foreach (var listeners in _listenersByPlayer.Values)
        {
            listeners.Remove(listener);
        }
    }

    public static void RemoveListener(Player? player, Action<int, int> listener)
    {
        if (player == null) return;
        if (_listenersByPlayer.TryGetValue(player.NetId, out var listeners))
        {
            listeners.Remove(listener);
        }
    }

    private static void NotifyListeners(ulong netId, int oldValue, int newValue)
    {
        if (_listenersByPlayer.TryGetValue(netId, out var playerListeners))
        {
            foreach (var l in playerListeners.ToArray())
            {
                try { l(oldValue, newValue); }
                catch { /* 防御性：一个监听器坏了不影响其它 */ }
            }
        }
        if (LocalContext.NetId == netId)
        {
            foreach (var l in _listeners.ToArray())
            {
                try { l(oldValue, newValue); }
                catch { /* 防御性：一个监听器坏了不影响其它 */ }
            }
        }
    }

    /// <summary>
    /// 战斗开始钩子：若侵蚀度 > 0，给指定玩家施加对应层数的 ErosionPower。
    /// 调用方通常是 LilyCharacter 或一个 Harmony Patch。Phase A 暂未接线，但 API 已就绪。
    /// </summary>
    public static async Task ApplyErosionAtCombatStart(Creature playerCreature)
    {
        if (playerCreature == null) return;
        int erosion = GetErosion(playerCreature.Player);
        if (erosion <= 0) return;
        await PowerCmd.Apply<ErosionPower>(playerCreature, erosion, playerCreature, null, silent: false);
    }
}
