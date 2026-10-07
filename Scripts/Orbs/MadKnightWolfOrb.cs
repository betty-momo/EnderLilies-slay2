using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Commands;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Vfx;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Orbs;

public class MadKnightWolfOrb : AbstractGuardianOrb
{
    private int _maxHpGain = 3;

    protected override string ChannelSfx => "event:/sfx/characters/defect/defect_dark_channel";
    protected override string EvokeSfx => "event:/sfx/actions/power/power_gain_2";

    public int MaxHpGain
    {
        get => _maxHpGain;
        set
        {
            AssertMutable();
            _maxHpGain = Math.Max(0, value);
        }
    }

    public override decimal PassiveVal => MaxHpGain;
    public override decimal EvokeVal
    {
        get
        {
            if (!IsMutable) return MadKnightWolfManager.DefaultStartingHp;
            return MadKnightWolfCmd.FindLivingWolf(Owner)?.CurrentHp ?? MadKnightWolfManager.GetStartingHp(Owner);
        }
    }

    public override Color DarkenedColor => new Color("3a1515");
    public override Color UltimateAccentColor => new Color(0.95f, 0.2f, 0.18f, 1f);
    public override string ModIconPath => "res://EnderLilies/images/orbs/mad_knight_wolf_orb.png";
    public override bool UsesLilyFormation => false;
    public override string? ModSpineDataPath => null;

    public override async Task AfterTurnStartOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await Passive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();

        var wolf = MadKnightWolfCmd.FindLivingWolf(Owner)
                   ?? await MadKnightWolfCmd.Summon(choiceContext, Owner, MadKnightWolfManager.GetStartingHp(Owner));

        if (MaxHpGain > 0)
        {
            await CreatureCmd.GainMaxHp(wolf, MaxHpGain);
            MadKnightWolfCmd.SyncVisuals(Owner, wolf);
        }

        var enemies = CombatState.GetOpponentsOf(Owner.Creature)
            .Where(e => e.IsHittable)
            .ToList();
        if (enemies.Count == 0) return;

        var picked = Owner.RunState.Rng.CombatTargets.NextItem(enemies);
        if (picked == null) return;

        TriggerWolfAnimation(wolf, "Attack");
        await CreatureCmd.Damage(choiceContext, picked, wolf.CurrentHp, ValueProp.Unpowered, wolf);
    }

    public override Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        var wolf = MadKnightWolfCmd.FindLivingWolf(Owner);
        ActivateEvoke(wolf != null ? new[] { wolf } : new[] { Owner.Creature });
        PlayEvokeSfx();
        LilyVfx.PlayGuardianUltimateSfx(this);
        if (wolf != null)
        {
            TriggerWolfAnimation(wolf, "Cast");
        }
        MadKnightWolfManager.SetStartingHp(Owner, wolf?.CurrentHp ?? MadKnightWolfManager.GetStartingHp(Owner));
        return Task.FromResult<IEnumerable<Creature>>(Array.Empty<Creature>());
    }

    private static void TriggerWolfAnimation(Creature wolf, string trigger)
    {
        var node = MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom.Instance?.GetCreatureNode(wolf);
        node?.SetAnimationTrigger(trigger);
    }
}
