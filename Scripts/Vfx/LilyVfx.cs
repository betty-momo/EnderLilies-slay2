using System;
using System.Threading;
using System.Threading.Tasks;
using EnderLilies.Scripts.Orbs;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace EnderLilies.Scripts.Vfx;

public static class LilyVfx
{
    public const string PurifyRestSiteVfxPath = "res://EnderLilies/scenes/vfx/purify_vfx.tscn";

    public static async Task PlayPurifyRestSiteVfx(Player player, CancellationToken ct = default)
    {
        SpawnPurifyRestSiteVfx(player);
        await Cmd.CustomScaledWait(1.1f, 1.4f, ignoreCombatEnd: false, ct);
    }

    public static Node2D? SpawnPurifyRestSiteVfx(Player player)
    {
        PlayPurifySfx();
        Shake(ShakeStrength.Weak, ShakeDuration.Short);
        return SpawnAtRestSitePlayer(PurifyRestSiteVfxPath, player, new Vector2(0f, -30f), fallbackDuration: 1.1);
    }

    public static Node2D? SpawnOnCombatCreature(string scenePath, Creature creature, Vector2 offset = default, double fallbackDuration = 1.0, int zIndex = 2000)
    {
        var room = NCombatRoom.Instance;
        if (room == null) return null;

        var creatureNode = room.GetCreatureNode(creature);
        if (creatureNode == null) return null;

        return SpawnAt(scenePath, room.CombatVfxContainer, creatureNode.VfxSpawnPosition, offset, zIndex, topLevel: true, fallbackDuration: fallbackDuration);
    }

    public static void PlayGuardianUltimateSfx(AbstractGuardianOrb guardian)
    {
        PlayAudioStream(guardian.UltimateSfxPath, guardian.UltimateSfxVolumeDb);
    }

    public static Node2D? SpawnGuardianUltimateVfx(AbstractGuardianOrb guardian, Creature target)
    {
        var path = guardian.UltimateVfxScenePath;
        if (string.IsNullOrWhiteSpace(path)) return null;
        return SpawnOnCombatCreature(path, target, guardian.UltimateVfxOffset, guardian.UltimateVfxDuration, guardian.UltimateVfxZIndex);
    }

    public static Node2D? SpawnAtRestSitePlayer(string scenePath, Player player, Vector2 offset = default, double fallbackDuration = 1.0, int zIndex = 2000)
    {
        var room = NRestSiteRoom.Instance;
        if (room == null) return null;

        var character = room.GetCharacterForPlayer(player);
        var position = character != null ? GetRestSiteCharacterCenter(character) : room.GlobalPosition;
        return SpawnAt(scenePath, room, position, offset, zIndex, topLevel: true, fallbackDuration: fallbackDuration);
    }

    public static Node2D? SpawnAt(string scenePath, Node parent, Vector2 globalPosition, Vector2 offset = default, int zIndex = 2000, bool topLevel = true, string animationName = "play", double fallbackDuration = 1.0, float fallbackScaleMultiplier = 1.25f)
    {
        if (string.IsNullOrWhiteSpace(scenePath) || !ResourceLoader.Exists(scenePath))
        {
            GD.PrintErr($"[EnderLilies] VFX scene missing: {scenePath}");
            return null;
        }

        var scene = ResourceLoader.Load<PackedScene>(scenePath, null, ResourceLoader.CacheMode.Reuse);
        var node = scene?.Instantiate<Node2D>(PackedScene.GenEditState.Disabled);
        if (node == null)
        {
            GD.PrintErr($"[EnderLilies] VFX instantiate failed: {scenePath}");
            return null;
        }

        node.TopLevel = topLevel;
        node.ZIndex = zIndex;
        parent.AddChildSafely(node);
        node.GlobalPosition = globalPosition + offset;
        PlayAndAutoFree(node, animationName, fallbackDuration, fallbackScaleMultiplier);
        return node;
    }

    private static Vector2 GetRestSiteCharacterCenter(NRestSiteCharacter character)
    {
        try
        {
            if (character.Hitbox != null)
            {
                var rect = character.Hitbox.GetGlobalRect();
                return rect.Position + rect.Size * 0.5f;
            }
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] Rest site character center failed: {e.Message}");
        }

        return character.GlobalPosition;
    }

    private static void PlayAndAutoFree(Node2D node, string animationName, double fallbackDuration, float fallbackScaleMultiplier)
    {
        var anim = node.GetNodeOrNull<AnimationPlayer>("AnimationPlayer");
        if (anim != null && anim.HasAnimation(animationName))
        {
            anim.AnimationFinished += _ => node.QueueFreeSafely();
            anim.Play(animationName);
            return;
        }

        if (fallbackDuration <= 0)
        {
            node.QueueFreeSafely();
            return;
        }

        var tween = node.CreateTween().SetParallel();
        tween.TweenProperty(node, "modulate:a", 0f, fallbackDuration).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(node, "scale", node.Scale * fallbackScaleMultiplier, fallbackDuration).SetEase(Tween.EaseType.Out);
        tween.Chain().TweenCallback(Callable.From(() => node.QueueFreeSafely()));
    }

    private static void PlayPurifySfx()
    {
        try { SfxCmd.Play("event:/sfx/ui/enchant_shimmer"); } catch { }
    }

    private static void PlayAudioStream(string? path, float volumeDb = 0f)
    {
        if (string.IsNullOrWhiteSpace(path) || !ResourceLoader.Exists(path)) return;
        var stream = ResourceLoader.Load<AudioStream>(path, null, ResourceLoader.CacheMode.Reuse);
        if (stream == null) return;

        var host = NCombatRoom.Instance?.CombatVfxContainer ?? (Node?)NGame.Instance;
        if (host == null) return;

        var player = new AudioStreamPlayer
        {
            Name = "LilyOneShotSfx",
            Stream = stream,
            VolumeDb = volumeDb,
            Bus = "Master"
        };
        host.AddChildSafely(player);
        player.Finished += player.QueueFreeSafely;
        player.Play();
    }

    private static void Shake(ShakeStrength strength, ShakeDuration duration)
    {
        try { NGame.Instance?.ScreenShake(strength, duration); } catch { }
    }
}
