using System;

namespace EnderLilies.Scripts.Managers;

/// <summary>
/// 奥义槽管理器（骨架）。一代里每打一张卡 +1 点，满槽 20 点解锁特殊奥义。
/// Phase A 只提供数据层；UI（奥义槽面板）与触发逻辑放到 Phase D。
/// </summary>
public static class UltimateManager
{
    public const int MaxGauge = 20;

    private static int _gauge;
    private static readonly System.Collections.Generic.List<Action<int, int>> _listeners = new();

    public static int Gauge => _gauge;
    public static bool IsFull => _gauge >= MaxGauge;

    public static void AddGauge(int amount)
    {
        if (amount <= 0) return;
        SetGauge(_gauge + amount);
    }

    public static void ConsumeGauge() => SetGauge(0);
    public static void ResetGauge() => SetGauge(0);

    public static void SetGauge(int value)
    {
        int clamped = Math.Clamp(value, 0, MaxGauge);
        if (clamped == _gauge) return;
        int old = _gauge;
        _gauge = clamped;
        foreach (var l in _listeners.ToArray())
        {
            try { l(old, _gauge); }
            catch { /* ignore */ }
        }
        // 注：此前写 user://EnderLilies.cfg 会跨 run 保留，
        // 现在改为 static 字段天然跨战斗（同 run 不清零），
        // 新 run 由 RunStartResetPatch 清零。
    }

    public static void AddListener(Action<int, int> l)
    {
        if (!_listeners.Contains(l)) _listeners.Add(l);
    }

    public static void RemoveListener(Action<int, int> l) => _listeners.Remove(l);
}
