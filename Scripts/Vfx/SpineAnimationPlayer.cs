using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Helpers;

namespace EnderLilies.Scripts.Vfx;

// Owns playback for dynamically created sprites, independently of Lily's native CreatureAnimator.
public partial class SpineAnimationPlayer : Node
{
    private sealed record Playback(string Animation, bool Loop, string? Idle, float TimeScale,
        float Offset, float IdleTimeScale, bool AllowShortName);

    private MegaSprite _sprite = null!;
    private MegaAnimationState? _state;
    private MegaSkeleton? _skeleton;
    private MegaSkeletonDataResource? _data;
    private MegaSkin? _combinedSkin;
    private readonly Dictionary<(string Animation, bool AllowShortName), string?> _animationResolution = new();
    private string _source = "";
    private string[]? _skins;
    private Playback? _requested;
    private string? _playing;
    private bool _waitingForCompletion;
    private bool _settingAnimation;
    private Callable _started;
    private Callable _completed;
    private Callable _interrupted;

    public event Action<string>? AnimationStarted;
    public event Action? SpineReady;
    public event Action? Completed;
    public event Action? Cancelled;
    public bool IsReady => _state != null;
    public float? CurrentAnimationDuration => _state?.GetCurrentAnimationDuration();

    public static SpineAnimationPlayer Attach(Node2D sprite, string source, string[]? skins = null, string? singleSkin = null)
    {
        var player = new SpineAnimationPlayer
        {
            Name = "SpinePlayback",
            _sprite = new MegaSprite(sprite),
            _source = source,
            _skins = skins ?? (string.IsNullOrEmpty(singleSkin) ? null : new[] { singleSkin })
        };
        sprite.AddChild(player);
        return player;
    }

    public static SpineAnimationPlayer Get(Node2D sprite) => sprite.GetNode<SpineAnimationPlayer>("SpinePlayback");

    public override void _Ready()
    {
        _started = Callable.From<GodotObject, GodotObject, GodotObject>((_, _, entry) =>
        {
            AnimationStarted?.Invoke(GetAnimationName(entry));
        });
        _completed = Callable.From<GodotObject, GodotObject, GodotObject>((_, _, entry) =>
        {
            if (!MatchesPlayback(entry)) return;
            _waitingForCompletion = false;
            Completed?.Invoke();
        });
        _interrupted = Callable.From<GodotObject, GodotObject, GodotObject>((_, _, entry) =>
        {
            if (_settingAnimation || !MatchesPlayback(entry)) return;
            _waitingForCompletion = false;
            Cancelled?.Invoke();
        });
        _sprite.ConnectAnimationStarted(_started);
        _sprite.ConnectAnimationCompleted(_completed);
        _sprite.ConnectAnimationInterrupted(_interrupted);

        this.RunWhenSpineReady(_sprite, state =>
        {
            if (!IsInsideTree() || IsQueuedForDeletion() || _sprite.BoundObject is Node { } node && node.IsQueuedForDeletion()) return;
            _state = state;
            _skeleton = _sprite.GetSkeleton();
            _data = _skeleton?.GetData();
            ApplySkins();
            ApplyRequestedAnimation();
            SpineReady?.Invoke();
        });
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(_sprite.BoundObject))
        {
            _sprite.DisconnectAnimationStarted(_started);
            _sprite.DisconnectAnimationCompleted(_completed);
            _sprite.DisconnectAnimationInterrupted(_interrupted);
        }
        _waitingForCompletion = false;
        _requested = null;
        // The sprite owns its state/skeleton; their Godot wrappers may also be held by other observers.
        _state = null;
        _skeleton = null;
        _data = null;
        _combinedSkin = null;
        _animationResolution.Clear();
        AnimationStarted = null;
        SpineReady = null;
        Completed = null;
        Cancelled = null;
    }

    public void Play(string animation, bool loop = false, string? idle = null, float timeScale = 1f,
        float offset = 0f, float idleTimeScale = 1f, bool allowShortName = false)
    {
        // Keep the latest command while the skeleton loads; a deferred idle must not overwrite an attack.
        _requested = new Playback(animation, loop, idle, timeScale, offset, idleTimeScale, allowShortName);
        ApplyRequestedAnimation();
    }

    private void ApplyRequestedAnimation()
    {
        if (_state == null || _requested == null || IsQueuedForDeletion()) return;
        var request = _requested;
        try
        {
            string? animation = ResolveAnimation(request.Animation, request.AllowShortName);
            if (animation == null)
            {
                GD.PrintErr($"[EnderLilies] {_source}: animation not found: {request.Animation}");
                _waitingForCompletion = false;
                Cancelled?.Invoke();
                return;
            }

            _playing = animation;
            _waitingForCompletion = !request.Loop;
            _settingAnimation = true;
            try
            {
                _state.SetAnimation(animation, request.Loop);
                using var entry = _state.GetCurrent(0);
                entry?.SetTimeScale(request.TimeScale);
                if (request.Offset != 0f && entry != null)
                {
                    float duration = entry.GetAnimationDuration();
                    if (duration > 0f) entry.SetTrackTime(request.Offset % duration);
                }
                if (request.Idle != null && ResolveAnimation(request.Idle, true) is { } idle)
                {
                    using var queued = _state.AddAnimationTracked(idle);
                    queued.SetTimeScale(request.IdleTimeScale);
                }
            }
            finally
            {
                _settingAnimation = false;
            }
        }
        catch (Exception exception)
        {
            _waitingForCompletion = false;
            GD.PrintErr($"[EnderLilies] {_source}: playback failed: {exception.Message}");
            Cancelled?.Invoke();
        }
    }

    private bool MatchesPlayback(GodotObject entry)
        => _waitingForCompletion
            && string.Equals(GetAnimationName(entry), _playing, StringComparison.Ordinal);

    private static string GetAnimationName(GodotObject entry)
    {
        using Variant native = entry.Call("get_animation");
        if (native.VariantType != Variant.Type.Object || native.AsGodotObject() == null) return string.Empty;
        using var animation = new MegaAnimation(native);
        return animation.GetName();
    }

    private string? ResolveAnimation(string animation, bool allowShortName)
    {
        var key = (animation, allowShortName);
        if (_animationResolution.TryGetValue(key, out var cached)) return cached;
        if (_data == null) return null;

        string? resolved = null;
        if (_data.HasAnimation(animation)) resolved = animation;
        int slash = animation.LastIndexOf('/');
        if (resolved == null && allowShortName && slash >= 0 && _data.HasAnimation(animation[(slash + 1)..]))
            resolved = animation[(slash + 1)..];

        _animationResolution[key] = resolved;
        return resolved;
    }

    private void ApplySkins()
    {
        if (_skins is not { Length: > 0 }) return;
        try
        {
            if (_skeleton == null || _data == null) return;
            // SpineSkeleton keeps using this skin after SetSkin returns. Keep the wrapper alive with
            // the player instead of letting it reach the finalizer while the sprite is still in use.
            _combinedSkin = _sprite.NewSkin($"combined-{_source}");
            int applied = 0;
            foreach (string name in _skins)
            {
                if (string.IsNullOrEmpty(name)) continue;
                using var skin = _data.FindSkin(name);
                if (skin == null)
                {
                    GD.PrintErr($"[EnderLilies] {_source}: skin not found: {name}");
                    continue;
                }
                // Later skins intentionally override attachments from earlier skins.
                _combinedSkin.AddSkin(skin);
                applied++;
            }
            if (applied > 0) _skeleton.SetSkin(_combinedSkin);
            else
            {
                using var fallback = _data.FindSkin("default");
                if (fallback == null) return;
                _skeleton.SetSkin(fallback);
            }
            _skeleton.SetSlotsToSetupPose();
        }
        catch (Exception exception)
        {
            GD.PrintErr($"[EnderLilies] {_source}: skin setup failed: {exception.Message}");
        }
    }
}
