using System;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using EnderLilies.Scripts.Powers;

namespace EnderLilies.Scripts.Vfx;

/// <summary>
/// Manages both progressive in-combat Filth corruption visuals (pallor, organic veins,
/// rising dark crimson miasma) and the 4-beat petrification -> white-fissure -> ash-dissolve
/// death sequence on NCreature.
/// </summary>
public partial class FilthExecutionOverlay : Node2D
{
    private const string OverlayShaderPath = "res://EnderLilies/shaders/filth_execution_overlay.gdshader";
    private const string ParticleShaderPath = "res://EnderLilies/shaders/grayscale_alpha_particle.gdshader";
    private const string VeinTexturePath = "res://EnderLilies/images/vfx/filth/Hibi100_A.png";
    private const string CrackTexturePath = "res://EnderLilies/images/vfx/filth/Hibi02_A.png";
    private const string CrackEmiTexturePath = "res://EnderLilies/images/vfx/filth/Hibi02_Emi.png";
    private const string DissolveTexturePath = "res://EnderLilies/images/vfx/filth/Dissolve03.png";
    private const string MiasmaTexturePath = "res://EnderLilies/images/vfx/filth/Mowa11_G.png";

    private static Shader? _cachedOverlayShader;
    private static Shader? _cachedParticleShader;
    private static Texture2D? _cachedVeins;
    private static Texture2D? _cachedCracks;
    private static Texture2D? _cachedCrackEmi;
    private static Texture2D? _cachedDissolve;
    private static Texture2D? _cachedMiasma;

    private NCreature? _creature;
    private Node2D? _body;
    private MegaSprite? _spine;
    private Material? _originalMaterial;
    private bool _originalUseParentMaterial;
    private ShaderMaterial? _material;
    private GpuParticles2D? _miasmaParticles;

    private float _targetCorruption;
    private float _currentCorruption;
    private float _pulseTime;
    private bool _isExecutingDeath;
    private bool _materialApplied;

    public static void SyncCreature(Creature? creature)
    {
        if (creature == null || creature.Player?.Character is LilyCharacter) return;

        var room = NCombatRoom.Instance;
        var creatureNode = room?.GetCreatureNode(creature);
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode)) return;

        int filth = creature.GetPower<FilthPower>()?.Amount ?? 0;
        var existing = creatureNode.GetNodeOrNull<FilthExecutionOverlay>(nameof(FilthExecutionOverlay));

        if (filth <= 0 || creature.IsDead)
        {
            if (existing != null && !existing._isExecutingDeath)
            {
                existing.SetTargetCorruption(0f);
            }
            return;
        }

        if (existing == null)
        {
            existing = CreateAndAttach(creatureNode);
        }

        if (existing != null && !existing._isExecutingDeath)
        {
            float hp = Math.Max(creature.CurrentHp, 1);
            float ratio = Mathf.Clamp(filth / hp, 0.08f, 1.0f);
            existing.SetTargetCorruption(ratio);
        }
    }

    public static FilthExecutionOverlay? GetOrAttachForDeath(NCreature creatureNode)
    {
        if (!GodotObject.IsInstanceValid(creatureNode)) return null;
        var existing = creatureNode.GetNodeOrNull<FilthExecutionOverlay>(nameof(FilthExecutionOverlay));
        if (existing == null)
        {
            existing = CreateAndAttach(creatureNode);
        }
        return existing;
    }

    private static FilthExecutionOverlay? CreateAndAttach(NCreature creatureNode)
    {
        if (!EnsureResourcesLoaded()) return null;

        var body = creatureNode.Visuals?.GetCurrentBody();
        if (body == null || !GodotObject.IsInstanceValid(body)) return null;

        var overlay = new FilthExecutionOverlay { Name = nameof(FilthExecutionOverlay) };
        creatureNode.AddChildSafely(overlay);
        overlay.BindToCreature(creatureNode, body);
        return overlay;
    }

    private static bool EnsureResourcesLoaded()
    {
        _cachedOverlayShader ??= LoadIfExists<Shader>(OverlayShaderPath);
        _cachedParticleShader ??= LoadIfExists<Shader>(ParticleShaderPath);
        _cachedVeins ??= LoadIfExists<Texture2D>(VeinTexturePath);
        _cachedCracks ??= LoadIfExists<Texture2D>(CrackTexturePath);
        _cachedCrackEmi ??= LoadIfExists<Texture2D>(CrackEmiTexturePath);
        _cachedDissolve ??= LoadIfExists<Texture2D>(DissolveTexturePath);
        _cachedMiasma ??= LoadIfExists<Texture2D>(MiasmaTexturePath);

        return _cachedOverlayShader != null
            && _cachedVeins != null
            && _cachedCracks != null
            && _cachedCrackEmi != null
            && _cachedDissolve != null;
    }

    private static T? LoadIfExists<T>(string path) where T : Resource
    {
        return ResourceLoader.Exists(path) ? ResourceLoader.Load<T>(path, null, ResourceLoader.CacheMode.Reuse) : null;
    }

    private void BindToCreature(NCreature creatureNode, Node2D body)
    {
        _creature = creatureNode;
        _body = body;
        _spine = body == creatureNode.Visuals.Body ? creatureNode.Visuals.SpineBody : null;

        _material = new ShaderMaterial { Shader = _cachedOverlayShader };
        _material.SetShaderParameter("vein_texture", _cachedVeins!);
        _material.SetShaderParameter("crack_texture", _cachedCracks!);
        _material.SetShaderParameter("crack_emi_texture", _cachedCrackEmi!);
        _material.SetShaderParameter("dissolve_texture", _cachedDissolve!);
        UpdateBoundsUniforms();

        ApplyMaterialToBody();
        SetupMiasmaParticles();
    }

    private void ApplyMaterialToBody()
    {
        if (_body == null || !GodotObject.IsInstanceValid(_body) || _material == null) return;
        if (_materialApplied) return;

        _originalMaterial = _spine != null ? _spine.GetNormalMaterial() : _body.Material;
        _originalUseParentMaterial = _body.UseParentMaterial;

        if (_spine != null)
        {
            _spine.SetNormalMaterial(_material);
        }
        else
        {
            _body.UseParentMaterial = false;
            _body.Material = _material;
        }
        _materialApplied = true;
    }

    private void RestoreOriginalMaterial()
    {
        if (!_materialApplied || _body == null || !GodotObject.IsInstanceValid(_body)) return;

        if (_spine != null)
        {
            if (_spine.GetNormalMaterial() == _material)
            {
                _spine.SetNormalMaterial(_originalMaterial!);
            }
        }
        else if (_body.Material == _material)
        {
            _body.Material = _originalMaterial;
            _body.UseParentMaterial = _originalUseParentMaterial;
        }
        _materialApplied = false;
    }

    private void SetupMiasmaParticles()
    {
        if (_cachedParticleShader == null || _cachedMiasma == null || _creature == null) return;

        var mat = new ShaderMaterial { Shader = _cachedParticleShader };
        mat.SetShaderParameter("h_frames", 1);
        mat.SetShaderParameter("v_frames", 1);
        mat.SetShaderParameter("alpha_boost", 1.15f);

        var grad = new Gradient
        {
            Offsets = [0f, 0.25f, 0.72f, 1f],
            Colors =
            [
                new Color(0.24f, 0.015f, 0.035f, 0f),
                new Color(0.32f, 0.02f, 0.05f, 0.62f),
                new Color(0.16f, 0.01f, 0.025f, 0.38f),
                new Color(0.08f, 0.005f, 0.01f, 0f)
            ]
        };
        var gradTex = new GradientTexture1D { Gradient = grad };

        var scaleCurve = new Curve();
        scaleCurve.AddPoint(new Vector2(0f, 0.45f));
        scaleCurve.AddPoint(new Vector2(0.5f, 0.85f));
        scaleCurve.AddPoint(new Vector2(1f, 1.25f));
        var scaleTex = new CurveTexture { Curve = scaleCurve };

        var bounds = _creature.Hitbox?.Size ?? new Vector2(180f, 220f);
        var proc = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(Mathf.Max(bounds.X * 0.32f, 28f), Mathf.Max(bounds.Y * 0.28f, 32f), 1f),
            Direction = new Vector3(0f, -1f, 0f),
            Spread = 22f,
            InitialVelocityMin = 18f,
            InitialVelocityMax = 42f,
            Gravity = new Vector3(0f, -14f, 0f),
            AngularVelocityMin = -28f,
            AngularVelocityMax = 28f,
            ScaleMin = 0.28f,
            ScaleMax = 0.56f,
            ScaleCurve = scaleTex,
            ColorRamp = gradTex
        };

        _miasmaParticles = new GpuParticles2D
        {
            Name = "FilthMiasma",
            Amount = 14,
            Lifetime = 1.65,
            Preprocess = 0.3,
            Emitting = false,
            Texture = _cachedMiasma,
            Material = mat,
            ProcessMaterial = proc,
            ZIndex = 2
        };

        AddChild(_miasmaParticles);
        UpdateMiasmaPosition();
    }

    private void SetTargetCorruption(float target)
    {
        _targetCorruption = Mathf.Clamp(target, 0f, 1f);
        if (_targetCorruption > 0.01f && !_materialApplied)
        {
            ApplyMaterialToBody();
        }
    }

    public override void _Process(double delta)
    {
        if (_creature == null || !GodotObject.IsInstanceValid(_creature) || _material == null) return;

        UpdateBoundsUniforms();
        UpdateMiasmaPosition();

        if (_isExecutingDeath) return;

        // Re-ensure material if liquid overlay temporarily replaced and restored null/old material.
        if (_targetCorruption > 0.01f && _spine != null && _spine.GetNormalMaterial() != _material)
        {
            var currentMat = _spine.GetNormalMaterial();
            if (currentMat == null || currentMat == _originalMaterial)
            {
                _spine.SetNormalMaterial(_material);
            }
        }

        float dt = (float)delta;
        _currentCorruption = Mathf.MoveToward(_currentCorruption, _targetCorruption, dt * 1.85f);
        _material.SetShaderParameter("corruption", _currentCorruption);

        if (_currentCorruption >= 0.65f)
        {
            _pulseTime += dt * 3.2f;
            float pulse = (Mathf.Sin(_pulseTime) * 0.5f + 0.5f) * Mathf.InverseLerp(0.65f, 1.0f, _currentCorruption);
            _material.SetShaderParameter("fissure_light", pulse * 0.34f);
        }
        else
        {
            _material.SetShaderParameter("fissure_light", 0f);
        }

        if (_miasmaParticles != null)
        {
            bool shouldEmit = _currentCorruption >= 0.12f;
            if (_miasmaParticles.Emitting != shouldEmit)
            {
                _miasmaParticles.Emitting = shouldEmit;
            }
            _miasmaParticles.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_currentCorruption * 1.05f, 0f, 0.92f));
        }

        if (_targetCorruption <= 0.001f && _currentCorruption <= 0.001f)
        {
            RestoreOriginalMaterial();
            this.QueueFreeSafely();
        }
    }

    public Tween? BeginPetrifyAndAshDissolve(out double totalDurationSeconds)
    {
        totalDurationSeconds = 1.62;
        if (_body == null || !GodotObject.IsInstanceValid(_body) || _material == null) return null;

        _isExecutingDeath = true;
        if (_miasmaParticles != null)
        {
            _miasmaParticles.Emitting = false;
        }

        // Force our material onto the body immediately for the stone-to-ash death sequence.
        if (_spine != null)
        {
            _spine.SetNormalMaterial(_material);
        }
        else
        {
            _body.UseParentMaterial = false;
            _body.Material = _material;
        }
        _materialApplied = true;

        UpdateBoundsUniforms();
        float startCorruption = Mathf.Max(_currentCorruption, 0.65f);
        _material.SetShaderParameter("corruption", startCorruption);
        _material.SetShaderParameter("petrify", 0f);
        _material.SetShaderParameter("fissure_light", 0.22f);
        _material.SetShaderParameter("purification", 0f);
        _material.SetShaderParameter("dissolve", 0f);

        var tween = CreateTween().SetParallel(true);

        // Beat 1 (0.00s - 0.36s): Rapidly drain color into pale weathered stone & ignite white light in fissures.
        tween.TweenMethod(Callable.From<float>(v => _material?.SetShaderParameter("petrify", v)), 0f, 1f, 0.28)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenMethod(Callable.From<float>(v => _material?.SetShaderParameter("fissure_light", v)), 0.22f, 1.55f, 0.38)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);

        // Beat 2 (0.36s - 0.58s): Holy white radiance washes across the petrified statue.
        tween.TweenMethod(Callable.From<float>(v => _material?.SetShaderParameter("purification", v)), 0f, 0.58f, 0.22)
            .SetDelay(0.36).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);

        // Beat 3 (0.50s - 1.48s): Top-to-bottom sand & ash crumble dissolve with glowing white rim.
        tween.TweenMethod(Callable.From<float>(v => _material?.SetShaderParameter("dissolve", v)), 0f, 1f, 0.96)
            .SetDelay(0.50).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);

        return tween;
    }

    private void UpdateBoundsUniforms()
    {
        if (_creature == null || _material == null) return;
        try
        {
            var rect = _creature.Hitbox.GetGlobalRect();
            if (rect.Size.X > 4f && rect.Size.Y > 4f)
            {
                _material.SetShaderParameter("pattern_origin", rect.Position);
                _material.SetShaderParameter("pattern_size", rect.Size);
            }
        }
        catch
        {
        }
    }

    private void UpdateMiasmaPosition()
    {
        if (_creature == null || _miasmaParticles == null) return;
        try
        {
            _miasmaParticles.GlobalPosition = _creature.VfxSpawnPosition;
        }
        catch
        {
            _miasmaParticles.Position = Vector2.Zero;
        }
    }

    public override void _ExitTree()
    {
        if (!_isExecutingDeath)
        {
            RestoreOriginalMaterial();
        }
    }
}
