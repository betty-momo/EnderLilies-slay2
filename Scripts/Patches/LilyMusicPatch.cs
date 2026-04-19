using System;
using EnderLilies.Scripts.Config;
using EnderLilies.Scripts.Managers;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Runs;

namespace EnderLilies.Scripts.Patches;

// ============================================================================
// Lily 专属 BGM 替换（对应一代 LilyMusicPatch + LilyAudioMaster）
// ============================================================================
//
// 一代逻辑：
//   Patch MainMusic.getSong / TempMusic.getSong，若玩家是 Lily 且不在菜单 →
//   返回 LilyAudioMaster.getCurrentBGMPath()（根据 Erosion 分 3 个 stage 的 ogg）。
//
// 二代逻辑：
//   二代音乐走 FMOD bank（event:/music/xxx），不能直接加载 ogg；
//   我们绕开 FMOD，用 Godot 的 AudioStreamPlayer 单独播 ogg，并让 FMOD 音乐静音。
//
//   - NRunMusicController._Ready Postfix：若本地玩家是 Lily → 启动 LilyMusicController
//   - NRunMusicController._ExitTree Prefix：停止
//   - ErosionManager 监听：Erosion 跨过阈值时（<30 / 30-59 / >=60）切换 ogg stage
//
// 资源放置（用户负责）：
//   res://EnderLilies/audio/music/Lily_Stage1.ogg   （0-29 侵蚀）
//   res://EnderLilies/audio/music/Lily_Stage2.ogg   （30-59 侵蚀）
//   res://EnderLilies/audio/music/Lily_Stage3.ogg   （>=60 侵蚀，终局）
//
// 若 ogg 不存在则无视，让游戏原 FMOD BGM 继续播（兼容"只改代码不加资源"的场景）。
// ============================================================================

[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.SetRunState))]
public static class LilyMusicControllerAttachPatch
{
    public static void Postfix(NRunMusicController __instance, IRunState runState)
    {
        try
        {
            if (runState == null) return;
            if (LocalContext.GetMe(runState)?.Character is not LilyCharacter) return;
            if (!LilyModConfig.ReplaceMusic) return;
            LilyMusicController.Attach(__instance);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] LilyMusic attach failed: {e.Message}");
        }
    }
}

[HarmonyPatch(typeof(NRunMusicController), "_ExitTree")]
public static class LilyMusicControllerDetachPatch
{
    public static void Prefix()
    {
        LilyMusicController.Detach();
    }
}

/// <summary>
/// Lily 专属 BGM 播放控制器。绕开游戏的 FMOD 系统，自己用一个 AudioStreamPlayer
/// 播 <c>res://EnderLilies/audio/music/Lily_StageN.ogg</c>；根据
/// <see cref="ErosionManager.Erosion"/> 自动切 stage（1/2/3）。
/// </summary>
public static class LilyMusicController
{
    private static AudioStreamPlayer? _player;
    private static int _currentStage = -1;
    private static Action<int, int>? _erosionListener;

    private const string MusicDir = "res://EnderLilies/audio/music";

    public static void Attach(NRunMusicController host)
    {
        if (_player != null) return; // 幂等

        _player = new AudioStreamPlayer
        {
            Name = "LilyBgmPlayer",
            VolumeDb = -5f,
            Bus = "Master"
        };
        host.AddChild(_player);

        // 初始播放 + 监听侵蚀变化
        RefreshStage();
        _erosionListener = (_, _) => RefreshStage();
        ErosionManager.AddListener(_erosionListener);

        // 顺手停掉原 FMOD 音乐（避免重音）。若用户未放 ogg，则 RefreshStage 不会 Play，
        // 游戏会一片安静——此时用户可以删除 Patch 或把 _muteOriginal 改成 false。
        if (LilyModConfig.ReplaceMusic && _muteOriginal)
        {
            try { host.StopMusic(); } catch { /* ignore */ }
        }

        GD.Print("[EnderLilies] LilyMusicController attached.");
    }

    public static void Detach()
    {
        if (_erosionListener != null)
        {
            ErosionManager.RemoveListener(_erosionListener);
            _erosionListener = null;
        }
        _currentStage = -1;
        if (_player != null && GodotObject.IsInstanceValid(_player))
        {
            _player.Stop();
            _player.QueueFree();
        }
        _player = null;
    }

    // 若你暂时不想停原 BGM（比如 ogg 还没放进来），把这个改成 false
    private const bool _muteOriginal = true;

    private static void RefreshStage()
    {
        if (_player == null || !GodotObject.IsInstanceValid(_player)) return;

        int stage = GetStageFromErosion(ErosionManager.Erosion);
        if (stage == _currentStage) return;

        var stream = LoadStageStream(stage);
        if (stream == null)
        {
            GD.PrintErr($"[EnderLilies] Lily BGM stage {stage} missing, BGM not switched.");
            return;
        }

        _player.Stream = stream;
        // ogg 默认不循环；强制设为循环
        if (stream is AudioStreamOggVorbis ogg) ogg.Loop = true;
        _player.Play();
        _currentStage = stage;
        GD.Print($"[EnderLilies] Lily BGM switched to stage {stage}.");
    }

    private static int GetStageFromErosion(int erosion)
    {
        if (erosion >= 60) return 3;
        if (erosion >= 30) return 2;
        return 1;
    }

    private static AudioStream? LoadStageStream(int stage)
    {
        string path = $"{MusicDir}/Lily_Stage{stage}.ogg";
        if (!ResourceLoader.Exists(path)) return null;
        return ResourceLoader.Load<AudioStream>(path, null, ResourceLoader.CacheMode.Reuse);
    }
}
