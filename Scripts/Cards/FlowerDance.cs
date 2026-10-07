using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Config;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class FlowerDance : LilyCard
{
    public override bool HasSpiritTag => true;
    public override string? CustomPortraitPath => LilyAssetPaths.CardPortrait("MadKnightWolf");

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(2m, ValueProp.Move),
        new DynamicVar("CurrentDamage", 2m)
    };

    public FlowerDance() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;

        int attackCount = CountAttacksPlayedThisTurn();
        if (attackCount <= 0) attackCount = 1;
        RefreshCurrentDamage(attackCount);

        AttackCommand? cmd = null;
        if (attackCount > 1)
        {
            await PowerCmd.Apply<FlowerDanceMultiplierPower>(base.Owner.Creature, attackCount, base.Owner.Creature, this);
        }

        try
        {
            cmd = await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }
        finally
        {
            var multiplier = base.Owner.Creature.GetPower<FlowerDanceMultiplierPower>();
            if (multiplier != null)
            {
                await PowerCmd.Remove(multiplier);
            }
        }

        if (cmd == null) return;

        int actualUnblocked = cmd.Results.SelectMany(r => r).Sum(r => r.UnblockedDamage);
        int blockGained = actualUnblocked / 2;
        if (blockGained > 0)
        {
            await CreatureCmd.GainBlock(base.Owner.Creature, (decimal)blockGained, ValueProp.Move, cardPlay);
        }
    }

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != base.Owner) return Task.CompletedTask;
        if (cardPlay.Card.Type == CardType.Attack)
        {
            RefreshCurrentDamageForPreview();
        }
        return Task.CompletedTask;
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? source)
    {
        if (card == this)
        {
            RefreshCurrentDamageForPreview();
        }
        return Task.CompletedTask;
    }

    protected override void OnApplyResidue(int amount)
    {
        base.OnApplyResidue(amount);
        RefreshCurrentDamageForPreview();
    }

    protected override void AfterRawReinforce(int amount)
    {
        RefreshCurrentDamageForPreview();
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
        RefreshCurrentDamageForPreview();
    }

    private int CountAttacksPlayedThisTurn()
    {
        var ownerCreature = base.Owner?.Creature;
        var combatState = base.CombatState;
        if (ownerCreature == null || combatState == null) return 0;

        return CombatManager.Instance.History.CardPlaysStarted
            .Count(e => e.HappenedThisTurn(combatState)
                     && e.CardPlay.Card.Type == CardType.Attack
                     && e.CardPlay.Card.Owner?.Creature == ownerCreature);
    }

    private void RefreshCurrentDamageForPreview()
    {
        int attackCount = CountAttacksPlayedThisTurn() + 1;
        RefreshCurrentDamage(attackCount <= 0 ? 1 : attackCount);
    }

    private void RefreshCurrentDamage(int attackCount)
    {
        if (base.DynamicVars.TryGetValue("CurrentDamage", out var currentDamage))
        {
            currentDamage.BaseValue = base.DynamicVars.Damage.BaseValue * attackCount;
        }
    }
}
