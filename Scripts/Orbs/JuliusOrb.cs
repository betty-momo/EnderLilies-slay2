using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Vfx;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Orbs;

public class JuliusOrb : AbstractGuardianOrb
{
    private static readonly string[] AttackAnimations =
    {
        "s5030_Leader/attack_D",
        "s5030_Leader/attack_E",
        "s5030_Leader/dash_attack"
    };

    private int _evokeDamage = 20;
    private int _pendingPassiveTriggers;

    protected override string ChannelSfx => "event:/sfx/characters/defect/defect_dark_channel";
    protected override string EvokeSfx => "event:/sfx/actions/damage/damage_impact_heavy";

    public int EvokeDamage
    {
        get => _evokeDamage;
        set
        {
            AssertMutable();
            _evokeDamage = Math.Max(0, value);
        }
    }

    [SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
    public int PendingPassiveTriggers
    {
        get => _pendingPassiveTriggers;
        private set
        {
            AssertMutable();
            _pendingPassiveTriggers = Math.Max(0, value);
        }
    }

    public override decimal PassiveVal => 1m;
    public override decimal EvokeVal => ModifyOrbValue(_evokeDamage);

    public override Color DarkenedColor => new("342b26");
    public override Color UltimateAccentColor => new(0.75f, 0.2f, 0.15f, 1f);
    public override string ModIconPath => "res://EnderLilies/images/orbs/black_knight_orb.png";
    public override string? ModSpineDataPath => "res://EnderLilies/spine/guardians/s5030_Leader_spine_data.tres";
    public override string[]? ModSpineSkins => new[] { "s5030_Leader", "Blade_B", "Blade_A" };
    public override string DefaultSpineAnim => "s5030_Leader/rest";
    public override string? AttackSpineAnim => AttackAnimations[0];
    public override float SpineScale => 0.42f;
    public override float IdleSpineFacingMultiplier => -1f;
    public override Vector2 FormationOffset => new(-8f, -4f);

    public override string? PickAttackSpineAnim()
    {
        return AttackAnimations[Random.Shared.Next(AttackAnimations.Length)];
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Type != CardType.Attack || cardPlay.Card.Owner != Owner)
        {
            return Task.CompletedTask;
        }

        bool attackAlreadyPlayed = CombatManager.Instance.History.CardPlaysStarted.Any(entry =>
            entry.CardPlay.Card.Type == CardType.Attack
            && entry.CardPlay.Card.Owner == Owner
            && entry.HappenedThisTurn(CombatState));
        if (attackAlreadyPlayed)
        {
            if (PendingPassiveTriggers <= 0)
            {
                return Task.CompletedTask;
            }

            PendingPassiveTriggers--;
        }

        JuliusAoeManager.Mark(cardPlay);
        if (!attackAlreadyPlayed)
        {
            ActivatePassive();
        }
        return Task.CompletedTask;
    }

    public override Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        PendingPassiveTriggers++;
        ActivatePassive();
        return Task.CompletedTask;
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        var enemies = CombatState.GetOpponentsOf(Owner.Creature)
            .Where(enemy => enemy.IsHittable)
            .ToList();
        if (enemies.Count == 0) return Array.Empty<Creature>();

        ActivateEvoke(enemies.ToArray());
        PlayEvokeSfx();
        LilyVfx.PlayGuardianUltimateSfx(this);
        GuardianFormationManager.PlayAttackAnimation(Owner, this);

        await CreatureCmd.Damage(
            playerChoiceContext,
            enemies,
            EvokeVal,
            ValueProp.Unblockable | ValueProp.Unpowered,
            Owner.Creature);
        return enemies;
    }
}
