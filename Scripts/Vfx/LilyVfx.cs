using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Utils;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace EnderLilies.Scripts.Vfx;

public static class LilyVfx
{
    public const string PurifyRestSiteVfxPath = "res://EnderLilies/scenes/vfx/purify_vfx.tscn";
    public const string FilthExecutionVfxPath = "res://EnderLilies/scenes/vfx/filth_execution_vfx.tscn";

    private static readonly HashSet<Creature> PendingPurificationKills = new();
    private static int _purificationScopeDepth;

    public static bool IsInPurificationKillScope => _purificationScopeDepth > 0;

    public static IDisposable BeginPurificationKillScope()
    {
        _purificationScopeDepth++;
        return new PurificationScopeToken();
    }

    public static void MarkPendingPurificationKill(Creature? creature)
    {
        if (creature != null)
        {
            PendingPurificationKills.Add(creature);
        }
    }

    public static void UnmarkPendingPurificationKill(Creature? creature)
    {
        if (creature != null)
        {
            PendingPurificationKills.Remove(creature);
        }
    }

    public static bool ConsumePurificationKill(Creature? creature)
    {
        if (creature == null) return false;
        bool wasMarked = PendingPurificationKills.Remove(creature);
        return wasMarked || _purificationScopeDepth > 0;
    }

    private sealed class PurificationScopeToken : IDisposable
    {
        private bool _disposed;
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _purificationScopeDepth = Math.Max(0, _purificationScopeDepth - 1);
        }
    }

    public static async Task PlayPurifyRestSiteVfx(Player player, CancellationToken ct = default)
    {
        SpawnPurifyRestSiteVfx(player);
        await Cmd.CustomScaledWait(1.25f, 1.55f, ignoreCombatEnd: false, ct);
    }

    public static Node2D? SpawnPurifyRestSiteVfx(Player player)
    {
        PlayPurifySfx();
        Shake(ShakeStrength.Weak, ShakeDuration.Short);
        return SpawnAtRestSitePlayer(PurifyRestSiteVfxPath, player, new Vector2(0f, -24f), fallbackDuration: 1.6);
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

    /// <summary>
    /// Executes an entity whose Filth reached its current HP using the authentic
    /// Ender Lilies petrify -> white-fissure -> ash-dissolve sequence via NCreature.StartDeathAnim.
    /// </summary>
    public static async Task ExecuteWithPurification(Creature target)
    {
        if (target == null || !target.IsAlive) return;

        PlayLilyPurificationAnimation(target);
        MarkPendingPurificationKill(target);
        try
        {
            await CreatureCmd.Kill(target);
        }
        finally
        {
            UnmarkPendingPurificationKill(target);
        }

        // Wait briefly so the player sees the petrify-and-ash purification finish cleanly.
        await Cmd.CustomScaledWait(1.15f, 1.55f, ignoreCombatEnd: true);
    }

    public static async Task RunPurificationDeathSequence(NCreature creatureNode, Tween? uiTween)
    {
        if (!GodotObject.IsInstanceValid(creatureNode)) return;

        FreezeSpinePose(creatureNode);
        var overlay = FilthExecutionOverlay.GetOrAttachForDeath(creatureNode);
        double duration = 1.62;
        overlay?.BeginPetrifyAndAshDissolve(out duration);

        // Beat 1: Hold brief silence as enemy freezes into stone and fissures ignite pure white.
        await Cmd.Wait(0.36f, ignoreCombatEnd: true);
        if (!GodotObject.IsInstanceValid(creatureNode)) return;

        // Beat 2: Spawn purification light, white petals, shockwave ring, and crumbling ash particles.
        PlayPurifySfx();
        Shake(ShakeStrength.Weak, ShakeDuration.Short);
        var room = NCombatRoom.Instance;
        if (room != null && GodotObject.IsInstanceValid(room.CombatVfxContainer))
        {
            SpawnAt(
                FilthExecutionVfxPath,
                room.CombatVfxContainer,
                creatureNode.VfxSpawnPosition,
                new Vector2(0f, -16f),
                zIndex: 2300,
                topLevel: true,
                fallbackDuration: 1.85);
        }

        // Beat 3 & 4: Wait for top-to-bottom stone-to-ash dissolve to reach 100%.
        float remaining = Mathf.Max(0.2f, (float)(duration - 0.36));
        await Cmd.Wait(remaining, ignoreCombatEnd: true);

        if (uiTween != null && uiTween.IsValid() && uiTween.IsRunning())
        {
            await uiTween.AwaitFinished(creatureNode);
        }

        if (GodotObject.IsInstanceValid(creatureNode))
        {
            NCombatRoom.Instance?.RemoveCreatureNode(creatureNode);
            creatureNode.QueueFreeSafely();
        }
    }

    private static void FreezeSpinePose(NCreature creatureNode)
    {
        try
        {
            if (creatureNode.Visuals?.SpineBody != null)
            {
                using MegaTrackEntry? track = creatureNode.Visuals.SpineAnimation.GetCurrentTrack();
                track?.SetTimeScale(0f);
            }
        }
        catch
        {
        }
    }

    public static void PlayLilyPurificationAnimation(Creature? target)
    {
        var combatState = target?.CombatState ?? CombatManager.Instance.DebugOnlyGetState();
        if (combatState == null) return;

        foreach (Creature ally in combatState.GetCreaturesOnSide(CombatSide.Player))
        {
            if (!ally.IsAlive || ally.Player?.Character is not LilyCharacter) continue;
            if (target != null)
            {
                SpineHelper.PrepareLilyAnimation(ally, target);
            }
            NCombatRoom.Instance?.GetCreatureNode(ally)?.SetAnimationTrigger("Cast");
            break;
        }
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
        RestartChildParticles(node);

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

    private static void RestartChildParticles(Node root)
    {
        foreach (var child in root.GetChildren())
        {
            if (child is GpuParticles2D gpu && gpu.OneShot)
            {
                gpu.Restart();
                gpu.Emitting = true;
            }
            else if (child is CpuParticles2D cpu && cpu.OneShot)
            {
                cpu.Restart();
                cpu.Emitting = true;
            }
            RestartChildParticles(child);
        }
    }

    public static void PlayPurifySfx()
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
