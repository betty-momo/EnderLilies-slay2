using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Utils;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace EnderLilies.Scripts.Vfx;

/// <summary>
/// Choreographs Black Knight's authentic Ender Lilies SP Last Rites ("绯红狂岚 · 紫电破空终焉斩"),
/// matched directly to original Ender Lilies gameplay footage:
///   - Wind-up & Rush: Swirling deep blood-crimson & black blight smoke + vivid violet-magenta blade charge
///   - Rapid Prequel Slashes (Beats 1–4): Feathered non-circular crimson & electric-violet sword slashes
///   - Climax Burst (Beat 5, 0.94s): Giant radiating starburst fan of straight diagonal sword-beams (T_S5000_Sp_03)
///     erupting from Black Knight's sword tip — fiery crimson-scarlet upper rays + electric violet-magenta
///     middle/lower rays + blinding white-hot cores, fading into deep crimson-violet afterglow rays!
/// </summary>
public partial class BlackKnightUltimateDirector : Node2D
{
    private const string SpineDataPath = "res://EnderLilies/spine/guardians/blackknight_spine_data.tres";
    private const string UltimateAnim = "s5000_Unknown/attack_SP_Lv4";
    private const string DashPoseAnim = "s5000_Unknown/attack_A_move";

    private const string Sp02SmokeArcPath = "res://EnderLilies/images/vfx/guardians/S5000_Sp_02.png";
    private const string Sp03RayFanPath = "res://EnderLilies/images/vfx/guardians/S5000_Sp_03.png";
    private const string FlurryArcsPath = "res://EnderLilies/images/vfx/guardians/SwordFlurryArcs.png";
    private const string ThrustWavePath = "res://EnderLilies/images/vfx/guardians/SwordThrustWave.png";
    private const string ImpactSprayPath = "res://EnderLilies/images/vfx/guardians/SlashImpactSpray.png";
    private const string LilyCrestPath = "res://EnderLilies/images/vfx/guardians/LilyCrest.png";
    private const string SlashStreakPath = "res://EnderLilies/images/vfx/guardians/Slash01.png";
    private const string Flash01Path = "res://EnderLilies/images/vfx/guardians/Flash01.png";
    private const string AccessLightPath = "res://EnderLilies/images/vfx/filth/AccessLight.png";
    private const string ShinePath = "res://EnderLilies/images/vfx/filth/Shine.png";
    private const string PrayGlowPath = "res://EnderLilies/images/vfx/filth/Pray.png";
    private const string LightPillarPath = "res://EnderLilies/images/vfx/filth/Light_Pillar.png";
    private const string MiasmaPath = "res://EnderLilies/images/vfx/filth/Mowa11_G.png";
    private const string GrayParticleShaderPath = "res://EnderLilies/shaders/grayscale_alpha_particle.gdshader";

    private const string QuickSlashSfx = "event:/sfx/enemy/enemy_attacks/the_kin_minion/the_kin_minion_quick_slash";
    private const string SoulSlashSfx = "event:/sfx/enemy/enemy_attacks/spectral_knight/spectral_knight_soul_slash";
    private const string FinisherBladeSfx = "event:/sfx/characters/regent/regent_sovereign_blade";
    private const string HeavyImpactSfx = "event:/sfx/actions/damage/damage_impact_heavy";

    private const float AnimTimeScale = 1.30f;
    private const float ForegroundScale = 0.46f;

    // Video-matched Ender Lilies Umbral Knight SP palette:
    // Fiery Scarlet-Crimson + Electric Violet-Magenta + Blinding White-Lavender Core + Blood-Black Blight Mist
    private static readonly Color WhiteLavenderCore = new(1.00f, 0.94f, 1.00f, 1.0f);
    private static readonly Color ElectricViolet = new(0.84f, 0.16f, 1.00f, 0.98f);
    private static readonly Color NeonMagenta = new(0.98f, 0.20f, 0.88f, 0.96f);
    private static readonly Color FieryCrimson = new(1.00f, 0.22f, 0.14f, 0.96f);
    private static readonly Color DeepBloodCrimson = new(0.76f, 0.05f, 0.12f, 0.88f);
    private static readonly Color DarkBlightSmoke = new(0.28f, 0.02f, 0.06f, 0.86f);

    private static CanvasItemMaterial? _sharedAddMaterial;
    private static ShaderMaterial? _sharedBlightMaterial;

    private readonly TaskCompletionSource<bool> _impactTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<NCreature> _targetNodes = new();
    private readonly List<Creature> _targetEntities = new();

    private Player? _owner;
    private BlackKnightOrb? _orb;
    private Vector2 _originPos;
    private Vector2 _strikePos;
    private float _minEnemyX;
    private float _maxEnemyX;
    private float _avgChestY;
    private float _flipSign = -1f;

    private Node2D? _foregroundSpine;
    private ColorRect? _backdropDimmer;
    private Sprite2D? _footGlow;
    private Sprite2D? _bladeChargeGlow;
    private GpuParticles2D? _footMiasma;

    private double _elapsed;
    private int _stage;
    private bool _restoredFormation;

    public static Task PlayUntilFinisherImpact(
        Player owner,
        BlackKnightOrb orb,
        IReadOnlyList<Creature> enemies)
    {
        var room = NCombatRoom.Instance;
        if (room == null || !IsInstanceValid(room.CombatVfxContainer) || enemies.Count == 0)
        {
            GuardianFormationManager.PlayAttackAnimation(owner, orb);
            foreach (var enemy in enemies)
            {
                LilyVfx.SpawnGuardianUltimateVfx(orb, enemy);
            }
            return Task.CompletedTask;
        }

        var director = new BlackKnightUltimateDirector
        {
            Name = "BlackKnightUltimateDirector",
            TopLevel = true,
            ZIndex = 2160
        };
        room.CombatVfxContainer.AddChildSafely(director);
        director.InitializeSequence(room, owner, orb, enemies);
        return director._impactTcs.Task;
    }

    public override void _ExitTree()
    {
        RestoreFormationGuardian(immediate: true);
        _impactTcs.TrySetResult(false);
        if (_backdropDimmer != null && IsInstanceValid(_backdropDimmer))
        {
            _backdropDimmer.QueueFreeSafely();
        }
    }

    private void InitializeSequence(
        NCombatRoom room,
        Player owner,
        BlackKnightOrb orb,
        IReadOnlyList<Creature> enemies)
    {
        _owner = owner;
        _orb = orb;

        if (!GuardianFormationManager.TryGetGuardianGroundOrigin(owner, orb, out _originPos, out _flipSign))
        {
            var lilyNode = room.GetCreatureNode(owner.Creature);
            _originPos = lilyNode != null
                ? lilyNode.GetBottomOfHitbox() + new Vector2(-52f, -13f)
                : new Vector2(420f, 640f);
            _flipSign = -1f;
        }

        float sumGroundY = 0f;
        float sumChestY = 0f;
        _minEnemyX = float.MaxValue;
        _maxEnemyX = float.MinValue;

        foreach (var enemy in enemies)
        {
            if (enemy == null || !enemy.IsAlive) continue;
            _targetEntities.Add(enemy);
            var node = room.GetCreatureNode(enemy);
            if (node == null || !IsInstanceValid(node)) continue;

            _targetNodes.Add(node);
            Vector2 bottom = node.GetBottomOfHitbox();
            Vector2 chest = node.VfxSpawnPosition;
            _minEnemyX = Mathf.Min(_minEnemyX, bottom.X);
            _maxEnemyX = Mathf.Max(_maxEnemyX, bottom.X);
            sumGroundY += bottom.Y;
            sumChestY += chest.Y;
        }

        if (_targetNodes.Count == 0)
        {
            _impactTcs.TrySetResult(true);
            this.QueueFreeSafely();
            return;
        }

        float avgGroundY = sumGroundY / _targetNodes.Count;
        _avgChestY = sumChestY / _targetNodes.Count;

        float dir = -_flipSign; // +1 when facing right
        float desiredX = dir >= 0f
            ? Mathf.Max(_originPos.X + 80f, _minEnemyX - 560f)
            : Mathf.Min(_originPos.X - 80f, _maxEnemyX + 560f);
        _strikePos = new Vector2(desiredX, avgGroundY + 8f);

        GuardianFormationManager.SetGuardianSequenceHidden(owner, orb, hidden: true, fadeSeconds: 0.06);

        CreateBackdropDimmer(room);
        SpawnLilyPrayerAndCrest(room, owner);
        SpawnDashAndCrimsonCharge();
        CreateForegroundBlackKnight();
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;

        // Beat 1 (0.11s): Downward diagonal violet-magenta & crimson sword rend
        if (_stage == 0 && _elapsed >= 0.11)
        {
            _stage = 1;
            PlaySfxSafe(QuickSlashSfx);
            ScreenShakeSafe(ShakeStrength.Weak, ShakeDuration.Short);
            foreach (var node in GetValidTargetNodes())
            {
                SpawnBlightedSlashOnTarget(node.VfxSpawnPosition + new Vector2(0f, -6f), -0.56f, flipY: false, useVioletPrimary: true);
                NudgeTarget(node, new Vector2(-_flipSign * 8f, 3f));
            }
        }

        // Beat 2 (0.27s): Reverse upward fiery-crimson & violet fang slash
        if (_stage == 1 && _elapsed >= 0.27)
        {
            _stage = 2;
            PlaySfxSafe(SoulSlashSfx);
            foreach (var node in GetValidTargetNodes())
            {
                SpawnBlightedSlashOnTarget(node.VfxSpawnPosition + new Vector2(8f, -12f), 0.62f, flipY: true, useVioletPrimary: false);
                NudgeTarget(node, new Vector2(-_flipSign * 7f, -5f));
            }
        }

        // Beat 3 (0.43s): Piercing horizontal violet-crimson sword wind across entire enemy line
        if (_stage == 2 && _elapsed >= 0.43)
        {
            _stage = 3;
            PlaySfxSafe(QuickSlashSfx);
            ScreenShakeSafe(ShakeStrength.Weak, ShakeDuration.Short);
            SpawnFormationWidePiercingWave();
            foreach (var node in GetValidTargetNodes())
            {
                SpawnSparkFlash(node.VfxSpawnPosition, 1.35f, NeonMagenta);
                NudgeTarget(node, new Vector2(-_flipSign * 11f, 0f));
            }
        }

        // Beat 4 (0.59s): Billowing crimson mist arch (step_82_shot_6!) + upward violet slash spray
        if (_stage == 3 && _elapsed >= 0.59)
        {
            _stage = 4;
            PlaySfxSafe(SoulSlashSfx);
            SpawnCrimsonMistArch(_strikePos + new Vector2(-_flipSign * 120f, -88f));
            foreach (var node in GetValidTargetNodes())
            {
                SpawnRisingVioletCrimsonSpray(node.VfxSpawnPosition + new Vector2(0f, -14f));
                NudgeTarget(node, new Vector2(-_flipSign * 5f, -9f));
            }
        }

        // Pre-burst focal charge glint (0.76s): Blazing magenta-violet focal star at sword draw!
        if (_stage == 4 && _elapsed >= 0.76)
        {
            _stage = 5;
            Vector2 glintPos = _strikePos + new Vector2(-_flipSign * 360f, -68f);
            SpawnFocalChargeGlint(glintPos);
        }

        // Beat 5 Finisher (0.94s): THE ICONIC GIANT RADIATING VIOLET-CRIMSON SWORD-BEAM FAN ERUPTION!
        if (_stage == 5 && _elapsed >= 0.94)
        {
            _stage = 6;
            TriggerAuthenticFanBurstFinisher();
            _impactTcs.TrySetResult(true);
        }

        // Follow-through dissolve & shadow return (1.32s)
        if (_stage == 6 && _elapsed >= 1.32)
        {
            _stage = 7;
            BeginShadowReturn();
        }

        // Cleanup (1.60s)
        if (_stage == 7 && _elapsed >= 1.60)
        {
            _stage = 8;
            RestoreFormationGuardian(immediate: false);
            this.QueueFreeSafely();
        }
    }

    private IEnumerable<NCreature> GetValidTargetNodes()
    {
        foreach (var node in _targetNodes)
        {
            if (IsInstanceValid(node) && node.Entity is { IsAlive: true })
            {
                yield return node;
            }
        }
    }

    private void CreateBackdropDimmer(NCombatRoom room)
    {
        var dimmer = new ColorRect
        {
            Name = "BlackKnightFocusDimmer",
            Color = new Color(0.06f, 0.01f, 0.03f, 0f),
            Position = new Vector2(-600f, -400f),
            Size = new Vector2(3600f, 2200f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            TopLevel = true,
            ZIndex = 1850
        };
        room.CombatVfxContainer.AddChildSafely(dimmer);
        _backdropDimmer = dimmer;

        var tw = dimmer.CreateTween();
        tw.TweenProperty(dimmer, "color:a", 0.42f, 0.12)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.Out);
    }

    private void SpawnLilyPrayerAndCrest(NCombatRoom room, Player owner)
    {
        var lilyNode = room.GetCreatureNode(owner.Creature);
        Vector2 lilyCenter = lilyNode != null ? lilyNode.VfxSpawnPosition : _originPos + new Vector2(45f, -72f);

        // Soft white prayer aura around Lily (seen in step_46_shot_2 & step_82_shot_3!)
        var prayTex = LoadTex(PrayGlowPath);
        if (prayTex != null)
        {
            var lilyHalo = new Sprite2D
            {
                Texture = prayTex,
                Material = GetAddMaterial(),
                GlobalPosition = lilyCenter,
                Scale = new Vector2(0.85f, 0.85f),
                Modulate = new Color(1.0f, 0.92f, 0.96f, 0.65f),
                ZIndex = 4
            };
            AddChild(lilyHalo);
            var hTw = lilyHalo.CreateTween().SetParallel();
            hTw.TweenProperty(lilyHalo, "scale", new Vector2(1.65f, 1.65f), 0.55).SetEase(Tween.EaseType.Out);
            hTw.TweenProperty(lilyHalo, "modulate:a", 0f, 0.55).SetEase(Tween.EaseType.In);
            hTw.Chain().TweenCallback(Callable.From(() => lilyHalo.QueueFreeSafely()));
        }

        var crestTex = LoadTex(LilyCrestPath);
        if (crestTex != null)
        {
            var crest = new Sprite2D
            {
                Texture = crestTex,
                Material = GetAddMaterial(),
                GlobalPosition = _originPos + new Vector2(0f, -92f),
                Scale = new Vector2(0.28f, 0.28f),
                Modulate = new Color(0.95f, 0.55f, 1.0f, 0.78f),
                ZIndex = 5
            };
            AddChild(crest);
            var tw = crest.CreateTween().SetParallel();
            tw.TweenProperty(crest, "scale", new Vector2(0.56f, 0.56f), 0.36).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(crest, "modulate:a", 0f, 0.36).SetEase(Tween.EaseType.In);
            tw.Chain().TweenCallback(Callable.From(() => crest.QueueFreeSafely()));
        }
    }

    private void SpawnDashAndCrimsonCharge()
    {
        SpawnCrimsonSmokeBurst(_originPos + new Vector2(0f, -48f), 12);

        Vector2 startMid = _originPos + new Vector2(0f, -68f);
        Vector2 endMid = _strikePos + new Vector2(0f, -68f);
        Vector2 diff = endMid - startMid;
        float dist = Mathf.Max(80f, diff.Length());
        float angle = diff.Angle();

        var streakTex = LoadTex(SlashStreakPath);
        if (streakTex != null)
        {
            var crimsonWake = new Sprite2D
            {
                Texture = streakTex,
                Material = GetAddMaterial(),
                GlobalPosition = (startMid + endMid) * 0.5f,
                Rotation = angle,
                Scale = new Vector2(dist / Mathf.Max(1f, streakTex.GetWidth()) * 1.25f, 0.54f),
                Modulate = DeepBloodCrimson
            };
            AddChild(crimsonWake);

            var violetCore = new Sprite2D
            {
                Texture = streakTex,
                Material = GetAddMaterial(),
                GlobalPosition = (startMid + endMid) * 0.5f,
                Rotation = angle,
                Scale = new Vector2(dist / Mathf.Max(1f, streakTex.GetWidth()) * 1.16f, 0.24f),
                Modulate = NeonMagenta
            };
            AddChild(violetCore);

            var tw = CreateTween().SetParallel();
            tw.TweenProperty(crimsonWake, "scale:y", 0.05f, 0.26).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(crimsonWake, "modulate:a", 0f, 0.26).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(violetCore, "scale:y", 0.02f, 0.20).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(violetCore, "modulate:a", 0f, 0.20).SetEase(Tween.EaseType.Out);
        }

        SpawnDashAfterimage(_originPos.Lerp(_strikePos, 0.36f), 0.42f, new Color(0.72f, 0.08f, 0.22f, 0.46f), 0.20);
        SpawnDashAfterimage(_originPos.Lerp(_strikePos, 0.70f), 0.44f, new Color(0.82f, 0.16f, 0.88f, 0.54f), 0.26);
    }

    private void SpawnDashAfterimage(Vector2 pos, float scale, Color color, double fadeDuration)
    {
        var ghost = CreateBlackKnightSpine(scale, color);
        if (ghost == null) return;

        ghost.GlobalPosition = pos;
        AddChild(ghost);
        SpineAnimationPlayer.Get(ghost).Play(DashPoseAnim, loop: false, timeScale: 0.4f);

        var tw = ghost.CreateTween();
        tw.TweenProperty(ghost, "modulate:a", 0f, fadeDuration)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.Out);
        tw.TweenCallback(Callable.From(() => ghost.QueueFreeSafely()));
    }

    private void CreateForegroundBlackKnight()
    {
        var spine = CreateBlackKnightSpine(ForegroundScale, Colors.White);
        if (spine == null) return;

        Vector2 entryPos = _strikePos + new Vector2(_flipSign * 54f, 0f);
        spine.GlobalPosition = entryPos;
        spine.ZIndex = 10;
        AddChild(spine);
        _foregroundSpine = spine;

        SpineAnimationPlayer.Get(spine).Play(UltimateAnim, loop: false, timeScale: AnimTimeScale);

        var slide = spine.CreateTween();
        slide.TweenProperty(spine, "global_position", _strikePos, 0.08)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);

        // Vivid violet-magenta blade charge glow (seen in step_82_shot_3 & step_46_shot_2!)
        var streakTex = LoadTex(SlashStreakPath);
        if (streakTex != null)
        {
            _bladeChargeGlow = new Sprite2D
            {
                Texture = streakTex,
                Material = GetAddMaterial(),
                GlobalPosition = _strikePos + new Vector2(-_flipSign * 42f, -64f),
                Rotation = -0.35f * (-_flipSign),
                Scale = new Vector2(0.78f, 0.44f),
                Modulate = NeonMagenta,
                ZIndex = 12
            };
            AddChild(_bladeChargeGlow);
            var bTw = _bladeChargeGlow.CreateTween().SetParallel();
            bTw.TweenProperty(_bladeChargeGlow, "scale", new Vector2(1.15f, 0.62f), 0.45).SetEase(Tween.EaseType.Out);
            bTw.TweenProperty(_bladeChargeGlow, "modulate:a", 0f, 0.55).SetEase(Tween.EaseType.In);
        }

        // Deep crimson blight ground glow & billowing red-black smoke around Black Knight
        var prayTex = LoadTex(PrayGlowPath);
        if (prayTex != null)
        {
            _footGlow = new Sprite2D
            {
                Texture = prayTex,
                Material = GetAddMaterial(),
                GlobalPosition = _strikePos + new Vector2(0f, -12f),
                Scale = new Vector2(1.55f, 0.45f),
                Modulate = DeepBloodCrimson,
                ZIndex = 2
            };
            AddChild(_footGlow);
        }

        var miasmaTex = LoadTex(MiasmaPath);
        if (miasmaTex != null)
        {
            var proc = new ParticleProcessMaterial
            {
                ParticleFlagDisableZ = true,
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
                EmissionBoxExtents = new Vector3(56f, 18f, 1f),
                Direction = new Vector3(0.2f, -1f, 0f),
                Spread = 45f,
                InitialVelocityMin = 32f,
                InitialVelocityMax = 78f,
                Gravity = new Vector3(0f, -26f, 0f),
                ScaleMin = 0.42f,
                ScaleMax = 0.78f,
                Color = new Color(0.56f, 0.04f, 0.12f, 0.82f)
            };
            _footMiasma = new GpuParticles2D
            {
                Texture = miasmaTex,
                Material = GetBlightMaterial(),
                ProcessMaterial = proc,
                Amount = 18,
                Lifetime = 0.75,
                Emitting = true,
                GlobalPosition = _strikePos + new Vector2(-_flipSign * 24f, -24f),
                ZIndex = 3
            };
            AddChild(_footMiasma);
        }
    }

    private Node2D? CreateBlackKnightSpine(float scale, Color modulate)
    {
        if (!ResourceLoader.Exists(SpineDataPath)) return null;
        var data = ResourceLoader.Load<Resource>(SpineDataPath);
        if (data == null) return null;
        SpineHelper.ConfigureAnimationMix(data);

        try
        {
            var sprite = (Node2D)ClassDB.Instantiate("SpineSprite");
            sprite.Set("skeleton_data_res", data);
            sprite.Scale = new Vector2(_flipSign * scale, scale);
            sprite.Modulate = modulate;
            SpineAnimationPlayer.Attach(sprite, "BlackKnightUltimate", new[] { "s5000_Unknown", "_common" });
            return sprite;
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] BlackKnightUltimateDirector Spine instantiate failed: {e.Message}");
            return null;
        }
    }

    private void SpawnBlightedSlashOnTarget(Vector2 center, float baseAngle, bool flipY, bool useVioletPrimary)
    {
        var flurryTex = LoadTex(FlurryArcsPath);
        var slashTex = LoadTex(SlashStreakPath);
        if (flurryTex == null || slashTex == null) return;

        float sySign = flipY ? -1f : 1f;
        Color outerCol = useVioletPrimary ? ElectricViolet : FieryCrimson;
        Color secondaryCol = useVioletPrimary ? DeepBloodCrimson : NeonMagenta;

        var holder = new Node2D { GlobalPosition = center, ZIndex = 20 };
        AddChild(holder);

        var outerBeam = new Sprite2D
        {
            Texture = slashTex,
            Material = GetAddMaterial(),
            Rotation = baseAngle,
            Scale = new Vector2(0.88f, 0.42f * sySign),
            Modulate = outerCol
        };
        holder.AddChild(outerBeam);

        var flurry = new Sprite2D
        {
            Texture = flurryTex,
            Material = GetAddMaterial(),
            Rotation = baseAngle * 0.65f,
            Scale = new Vector2(0.38f, 0.30f * sySign),
            Modulate = secondaryCol
        };
        holder.AddChild(flurry);

        var whiteCore = new Sprite2D
        {
            Texture = slashTex,
            Material = GetAddMaterial(),
            Rotation = baseAngle,
            Scale = new Vector2(0.76f, 0.20f * sySign),
            Modulate = WhiteLavenderCore
        };
        holder.AddChild(whiteCore);

        SpawnSparkFlash(center, 1.05f, outerCol);

        float endRot = baseAngle + (flipY ? -0.22f : 0.22f);
        var tw = holder.CreateTween().SetParallel();
        tw.TweenProperty(outerBeam, "scale", new Vector2(1.56f, 0.10f * sySign), 0.25).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(outerBeam, "modulate:a", 0f, 0.26).SetEase(Tween.EaseType.In);

        tw.TweenProperty(flurry, "rotation", endRot * 0.75f, 0.24).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(flurry, "scale", new Vector2(0.68f, 0.48f * sySign), 0.24).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(flurry, "modulate:a", 0f, 0.25).SetEase(Tween.EaseType.In);

        tw.TweenProperty(whiteCore, "scale", new Vector2(1.60f, 0.04f * sySign), 0.18).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(whiteCore, "modulate:a", 0f, 0.18).SetEase(Tween.EaseType.In);

        tw.Chain().TweenCallback(Callable.From(() => holder.QueueFreeSafely()));
    }

    private void SpawnFormationWidePiercingWave()
    {
        var thrustTex = LoadTex(ThrustWavePath);
        var streakTex = LoadTex(SlashStreakPath);
        if (streakTex == null) return;

        float left = Mathf.Min(_strikePos.X + 110f, _minEnemyX - 95f);
        float right = Mathf.Max(_strikePos.X + 460f, _maxEnemyX + 120f);
        float span = Mathf.Clamp(right - left, 340f, 1150f);
        Vector2 center = new((left + right) * 0.5f, _avgChestY);
        float dirAngle = _flipSign < 0f ? 0f : Mathf.Pi;

        var holder = new Node2D { GlobalPosition = center, ZIndex = 22 };
        AddChild(holder);

        var crimsonBeam = new Sprite2D
        {
            Texture = streakTex,
            Material = GetAddMaterial(),
            Rotation = dirAngle - 0.03f,
            Scale = new Vector2(span / Mathf.Max(1f, streakTex.GetWidth()) * 1.26f, 0.56f),
            Modulate = FieryCrimson
        };
        holder.AddChild(crimsonBeam);

        Sprite2D? violetThrust = null;
        if (thrustTex != null)
        {
            violetThrust = new Sprite2D
            {
                Texture = thrustTex,
                Material = GetAddMaterial(),
                Rotation = dirAngle - Mathf.Pi * 0.5f,
                Scale = new Vector2(0.72f, span / Mathf.Max(1f, thrustTex.GetHeight()) * 0.98f),
                Modulate = ElectricViolet
            };
            holder.AddChild(violetThrust);
        }

        var coreBeam = new Sprite2D
        {
            Texture = streakTex,
            Material = GetAddMaterial(),
            Rotation = dirAngle - 0.03f,
            Scale = new Vector2(span / Mathf.Max(1f, streakTex.GetWidth()) * 1.22f, 0.24f),
            Modulate = WhiteLavenderCore
        };
        holder.AddChild(coreBeam);

        var tw = holder.CreateTween().SetParallel();
        tw.TweenProperty(crimsonBeam, "scale:y", 0.08f, 0.26).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(crimsonBeam, "modulate:a", 0f, 0.26).SetEase(Tween.EaseType.In);

        tw.TweenProperty(coreBeam, "scale:y", 0.02f, 0.20).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(coreBeam, "modulate:a", 0f, 0.20).SetEase(Tween.EaseType.In);

        if (violetThrust != null)
        {
            tw.TweenProperty(violetThrust, "scale:x", 1.12f, 0.25).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(violetThrust, "modulate:a", 0f, 0.25).SetEase(Tween.EaseType.In);
        }

        tw.Chain().TweenCallback(Callable.From(() => holder.QueueFreeSafely()));
    }

    private void SpawnCrimsonMistArch(Vector2 center)
    {
        // Reproduces step_82_shot_6: dark blood-crimson smoke arch swirling overhead right before the burst!
        var sp02 = LoadTex(Sp02SmokeArcPath);
        if (sp02 == null) return;

        var mistArch = new Sprite2D
        {
            Texture = sp02,
            Material = GetAddMaterial(),
            GlobalPosition = center,
            Rotation = -0.18f,
            Scale = new Vector2(-_flipSign * 0.68f, 0.52f),
            Modulate = DeepBloodCrimson,
            ZIndex = 14
        };
        AddChild(mistArch);

        var tw = mistArch.CreateTween().SetParallel();
        tw.TweenProperty(mistArch, "scale", new Vector2(-_flipSign * 1.05f, 0.76f), 0.30).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(mistArch, "modulate:a", 0f, 0.30).SetEase(Tween.EaseType.In);
        tw.Chain().TweenCallback(Callable.From(() => mistArch.QueueFreeSafely()));
    }

    private void SpawnRisingVioletCrimsonSpray(Vector2 center)
    {
        var sprayTex = LoadTex(ImpactSprayPath);
        if (sprayTex == null) return;

        var holder = new Node2D { GlobalPosition = center, ZIndex = 22 };
        AddChild(holder);

        var crimsonSpray = new Sprite2D
        {
            Texture = sprayTex,
            Material = GetAddMaterial(),
            Rotation = -0.36f,
            Scale = new Vector2(0.52f, 0.52f),
            Modulate = FieryCrimson
        };
        holder.AddChild(crimsonSpray);

        var violetSpray = new Sprite2D
        {
            Texture = sprayTex,
            Material = GetAddMaterial(),
            Rotation = -0.24f,
            Scale = new Vector2(0.46f, 0.46f),
            Modulate = ElectricViolet
        };
        holder.AddChild(violetSpray);

        var tw = holder.CreateTween().SetParallel();
        tw.TweenProperty(crimsonSpray, "scale", new Vector2(0.98f, 1.05f), 0.25).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(crimsonSpray, "modulate:a", 0f, 0.26).SetEase(Tween.EaseType.In);
        tw.TweenProperty(violetSpray, "scale", new Vector2(0.92f, 0.98f), 0.22).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(violetSpray, "modulate:a", 0f, 0.22).SetEase(Tween.EaseType.In);
        tw.Chain().TweenCallback(Callable.From(() => holder.QueueFreeSafely()));
    }

    private void SpawnFocalChargeGlint(Vector2 pos)
    {
        var shineTex = LoadTex(ShinePath);
        var lightTex = LoadTex(AccessLightPath);
        if (shineTex == null || lightTex == null) return;

        var star = new Sprite2D
        {
            Texture = shineTex,
            Material = GetAddMaterial(),
            GlobalPosition = pos,
            Scale = new Vector2(0.45f, 0.45f),
            Modulate = WhiteLavenderCore,
            ZIndex = 28
        };
        AddChild(star);

        var glow = new Sprite2D
        {
            Texture = lightTex,
            Material = GetAddMaterial(),
            GlobalPosition = pos,
            Scale = new Vector2(0.8f, 0.8f),
            Modulate = NeonMagenta,
            ZIndex = 27
        };
        AddChild(glow);

        var tw = CreateTween().SetParallel();
        tw.TweenProperty(star, "scale", new Vector2(1.65f, 1.65f), 0.18).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(star, "rotation", 0.78f, 0.20);
        tw.TweenProperty(star, "modulate:a", 0f, 0.20).SetEase(Tween.EaseType.In);

        tw.TweenProperty(glow, "scale", new Vector2(2.6f, 0.55f), 0.20).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(glow, "modulate:a", 0f, 0.20).SetEase(Tween.EaseType.In);

        tw.Chain().TweenCallback(Callable.From(() =>
        {
            star.QueueFreeSafely();
            glow.QueueFreeSafely();
        }));
    }

    /// <summary>
    /// Reproduces final_step_114.png (peak burst) -> step_46_shot_3.png (crimson-violet afterglow):
    /// Giant radiating fan of straight sword-beams shooting diagonally upward & forward from Black Knight's
    /// sword tip, grading from fiery crimson-scarlet (upper rays) to electric violet-magenta (middle/lower rays)
    /// with blinding white-hot cores!
    /// </summary>
    private void TriggerAuthenticFanBurstFinisher()
    {
        PlaySfxSafe(FinisherBladeSfx);
        PlaySfxSafe(HeavyImpactSfx);
        ScreenShakeSafe(ShakeStrength.Strong, ShakeDuration.Short);

        if (_backdropDimmer != null && IsInstanceValid(_backdropDimmer))
        {
            _backdropDimmer.Color = new Color(0.95f, 0.62f, 0.96f, 0.24f);
            var dimTw = _backdropDimmer.CreateTween();
            dimTw.TweenProperty(_backdropDimmer, "color", new Color(0.18f, 0.02f, 0.08f, 0.36f), 0.10);
            dimTw.TweenProperty(_backdropDimmer, "color:a", 0f, 0.46).SetEase(Tween.EaseType.Out);
        }

        float dirSign = -_flipSign; // +1 facing right
        Vector2 focalOrigin = _strikePos + new Vector2(dirSign * 455f, -14f);

        SpawnCrimsonSmokeBurst(focalOrigin + new Vector2(0f, -20f), 18);

        var sp03 = LoadTex(Sp03RayFanPath);
        var beamTex = LoadTex(SlashStreakPath) ?? LoadTex(LightPillarPath);
        var lightTex = LoadTex(AccessLightPath);

        var burstHolder = new Node2D { GlobalPosition = focalOrigin, ZIndex = 25 };
        AddChild(burstHolder);

        if (sp03 != null)
        {
            // 1. Upper-Steep Fan: Fiery Scarlet-Crimson + Warm Coral-White Core (~27° from vertical)
            AddFanLayer(burstHolder, sp03, 0.46f * dirSign, new Vector2(1.55f, 2.30f), FieryCrimson, 0.50);
            AddFanLayer(burstHolder, sp03, 0.48f * dirSign, new Vector2(0.92f, 2.12f), new Color(1f, 0.88f, 0.80f, 1f), 0.24);

            // 1b. Bridge Coral-Magenta Fan (~38° from vertical, seamless gradient from red -> violet!)
            AddFanLayer(burstHolder, sp03, 0.66f * dirSign, new Vector2(1.75f, 2.45f), new Color(1.0f, 0.24f, 0.62f, 0.96f), 0.50);
            AddFanLayer(burstHolder, sp03, 0.67f * dirSign, new Vector2(1.02f, 2.28f), WhiteLavenderCore, 0.24);

            // 2. Center Main Fan: Vivid Neon Magenta-Violet + Blinding Pure White Core (~50° from vertical)
            AddFanLayer(burstHolder, sp03, 0.86f * dirSign, new Vector2(1.95f, 2.58f), NeonMagenta, 0.52);
            AddFanLayer(burstHolder, sp03, 0.88f * dirSign, new Vector2(1.18f, 2.40f), WhiteLavenderCore, 0.25);

            // 3. Lower-Forward Sweep Fan: Deep Electric Royal Purple + Bright Lavender Core (~66° from vertical)
            AddFanLayer(burstHolder, sp03, 1.14f * dirSign, new Vector2(1.62f, 2.42f), ElectricViolet, 0.52);
            AddFanLayer(burstHolder, sp03, 1.12f * dirSign, new Vector2(0.88f, 2.18f), new Color(0.96f, 0.72f, 1f, 0.96f), 0.23);

            // 4. Lingering Deep Blood-Crimson & Violet Afterglow Fan (step_46_shot_3.png!)
            AddFanLayer(burstHolder, sp03, 0.76f * dirSign, new Vector2(2.05f, 2.68f), DeepBloodCrimson, 0.64);
        }

        // Crisp individual radiating razor-beams across 7 angles (matching the 7 distinct rays in final_step_114.png!)
        if (beamTex != null)
        {
            float[] rayAnglesDeg = { -68f, -57f, -46f, -36f, -26f, -17f, -8f };
            float[] rayLengths = { 540f, 620f, 680f, 650f, 690f, 590f, 490f };
            Color[] rayColors =
            {
                FieryCrimson,
                new Color(1.0f, 0.34f, 0.22f, 0.98f),
                NeonMagenta,
                ElectricViolet,
                NeonMagenta,
                ElectricViolet,
                new Color(0.68f, 0.14f, 1.0f, 0.95f)
            };

            for (int i = 0; i < rayAnglesDeg.Length; i++)
            {
                float rad = Mathf.DegToRad(rayAnglesDeg[i]);
                if (dirSign < 0f) rad = Mathf.Pi - rad;

                float lenScale = rayLengths[i] / Mathf.Max(1f, beamTex.GetWidth());
                Vector2 rayDir = new(Mathf.Cos(rad), Mathf.Sin(rad));

                var outerRay = new Sprite2D
                {
                    Texture = beamTex,
                    Material = GetAddMaterial(),
                    Position = rayDir * (rayLengths[i] * 0.44f),
                    Rotation = rad,
                    Scale = new Vector2(lenScale * 0.72f, 0.82f),
                    Modulate = rayColors[i]
                };
                burstHolder.AddChild(outerRay);

                var innerRay = new Sprite2D
                {
                    Texture = beamTex,
                    Material = GetAddMaterial(),
                    Position = rayDir * (rayLengths[i] * 0.42f),
                    Rotation = rad,
                    Scale = new Vector2(lenScale * 0.66f, 0.36f),
                    Modulate = WhiteLavenderCore
                };
                burstHolder.AddChild(innerRay);

                var rTw = burstHolder.CreateTween().SetParallel();
                rTw.TweenProperty(outerRay, "scale", new Vector2(lenScale * 1.10f, 0.24f), 0.46)
                    .SetTrans(Tween.TransitionType.Quint).SetEase(Tween.EaseType.Out);
                rTw.TweenProperty(outerRay, "modulate:a", 0f, 0.48).SetEase(Tween.EaseType.In);

                rTw.TweenProperty(innerRay, "scale", new Vector2(lenScale * 1.06f, 0.06f), 0.24)
                    .SetTrans(Tween.TransitionType.Quint).SetEase(Tween.EaseType.Out);
                rTw.TweenProperty(innerRay, "modulate:a", 0f, 0.24).SetEase(Tween.EaseType.In);
            }
        }

        if (lightTex != null)
        {
            var originFlash = new Sprite2D
            {
                Texture = lightTex,
                Material = GetAddMaterial(),
                Scale = new Vector2(1.4f, 1.4f),
                Modulate = WhiteLavenderCore
            };
            burstHolder.AddChild(originFlash);
            var fTw = originFlash.CreateTween().SetParallel();
            fTw.TweenProperty(originFlash, "scale", new Vector2(4.2f, 3.2f), 0.26).SetEase(Tween.EaseType.Out);
            fTw.TweenProperty(originFlash, "modulate:a", 0f, 0.26).SetEase(Tween.EaseType.In);
        }

        var cleanupTw = burstHolder.CreateTween();
        cleanupTw.TweenInterval(0.68);
        cleanupTw.TweenCallback(Callable.From(() => burstHolder.QueueFreeSafely()));

        if (_orb != null)
        {
            foreach (var enemy in _targetEntities)
            {
                if (enemy != null && enemy.IsAlive)
                {
                    LilyVfx.SpawnGuardianUltimateVfx(_orb, enemy);
                }
            }
        }
    }

    private static void AddFanLayer(Node2D parent, Texture2D sp03Tex, float rotation, Vector2 targetScale, Color color, double duration)
    {
        var fan = new Sprite2D
        {
            Texture = sp03Tex,
            Material = GetAddMaterial(),
            Rotation = rotation,
            Scale = targetScale * 0.48f,
            Modulate = color,
            Offset = new Vector2(0f, -242f)
        };
        parent.AddChild(fan);

        var tw = fan.CreateTween().SetParallel();
        tw.TweenProperty(fan, "scale", targetScale, duration * 0.38)
            .SetTrans(Tween.TransitionType.Quint).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(fan, "modulate:a", 0f, duration).SetEase(Tween.EaseType.In);
    }

    private void BeginShadowReturn()
    {
        if (_footMiasma != null && IsInstanceValid(_footMiasma))
        {
            _footMiasma.Emitting = false;
        }
        if (_footGlow != null && IsInstanceValid(_footGlow))
        {
            var glowTw = _footGlow.CreateTween();
            glowTw.TweenProperty(_footGlow, "modulate:a", 0f, 0.22);
        }

        SpawnCrimsonSmokeBurst(_strikePos + new Vector2(-_flipSign * 490f, -55f), 14);

        if (_foregroundSpine != null && IsInstanceValid(_foregroundSpine))
        {
            var tw = _foregroundSpine.CreateTween().SetParallel();
            tw.TweenProperty(_foregroundSpine, "modulate", new Color(0.42f, 0.06f, 0.24f, 0f), 0.24)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tw.TweenProperty(_foregroundSpine, "global_position", _strikePos.Lerp(_originPos, 0.28f), 0.24)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        }

        RestoreFormationGuardian(immediate: false);
    }

    private void RestoreFormationGuardian(bool immediate)
    {
        if (_restoredFormation) return;
        _restoredFormation = true;
        if (_owner != null && _orb != null)
        {
            GuardianFormationManager.SetGuardianSequenceHidden(
                _owner,
                _orb,
                hidden: false,
                fadeSeconds: immediate ? 0.0 : 0.20);
        }
    }

    private void SpawnSparkFlash(Vector2 pos, float scale, Color tint)
    {
        var tex = LoadTex(Flash01Path) ?? LoadTex(AccessLightPath);
        if (tex == null) return;

        var spark = new Sprite2D
        {
            Texture = tex,
            Material = GetAddMaterial(),
            GlobalPosition = pos,
            Rotation = (float)GD.RandRange(-0.8, 0.8),
            Scale = new Vector2(0.45f * scale, 0.45f * scale),
            Modulate = tint,
            ZIndex = 26
        };
        AddChild(spark);

        var tw = spark.CreateTween().SetParallel();
        tw.TweenProperty(spark, "scale", new Vector2(1.55f * scale, 1.55f * scale), 0.16).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(spark, "modulate:a", 0f, 0.16).SetEase(Tween.EaseType.In);
        tw.Chain().TweenCallback(Callable.From(() => spark.QueueFreeSafely()));
    }

    private void SpawnCrimsonSmokeBurst(Vector2 pos, int count)
    {
        var miasmaTex = LoadTex(MiasmaPath);
        if (miasmaTex == null) return;

        var proc = new ParticleProcessMaterial
        {
            ParticleFlagDisableZ = true,
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 26f,
            Direction = new Vector3(0f, -1f, 0f),
            Spread = 120f,
            InitialVelocityMin = 45f,
            InitialVelocityMax = 115f,
            Gravity = new Vector3(0f, -30f, 0f),
            DampingMin = 40f,
            DampingMax = 80f,
            ScaleMin = 0.40f,
            ScaleMax = 0.78f,
            Color = DarkBlightSmoke
        };
        var burst = new GpuParticles2D
        {
            Texture = miasmaTex,
            Material = GetBlightMaterial(),
            ProcessMaterial = proc,
            Amount = count,
            Lifetime = 0.50,
            OneShot = true,
            Explosiveness = 0.92f,
            Emitting = true,
            GlobalPosition = pos,
            ZIndex = 15
        };
        AddChild(burst);
    }

    private static void NudgeTarget(NCreature node, Vector2 nudgeOffset)
    {
        var visuals = node.Visuals;
        if (visuals == null || !IsInstanceValid(visuals)) return;

        var tw = visuals.CreateTween();
        tw.TweenProperty(visuals, "position", nudgeOffset, 0.045)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(visuals, "position", Vector2.Zero, 0.085)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }

    private static Texture2D? LoadTex(string path)
    {
        return ResourceLoader.Exists(path)
            ? ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse)
            : null;
    }

    private static CanvasItemMaterial GetAddMaterial()
    {
        return _sharedAddMaterial ??= new CanvasItemMaterial
        {
            BlendMode = CanvasItemMaterial.BlendModeEnum.Add
        };
    }

    private static ShaderMaterial? GetBlightMaterial()
    {
        if (_sharedBlightMaterial != null) return _sharedBlightMaterial;
        if (!ResourceLoader.Exists(GrayParticleShaderPath)) return null;
        var shader = ResourceLoader.Load<Shader>(GrayParticleShaderPath);
        if (shader == null) return null;

        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("h_frames", 1);
        mat.SetShaderParameter("v_frames", 1);
        mat.SetShaderParameter("anim_loop", false);
        mat.SetShaderParameter("alpha_boost", 1.75f);
        _sharedBlightMaterial = mat;
        return mat;
    }

    private static void PlaySfxSafe(string eventPath)
    {
        try { SfxCmd.Play(eventPath); } catch { }
    }

    private static void ScreenShakeSafe(ShakeStrength strength, ShakeDuration duration)
    {
        try { NGame.Instance?.ScreenShake(strength, duration); } catch { }
    }
}
