using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using EnderLilies.Scripts.Vfx;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Orbs;

public class FadenOrb : AbstractGuardianOrb
{
    private const int FilthPerTier = 5;

    private int _residuePerFilthTier = 1;
    private int _cardsToReinforce = 1;

    protected override string ChannelSfx => "event:/sfx/characters/defect/defect_dark_channel";
    protected override string EvokeSfx => "event:/sfx/actions/power/power_gain_2";

    public int ResiduePerFilthTier
    {
        get => _residuePerFilthTier;
        set
        {
            AssertMutable();
            _residuePerFilthTier = Math.Max(0, value);
        }
    }

    public int CardsToReinforce
    {
        get => _cardsToReinforce;
        set
        {
            AssertMutable();
            _cardsToReinforce = Math.Max(0, value);
        }
    }

    public override decimal PassiveVal => _residuePerFilthTier;
    public override decimal EvokeVal => _cardsToReinforce;

    public override Color DarkenedColor => new("352445");
    public override Color UltimateAccentColor => new(0.65f, 0.35f, 0.8f, 1f);
    public override string ModIconPath => "res://EnderLilies/images/orbs/ciel_guardian_orb.png";
    public override string? ModSpineDataPath => "res://EnderLilies/spine/guardians/s5080_Alchemist_spine_data.tres";
    public override string[]? ModSpineSkins => new[] { "s5080_Alchemist" };
    public override string DefaultSpineAnim => "s5080_Alchemist/idle";
    public override string? AttackSpineAnim => "s5080_Alchemist/unlock";
    public override float SpineScale => 0.33f;

    public override async Task AfterTurnStartOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await Passive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        var enemies = CombatState.GetOpponentsOf(Owner.Creature)
            .Where(enemy => enemy.IsHittable)
            .ToList();
        if (enemies.Count == 0) return;

        var selectedEnemy = Owner.RunState.Rng.CombatTargets.NextItem(enemies);
        if (selectedEnemy == null) return;

        ActivatePassive();

        int filth = selectedEnemy.GetPower<FilthPower>()?.Amount ?? 0;
        int residue = filth / FilthPerTier * _residuePerFilthTier;
        if (residue <= 0) return;

        await LilyCombatMechanics.ApplyResidue(
            Owner.Creature,
            residue,
            Owner.Creature,
            null);
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        ActivateEvoke(new[] { Owner.Creature });
        PlayEvokeSfx();
        LilyVfx.PlayGuardianUltimateSfx(this);
        GuardianFormationManager.PlayAttackAnimation(Owner, this);

        int residue = LilyCombatMechanics.GetCurrentResidueAmount(Owner);
        if (residue <= 0 || _cardsToReinforce <= 0)
        {
            return Array.Empty<Creature>();
        }

        int eligibleCount = PileType.Hand.GetPile(Owner).Cards.Count(IsSpiritCard);
        if (eligibleCount == 0)
        {
            return Array.Empty<Creature>();
        }

        int selectionCount = Math.Min(_cardsToReinforce, eligibleCount);
        var prompt = new LocString("orbs", base.Id.Entry + ".selectionScreenPrompt");
        var prefs = new CardSelectorPrefs(prompt, selectionCount, selectionCount);
        var selected = await CardSelectCmd.FromHand(
            playerChoiceContext,
            Owner,
            prefs,
            IsSpiritCard,
            this);

        foreach (var card in selected.OfType<LilyCard>())
        {
            await LilyCombatMechanics.ReinforceSpiritCard(card, residue, playerChoiceContext);
        }

        return Array.Empty<Creature>();
    }

    private static bool IsSpiritCard(CardModel card)
    {
        return card is LilyCard { HasSpiritTag: true };
    }
}
