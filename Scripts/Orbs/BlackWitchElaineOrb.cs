using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Commands;
using EnderLilies.Scripts.Vfx;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Orbs;

public class BlackWitchElaineOrb : AbstractGuardianOrb
{
    private static readonly string[] AttackAnimations =
    {
        "s5040_Witch/attack_SP_Lv2",
        "s5040_Witch/attack_air_SP_Lv3"
    };

    private int _attackDamage = 12;
    private int _scryAmount = 2;
    private int _weakAmount = 3;
    private int _blockAmount = 16;
    private int _strengthDexterityAmount = 2;

    protected override string ChannelSfx => "event:/sfx/characters/defect/defect_dark_channel";
    protected override string EvokeSfx => "event:/sfx/characters/defect/defect_dark_evoke";

    public int AttackDamage
    {
        get => _attackDamage;
        set
        {
            AssertMutable();
            _attackDamage = value;
        }
    }

    public int ScryAmount
    {
        get => _scryAmount;
        set
        {
            AssertMutable();
            _scryAmount = value;
        }
    }

    public int WeakAmount
    {
        get => _weakAmount;
        set
        {
            AssertMutable();
            _weakAmount = value;
        }
    }

    public int BlockAmount
    {
        get => _blockAmount;
        set
        {
            AssertMutable();
            _blockAmount = value;
        }
    }

    public int StrengthDexterityAmount
    {
        get => _strengthDexterityAmount;
        set
        {
            AssertMutable();
            _strengthDexterityAmount = value;
        }
    }

    public override decimal PassiveVal => _scryAmount;
    public override decimal EvokeVal => ModifyOrbValue(_attackDamage);

    public override Color DarkenedColor => new Color("26103d");
    public override Color UltimateAccentColor => new Color(0.6f, 0.35f, 1f, 1f);
    public override string ModIconPath => "res://EnderLilies/images/orbs/black_witch_elaine_orb.png";
    public override string? ModSpineDataPath => "res://EnderLilies/spine/guardians/blackwitch_elaine_spine_data.tres";
    public override string[]? ModSpineSkins => new[] { "default", "s5040_Witch" };
    public override string DefaultSpineAnim => "s5040_Witch/idle";
    public override string? AttackSpineAnim => AttackAnimations[0];
    public override float SpineScale => 0.45f;
    public override Vector2 FormationOffset => new(-8f, -4f);

    public override string? PickAttackSpineAnim()
    {
        return AttackAnimations[Random.Shared.Next(AttackAnimations.Length)];
    }

    public override async Task AfterTurnStartOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await Passive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();
        if (_scryAmount <= 0) return;
        await ScryCmd.Scry(choiceContext, Owner, _scryAmount);
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        return await EvokeUltimate(playerChoiceContext, CreateUltimateTargetIds());
    }

    public override IReadOnlyList<uint> CreateUltimateTargetIds()
    {
        var topCard = PileType.Draw.GetPile(Owner).Cards.FirstOrDefault();
        if (topCard?.Type != CardType.Attack) return Array.Empty<uint>();

        return CombatState.GetOpponentsOf(Owner.Creature)
            .Where(e => e.IsHittable)
            .Select(e => e.CombatId)
            .OfType<uint>()
            .ToList();
    }

    public override async Task<IEnumerable<Creature>> EvokeUltimate(
        PlayerChoiceContext playerChoiceContext,
        IReadOnlyList<uint> targetIds)
    {
        var topCard = PileType.Draw.GetPile(Owner).Cards.FirstOrDefault();
        if (topCard == null) return Array.Empty<Creature>();

        return topCard.Type switch
        {
            CardType.Attack when targetIds.Count > 0 => await EvokeAttack(playerChoiceContext, targetIds),
            CardType.Skill => await EvokeSkill(),
            CardType.Power => await EvokePower(),
            _ => Array.Empty<Creature>()
        };
    }

    private async Task<IEnumerable<Creature>> EvokeAttack(
        PlayerChoiceContext playerChoiceContext,
        IReadOnlyList<uint> targetIds)
    {
        var combatState = Owner.Creature.CombatState;
        if (combatState == null) return Array.Empty<Creature>();

        var targets = new List<Creature>(targetIds.Count);
        foreach (uint id in targetIds)
        {
            var target = combatState.GetCreature(id);
            if (target is { IsHittable: true })
            {
                targets.Add(target);
            }
        }
        if (targets.Count == 0) return Array.Empty<Creature>();

        ActivateEvoke(targets.ToArray());
        PlayEvokeSfx();
        LilyVfx.PlayGuardianUltimateSfx(this);
        GuardianFormationManager.PlayAttackAnimation(Owner, this);
        foreach (var target in targets)
        {
            LilyVfx.SpawnGuardianUltimateVfx(this, target);
        }
        await CreatureCmd.Damage(playerChoiceContext, targets, EvokeVal, ValueProp.Unpowered, Owner.Creature);
        await PowerCmd.Apply<WeakPower>(targets, _weakAmount, Owner.Creature, null);
        return targets;
    }

    private async Task<IEnumerable<Creature>> EvokeSkill()
    {
        ActivateEvoke(new[] { Owner.Creature });
        PlayEvokeSfx();
        LilyVfx.PlayGuardianUltimateSfx(this);
        GuardianFormationManager.PlayAttackAnimation(Owner, this);
        await CreatureCmd.GainBlock(Owner.Creature, _blockAmount, ValueProp.Unpowered, null);
        return Array.Empty<Creature>();
    }

    private async Task<IEnumerable<Creature>> EvokePower()
    {
        ActivateEvoke(new[] { Owner.Creature });
        PlayEvokeSfx();
        LilyVfx.PlayGuardianUltimateSfx(this);
        GuardianFormationManager.PlayAttackAnimation(Owner, this);
        await PowerCmd.Apply<StrengthPower>(Owner.Creature, _strengthDexterityAmount, Owner.Creature, null);
        await PowerCmd.Apply<DexterityPower>(Owner.Creature, _strengthDexterityAmount, Owner.Creature, null);
        return Array.Empty<Creature>();
    }
}
