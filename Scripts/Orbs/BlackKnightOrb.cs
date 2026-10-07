using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using EnderLilies.Scripts.Vfx;

namespace EnderLilies.Scripts.Orbs;

/// <summary>
/// Black Knight guardian orb.
/// Passive: grants Vigor to Lily.
/// Evoke: damages all hittable enemies.
/// </summary>
public class BlackKnightOrb : AbstractGuardianOrb
{
    private static readonly string[] OwnerAttackSpineAnims =
    {
        "s5000_Unknown/attack_A",
        "s5000_Unknown/attack_B",
        "s5000_Unknown/attack_C",
        "s5000_Unknown/attack_D",
        "s5000_Unknown/attack_E"
    };

    private int _passiveAmount = 2;
    private int _evokeAmount = 18;
    private int _ownerAttackAnimIndex;

    protected override string ChannelSfx => "event:/sfx/characters/defect/defect_dark_channel";
    protected override string EvokeSfx => "event:/sfx/actions/damage/damage_impact_heavy";

    public int PassiveAmount
    {
        get => _passiveAmount;
        set
        {
            AssertMutable();
            _passiveAmount = value;
        }
    }

    public int EvokeAmount
    {
        get => _evokeAmount;
        set
        {
            AssertMutable();
            _evokeAmount = value;
        }
    }

    public override decimal PassiveVal => ModifyOrbValue(_passiveAmount);
    public override decimal EvokeVal => ModifyOrbValue(_evokeAmount);

    public override Color DarkenedColor => new Color("4a0e0e");
    public override Color UltimateAccentColor => new Color(1f, 0.25f, 0.25f, 1f);

    public override string ModIconPath => "res://EnderLilies/images/orbs/black_knight_orb.png";
    public override string? ModSpriteScenePath => "res://EnderLilies/scenes/orbs/black_knight_orb_visuals.tscn";
    public override string? ModSpineDataPath => "res://EnderLilies/spine/guardians/blackknight_spine_data.tres";
    public override string DefaultSpineAnim => "s5000_Unknown/idle";
    public override string? AttackSpineAnim => "s5000_Unknown/attack_SP_Lv3";

    public string? PickOwnerAnimation(BlackKnightOwnerAnimationTrigger trigger)
    {
        return trigger switch
        {
            BlackKnightOwnerAnimationTrigger.Attack => PickNextOwnerAttackAnimation(),
            BlackKnightOwnerAnimationTrigger.Defend => "s5000_Unknown/event/deny",
            BlackKnightOwnerAnimationTrigger.Hit => "s5000_Unknown/event/idle_event_A",
            BlackKnightOwnerAnimationTrigger.Death => "s5000_Unknown/rest",
            _ => null
        };
    }

    private string PickNextOwnerAttackAnimation()
    {
        var anim = OwnerAttackSpineAnims[_ownerAttackAnimIndex % OwnerAttackSpineAnims.Length];
        _ownerAttackAnimIndex++;
        return anim;
    }

    public override string? UltimateVfxScenePath => "res://EnderLilies/scenes/vfx/guardians/black_knight_ultimate_vfx.tscn";
    public override Vector2 UltimateVfxOffset => new(0f, -25f);

    public override float SpineScale => 0.42f;

    // Ender Lilies black knight is a combined skin: body plus shared cloak/common layer.
    public override string[]? ModSpineSkins => new[] { "s5000_Unknown", "_common" };

    public override async Task AfterTurnStartOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await Passive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();
        int amount = (int)PassiveVal;
        if (amount <= 0) return;
        await PowerCmd.Apply<VigorPower>(Owner.Creature, amount, Owner.Creature, null);
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        var enemies = CombatState.GetOpponentsOf(Owner.Creature)
            .Where(e => e.IsHittable)
            .ToList();
        if (enemies.Count == 0) return Array.Empty<Creature>();

        ActivateEvoke(enemies.ToArray());
        PlayEvokeSfx();
        LilyVfx.PlayGuardianUltimateSfx(this);
        GuardianFormationManager.PlayAttackAnimation(Owner, this);
        foreach (var enemy in enemies)
        {
            LilyVfx.SpawnGuardianUltimateVfx(this, enemy);
        }
        await CreatureCmd.Damage(playerChoiceContext, enemies, EvokeVal, ValueProp.Unpowered, Owner.Creature);
        return enemies;
    }
}
