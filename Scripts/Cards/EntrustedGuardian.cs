using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Cards;

public sealed class EntrustedGuardian : LilyCard
{
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    public override TargetType TargetType => IsUpgraded ? TargetType.AnyAlly : TargetType.Self;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override bool IsPlayable => CombatState?.PlayerCreatures.Any(
        creature => creature.IsAlive && creature.Side == Owner.Creature.Side
            && creature.Player != null && creature.Player != Owner) == true;

    public EntrustedGuardian() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = CombatState;
        if (combat == null) return;

        var allies = combat.PlayerCreatures
            .Where(creature => creature.IsAlive && creature.Side == Owner.Creature.Side
                && creature.Player != null && creature.Player != Owner)
            .Select(creature => creature.Player!)
            .ToList();
        if (allies.Count == 0) return;

        var receiver = IsUpgraded
            ? cardPlay.Target?.Player
            : Owner.RunState.Rng.CombatTargets.NextItem(allies);
        if (receiver == null || !allies.Contains(receiver)) return;

        var guardians = ModelDb.CardPool<LilyCardPool>()
            .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)
            .OfType<LilyCard>()
            .Where(card => card.IsGuardianCard);
        var guardian = CardFactory.GetDistinctForCombat(
            receiver, guardians, 1, Owner.RunState.Rng.CombatCardGeneration).FirstOrDefault();
        if (guardian == null) return;

        guardian.AddKeyword(CardKeyword.Retain);
        guardian.EnergyCost.SetUntilPlayed(0);
        await MegaCrit.Sts2.Core.Commands.CardPileCmd.AddGeneratedCardToCombat(guardian, PileType.Hand, Owner);
    }
}
