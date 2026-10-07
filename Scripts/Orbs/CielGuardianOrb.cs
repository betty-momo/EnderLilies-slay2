using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Vfx;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Orbs;

public class CielGuardianOrb : AbstractGuardianOrb
{
    private int _passiveAmount = 2;
    private int _evokeAmount = 8;

    protected override string ChannelSfx => "event:/sfx/characters/defect/defect_frost_channel";
    protected override string EvokeSfx => "event:/sfx/actions/damage/damage_impact_small";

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

    public override Color DarkenedColor => new Color("0e3a4a");

    public override string ModIconPath => "res://EnderLilies/images/orbs/ciel_guardian_orb.png";
    public override string? ModSpineDataPath => "res://EnderLilies/spine/guardians/ciel_s5020_spine_data.tres";
    public override string[]? ModSpineSkins => new[] { "s5020_Old_Sister" };
    public override string DefaultSpineAnim => "s5020_Old_Sister/idle";

    public override string? UltimateSpineDataPath => "res://EnderLilies/spine/guardians/ciel_s5021_spine_data.tres";
    public override string? UltimateSpineAnim => "s5021_Old_Sister/attack_SP_Lv3";
    public override string[]? UltimateSpineSkins => new[] { "s5021_Old_Sister" };
    public override bool HideFormationSpineDuringUltimate => true;

    public override string? UltimateVfxScenePath => "res://EnderLilies/scenes/vfx/guardians/ciel_ultimate_vfx.tscn";
    public override Vector2 UltimateVfxOffset => new(0f, -35f);

    public override async Task AfterTurnStartOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await Passive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();
        int amount = (int)PassiveVal;
        if (amount <= 0) return;
        await PowerCmd.Apply<PlatingPower>(Owner.Creature, amount, Owner.Creature, null);
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        var enemies = CombatState.GetOpponentsOf(Owner.Creature)
            .Where(e => e.IsHittable)
            .ToList();
        if (enemies.Count == 0) return Array.Empty<Creature>();

        return await EvokeUltimate(playerChoiceContext, PickRandomTargetIds(enemies, 3));
    }

    public override IReadOnlyList<uint> CreateUltimateTargetIds()
    {
        return Array.Empty<uint>();
    }

    public override async Task<IEnumerable<Creature>> EvokeUltimate(
        PlayerChoiceContext playerChoiceContext,
        IReadOnlyList<uint> targetIds)
    {
        var targets = targetIds.Count > 0
            ? ResolveTargets(targetIds)
            : PickRandomTargets(3);
        if (targets.Count == 0) return Array.Empty<Creature>();

        ActivateEvoke(targets.ToArray());
        PlayEvokeSfx();
        LilyVfx.PlayGuardianUltimateSfx(this);
        GuardianFormationManager.PlayUltimateAnimation(Owner, this);

        var hitList = new List<Creature>();
        foreach (var target in targets)
        {
            if (target == null || !target.IsAlive) continue;

            LilyVfx.SpawnGuardianUltimateVfx(this, target);
            await CreatureCmd.Damage(
                playerChoiceContext,
                new[] { target },
                EvokeVal,
                ValueProp.Unpowered,
                Owner.Creature);
            hitList.Add(target);
        }
        return hitList;
    }

    private IReadOnlyList<uint> PickRandomTargetIds(IReadOnlyList<Creature> enemies, int count)
    {
        var ids = new List<uint>(count);
        for (int i = 0; i < count; i++)
        {
            if (enemies.Count == 0) break;
            var target = Owner.RunState.Rng.CombatTargets.NextItem(enemies);
            if (target?.CombatId is uint id) ids.Add(id);
        }
        return ids;
    }

    private List<Creature> PickRandomTargets(int count)
    {
        var enemies = CombatState.GetOpponentsOf(Owner.Creature)
            .Where(e => e.IsHittable)
            .ToList();
        var targets = new List<Creature>(count);

        for (int i = 0; i < count; i++)
        {
            if (enemies.Count == 0) break;
            var target = Owner.RunState.Rng.CombatTargets.NextItem(enemies);
            if (target != null) targets.Add(target);
        }

        return targets;
    }

    private List<Creature> ResolveTargets(IReadOnlyList<uint> targetIds)
    {
        var targets = new List<Creature>(targetIds.Count);
        var combatState = Owner.Creature.CombatState;
        if (combatState == null) return targets;
        foreach (uint id in targetIds)
        {
            var target = combatState.GetCreature(id);
            if (target is { IsHittable: true })
            {
                targets.Add(target);
            }
        }
        return targets;
    }
}
