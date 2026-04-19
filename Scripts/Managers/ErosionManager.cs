using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;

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

    private static int _erosion;
    private static readonly List<Action<int, int>> _listeners = new();

    public static int Erosion => _erosion;

    public static bool IsMax => _erosion >= MaxErosion;

    public static void AddErosion(int amount)
    {
        if (amount <= 0) return;
        SetErosion(_erosion + amount);
    }

    public static void ReduceErosion(int amount)
    {
        if (amount <= 0) return;
        SetErosion(_erosion - amount);
    }

    public static void SetErosion(int value)
    {
        int clamped = Math.Clamp(value, 0, MaxErosion);
        if (clamped == _erosion) return;

        int old = _erosion;
        _erosion = clamped;
        NotifyListeners(old, _erosion);
        // 注：此前写 user://EnderLilies.cfg 会跨 run 保留，
        // 现在改为 static 字段天然跨战斗（同 run 不清零），
        // 新 run 由 RunStartResetPatch 清零。
    }

    public static void ResetErosion()
    {
        int old = _erosion;
        _erosion = 0;
        if (old != 0)
        {
            NotifyListeners(old, 0);
        }
    }

    /// <summary>
    /// 订阅侵蚀度变化（oldValue, newValue）。形态切换、污染牌生成等逻辑都可以挂这里。
    /// </summary>
    public static void AddListener(Action<int, int> listener)
    {
        if (!_listeners.Contains(listener)) _listeners.Add(listener);
    }

    public static void RemoveListener(Action<int, int> listener) => _listeners.Remove(listener);

    private static void NotifyListeners(int oldValue, int newValue)
    {
        foreach (var l in _listeners.ToArray())
        {
            try { l(oldValue, newValue); }
            catch { /* 防御性：一个监听器坏了不影响其它 */ }
        }
    }

    /// <summary>
    /// 战斗开始钩子：若侵蚀度 > 0，给指定玩家施加对应层数的 ErosionPower。
    /// 调用方通常是 LilyCharacter 或一个 Harmony Patch。Phase A 暂未接线，但 API 已就绪。
    /// </summary>
    public static async Task ApplyErosionAtCombatStart(Creature playerCreature)
    {
        if (_erosion <= 0 || playerCreature == null) return;
        await PowerCmd.Apply<ErosionPower>(playerCreature, _erosion, playerCreature, null, silent: false);
    }
}
