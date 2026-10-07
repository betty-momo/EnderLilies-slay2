using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// Status card injected by Erosion. Ritsu registers it in StatusCardPool, while
/// VisualCardPool keeps Lily visuals when the card is previewed.
/// </summary>
public class Contamination : LilyCard
{
    private static readonly HashSet<CardModel> SuppressedHandEntryEffects = new();

    internal static void SuppressNextHandEntryEffect(CardModel card)
    {
        SuppressedHandEntryEffects.Add(card);
    }

    internal static void ClearSuppressedHandEntryEffect(CardModel card)
    {
        SuppressedHandEntryEffects.Remove(card);
    }

    public override bool HasSpiritTag => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Retain };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<FilthPower>(5m),
        new DynamicVar("SelfFilth", 3m)
    };

    public override bool CanBeGeneratedInCombat => true;

    public override bool HasTurnEndInHandEffect => true;

    public Contamination()
        : base(1, CardType.Status, CardRarity.Status, TargetType.AllEnemies, shouldShowInCardLibrary: false, autoAdd: true)
    {
    }
    // Trigger when this card enters hand from any pile. Memory/guardian effects can suppress the next entry.
    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? source)
    {
        if (card != this) return;
        if (card.Pile?.Type != PileType.Hand) return;
        if (oldPileType == PileType.Hand) return;
        if (SuppressedHandEntryEffects.Remove(card))
        {
            Godot.GD.Print("[Contamination.AfterCardChangedPiles] Hand-entry effect suppressed.");
            return;
        }

        var creature = base.Owner?.Creature;
        if (creature == null)
        {
            Godot.GD.PrintErr("[Contamination.AfterCardChangedPiles] Owner.Creature is null; cannot sync ErosionPower.");
            return;
        }

        int before = ErosionManager.GetErosion(base.Owner);
        ErosionManager.AddErosion(base.Owner, 1);
        Godot.GD.Print($"[Contamination.AfterCardChangedPiles] entered hand from {oldPileType}: erosion {before} -> {ErosionManager.GetErosion(base.Owner)}");

        var currentPower = creature.GetPower<ErosionPower>();
        int currentAmount = currentPower?.Amount ?? 0;
        int target = ErosionManager.GetErosion(base.Owner);
        int delta = target - currentAmount;
        if (delta > 0)
        {
            await PowerCmd.Apply<ErosionPower>(creature, delta, creature, this);
            Godot.GD.Print($"[Contamination.AfterCardChangedPiles] ErosionPower +{delta} -> {target}");

            var erosionPower = creature.GetPower<ErosionPower>();
            if (erosionPower != null)
            {
                await erosionPower.SyncStrength();
            }
        }
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // Apply Filth to all living enemies.
        int filth = (int)base.DynamicVars["FilthPower"].BaseValue;
        Godot.GD.Print($"[Contamination.OnPlayEffect] applying {filth} Filth to all enemies.");
        if (filth <= 0) return;

        int applied = 0;
        foreach (var enemy in base.CombatState!.HittableEnemies)
        {
            if (enemy == null || !enemy.IsAlive) continue;
            await LilyCombatMechanics.ApplyFilth(enemy, filth, base.Owner.Creature, this, choiceContext);
            applied++;
        }
        Godot.GD.Print($"[Contamination.OnPlayEffect] applied Filth to {applied} enemies.");
    }
    // If still retained at turn end, punish the owner with self-Filth.
    protected override async Task OnTurnEndInHand(PlayerChoiceContext choiceContext)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        int selfFilth = (int)base.DynamicVars["SelfFilth"].BaseValue;
        if (selfFilth <= 0) return;

        await LilyCombatMechanics.ApplyFilth(creature, selfFilth, creature, this, choiceContext);
        Godot.GD.Print($"[Contamination.OnTurnEndInHand] retained in hand: self +{selfFilth} Filth.");
    }

    protected override void OnUpgrade() { }
}
