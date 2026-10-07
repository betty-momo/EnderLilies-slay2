using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Utils;
using EnderLilies.Scripts.Vfx;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Orbs;

public class SiegridOrb : AbstractGuardianOrb
{
    private int _evokeMultiplier = 3;
    private int _generatedCardCostReduction;

    protected override string ChannelSfx => "event:/sfx/characters/defect/defect_dark_channel";
    protected override string EvokeSfx => "event:/sfx/actions/damage/damage_impact_heavy";

    public int EvokeMultiplier
    {
        get => _evokeMultiplier;
        set
        {
            AssertMutable();
            _evokeMultiplier = value;
        }
    }

    public int GeneratedCardCostReduction
    {
        get => _generatedCardCostReduction;
        set
        {
            AssertMutable();
            _generatedCardCostReduction = value;
        }
    }

    public override decimal PassiveVal => 1m;
    public override decimal EvokeVal => ModifyOrbValue(_evokeMultiplier * LilyCombatMechanics.GetSiegridGeneratedCards(Owner));

    public override Color DarkenedColor => new Color("262d45");
    public override Color UltimateAccentColor => new Color(0.55f, 0.65f, 1f, 1f);
    public override string ModIconPath => "res://EnderLilies/images/orbs/ciel_guardian_orb.png";
    public override string? ModSpineDataPath => "res://EnderLilies/spine/guardians/siegrid_spine_data.tres";
    public override string DefaultSpineAnim => "s5010_Younger_Sister/idle";
    public override string? AttackSpineAnim => "s5010_Younger_Sister/attack_A";

    public override async Task AfterTurnStartOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await Passive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();

        var card = CreateRandomUpgradedAttack();
        if (card == null) return;

        if (_generatedCardCostReduction > 0)
        {
            card.EnergyCost.AddThisTurn(-_generatedCardCostReduction, reduceOnly: true);
        }

        var result = await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, addedByPlayer: true);
        if (result.success)
        {
            LilyCombatMechanics.RecordSiegridGeneratedCard(Owner);
        }
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        return await EvokeUltimate(playerChoiceContext, CreateUltimateTargetIds());
    }

    public override IReadOnlyList<uint> CreateUltimateTargetIds()
    {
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
        var targets = ResolveTargets(targetIds);
        decimal damage = EvokeVal;
        if (targets.Count == 0 || damage <= 0m) return Array.Empty<Creature>();

        ActivateEvoke(targets.ToArray());
        PlayEvokeSfx();
        LilyVfx.PlayGuardianUltimateSfx(this);
        GuardianFormationManager.PlayAttackAnimation(Owner, this);
        foreach (var target in targets)
        {
            LilyVfx.SpawnGuardianUltimateVfx(this, target);
        }

        await CreatureCmd.Damage(playerChoiceContext, targets, damage, ValueProp.Unpowered, Owner.Creature);
        return targets;
    }

    private CardModel? CreateRandomUpgradedAttack()
    {
        var candidates = ModelDb.CardPool<LilyCardPool>()
            .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)
            .Where(IsEligibleGeneratedAttack)
            .ToList();
        if (candidates.Count == 0) return null;

        var canonical = Owner.RunState.Rng.CombatCardSelection.NextItem(candidates);
        if (canonical == null) return null;

        var card = CombatState.CreateCard(canonical, Owner);
        CardCmd.Upgrade(card);
        return card;
    }

    private static bool IsEligibleGeneratedAttack(CardModel card)
    {
        return card is LilyCard
            && card.Type == CardType.Attack
            && card.ShouldShowInCardLibrary
            && card.CanBeGeneratedInCombat
            && card.CanBeGeneratedByModifiers
            && card.IsUpgradable
            && card.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
            && card.EnergyCost.Canonical >= 0
            && !card.EnergyCost.CostsX
            && !card.Keywords.Contains(CardKeyword.Unplayable);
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
