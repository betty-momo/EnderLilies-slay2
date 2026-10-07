using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Vfx;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Orbs;

public class GerrodOrb : AbstractGuardianOrb
{
    private int _vulnerableAmount = 1;
    private int _evokeDamage = 8;

    protected override string ChannelSfx => "event:/sfx/characters/defect/defect_dark_channel";
    protected override string EvokeSfx => "event:/sfx/actions/damage/damage_impact_heavy";

    public int VulnerableAmount
    {
        get => _vulnerableAmount;
        set
        {
            AssertMutable();
            _vulnerableAmount = value;
        }
    }

    public int EvokeDamage
    {
        get => _evokeDamage;
        set
        {
            AssertMutable();
            _evokeDamage = value;
        }
    }

    public override decimal PassiveVal => _vulnerableAmount;
    public override decimal EvokeVal => ModifyOrbValue(_evokeDamage);

    public override Color DarkenedColor => new Color("2f251c");
    public override Color UltimateAccentColor => new Color(0.8f, 0.55f, 0.25f, 1f);
    public override string ModIconPath => "res://EnderLilies/images/orbs/black_knight_orb.png";
    public override string? ModSpineDataPath => "res://EnderLilies/spine/guardians/gerrod_spine_data.tres";
    public override string[]? ModSpineSkins => new[] { "_common", "s5050_Giant" };
    public override string DefaultSpineAnim => "s5050_Giant/idle";
    public override string? AttackSpineAnim => "s5050_Giant/attack_SP_Lv3";
    public override float SpineScale => 0.42f;
    public override Vector2 FormationOffset => new(-12f, -8f);

    public override async Task AfterTurnStartOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await Passive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();
        int vulnerable = (int)PassiveVal;
        if (vulnerable <= 0) return;

        var enemies = CombatState.GetOpponentsOf(Owner.Creature)
            .Where(e => e.IsHittable)
            .ToList();
        if (enemies.Count == 0) return;

        var picked = Owner.RunState.Rng.CombatTargets.NextItem(enemies);
        if (picked == null) return;

        await PowerCmd.Apply<VulnerablePower>(picked, vulnerable, Owner.Creature, null);
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        await PowerCmd.Apply<SoarPower>(playerChoiceContext, Owner.Creature, 1m, Owner.Creature, null);
        await PowerCmd.Apply<GerrodSoarTimerPower>(playerChoiceContext, Owner.Creature, 1m, Owner.Creature, null);

        var enemies = CombatState.GetOpponentsOf(Owner.Creature)
            .Where(e => e.IsHittable)
            .ToList();

        ActivateEvoke(enemies.Count > 0 ? enemies.ToArray() : new[] { Owner.Creature });
        PlayEvokeSfx();
        GuardianFormationManager.PlayAttackAnimation(Owner, this);

        if (enemies.Count == 0) return Array.Empty<Creature>();

        await CreatureCmd.Damage(playerChoiceContext, enemies, EvokeVal, ValueProp.Unpowered, Owner.Creature);

        int vulnerable = _vulnerableAmount;
        if (vulnerable > 0)
        {
            await PowerCmd.Apply<VulnerablePower>(playerChoiceContext, enemies, vulnerable, Owner.Creature, null);
        }

        return enemies;
    }
}
