using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Logging;
using System.Threading.Tasks;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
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
/// 侵蚀保存在莉莉遗物的附加状态中，并在战斗开始时恢复。
/// </summary>
public static class ErosionManager
{
    public const int MaxErosion = 60;

    private static readonly Dictionary<ulong, int> _erosionByPlayer = new();
    private static readonly Dictionary<ulong, List<Action<int, int>>> _listenersByPlayer = new();
    private static readonly List<Action<int, int>> _listeners = new();

    public static int Erosion => LocalContext.NetId.HasValue ? GetErosion(LocalContext.NetId.Value) : 0;

    public static bool IsMax => Erosion >= MaxErosion;

    public static int GetErosion(Player? player)
    {
        if (player == null) return 0;
        RestorePersistedErosion(player);
        return GetErosion(player.NetId);
    }

    public static int GetErosion(ulong netId) => _erosionByPlayer.TryGetValue(netId, out var value) ? value : 0;

    public static void AddErosion(int amount)
    {
        if (!LocalContext.NetId.HasValue) return;
        AddErosion(LocalContext.NetId.Value, amount);
    }

    public static void AddErosion(Player? player, int amount)
    {
        if (player == null || amount <= 0) return;
        SetErosion(player, GetErosion(player) + amount);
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
        if (player == null || amount <= 0) return;
        SetErosion(player, GetErosion(player) - amount);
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
        PersistErosion(player, GetErosion(player.NetId));
    }

    public static void SetErosion(ulong netId, int value)
    {
        int clamped = Math.Clamp(value, 0, MaxErosion);
        int current = GetErosion(netId);
        if (clamped == current && _erosionByPlayer.ContainsKey(netId)) return;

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
                // 防御性：一个监听器坏了不影响其它，但要留痕。
                try { l(oldValue, newValue); }
                catch (Exception e) { Log.Warn($"[EnderLilies] ErosionManager listener threw (netId={netId}): {e.Message}"); }
            }
        }
        if (LocalContext.NetId == netId)
        {
            foreach (var l in _listeners.ToArray())
            {
                try { l(oldValue, newValue); }
                catch (Exception e) { Log.Warn($"[EnderLilies] ErosionManager global listener threw (netId={netId}): {e.Message}"); }
            }
        }
    }

    private static void PersistErosion(Player player, int value)
    {
        var dullAmulet = player.GetRelic<DullAmulet>();
        if (dullAmulet != null)
        {
            dullAmulet.SetSavedErosion(value);
            return;
        }
        var pureAmulet = player.GetRelic<PureAmulet>();
        if (pureAmulet != null)
        {
            pureAmulet.SetSavedErosion(value);
            return;
        }
        player.GetRelic<FullAmulet>()?.SetSavedErosion(value);
    }

    public static void RestorePersistedErosion(Player? player, bool force = false)
    {
        if (player == null) return;
        if (!force && _erosionByPlayer.ContainsKey(player.NetId)) return;

        int saved;
        var dullAmulet = player.GetRelic<DullAmulet>();
        if (dullAmulet != null)
        {
            saved = dullAmulet.SavedErosion;
        }
        else
        {
            var pureAmulet = player.GetRelic<PureAmulet>();
            if (pureAmulet != null)
            {
                saved = pureAmulet.SavedErosion;
                SetErosion(player.NetId, Math.Clamp(saved, 0, MaxErosion));
                return;
            }

            var fullAmulet = player.GetRelic<FullAmulet>();
            if (fullAmulet == null) return;
            saved = fullAmulet.SavedErosion;
        }

        SetErosion(player.NetId, Math.Clamp(saved, 0, MaxErosion));
    }

    /// <summary>
    /// 战斗开始钩子：若侵蚀度 > 0，给指定玩家施加对应层数的 ErosionPower。
    /// 调用方通常是战斗初始化补丁。
    /// </summary>
    public static async Task ApplyErosionAtCombatStart(Creature playerCreature)
    {
        if (playerCreature == null) return;

        Player? player = playerCreature.Player;
        if (player == null) return;

        int erosion = GetErosion(player);
        if (erosion <= 0) return;

        await PowerCmd.Apply<ErosionPower>(playerCreature, erosion, playerCreature, null, silent: false);

        int contaminationCount = erosion / 10;
        for (int i = 0; i < contaminationCount; i++)
        {
            var contamination = playerCreature.CombatState!.CreateCard<Contamination>(player);
            await CardPileCmd.AddGeneratedCardToCombat(contamination, PileType.Discard, addedByPlayer: true);
        }
    }
}
