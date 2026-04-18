using System;
using EnderLilies.Scripts.Managers;
using Godot;

namespace EnderLilies.Scripts.Nodes;

/// <summary>
/// 挂在单个 <c>NOrb</c> 下的奥义槽显示——把 15 帧 <c>gauge_0.png ~ gauge_14.png</c>
/// 根据 <see cref="UltimateManager.Gauge"/> 的值叠在 Orb 头像下方。
/// 对应一代 <c>UltimateGaugePatch</c> 的 <c>index = gauge / MAX_GAUGE * 14</c> 贴图切换。
/// </summary>
public partial class NUltimateGaugeOverlay : TextureRect
{
    private const int FrameCount = 15;
    private static Texture2D?[]? _cachedFrames;

    private static Texture2D?[] Frames
    {
        get
        {
            if (_cachedFrames != null) return _cachedFrames!;
            _cachedFrames = new Texture2D?[FrameCount];
            for (int i = 0; i < FrameCount; i++)
            {
                var path = $"res://EnderLilies/images/gauge/gauge_{i}.png";
                if (ResourceLoader.Exists(path))
                {
                    _cachedFrames[i] = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
                }
            }
            return _cachedFrames!;
        }
    }

    private Action<int, int>? _listener;

    public override void _Ready()
    {
        base._Ready();
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.KeepAspectCentered;
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = -1; // 垫在 Orb 头像后面

        RefreshFrame();

        _listener = (_, _) => RefreshFrame();
        UltimateManager.AddListener(_listener);
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (_listener != null)
        {
            UltimateManager.RemoveListener(_listener);
            _listener = null;
        }
    }

    private void RefreshFrame()
    {
        int gauge = UltimateManager.Gauge;
        int idx = (int)((float)gauge / UltimateManager.MaxGauge * (FrameCount - 1));
        idx = Mathf.Clamp(idx, 0, FrameCount - 1);
        var frames = Frames;
        if (frames[idx] != null)
        {
            Texture = frames[idx];
        }
    }
}
