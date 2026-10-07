using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content;

namespace EnderLilies.Scripts.Powers;

public class InterwovenHymnPower : ModPowerTemplate
{
    private sealed class Data
    {
        public bool AttackPlayedThisTurn;
        public bool SkillPlayedThisTurn;
        public bool AttackDiscountPending;
        public bool SkillDiscountPending;
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    protected override object InitInternalData()
    {
        return new Data();
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        var player = base.Owner.Player;
        if (player == null)
        {
            return Task.CompletedTask;
        }

        var data = GetInternalData<Data>();
        foreach (var entry in CombatManager.Instance.History.CardPlaysStarted.Where(
                     entry => entry.CardPlay.Player == player && entry.HappenedThisTurn(base.CombatState)))
        {
            data.AttackPlayedThisTurn |= entry.CardPlay.Card.Type == CardType.Attack;
            data.SkillPlayedThisTurn |= entry.CardPlay.Card.Type == CardType.Skill;
        }

        return Task.CompletedTask;
    }

    public override bool TryModifyEnergyCostInCombatLate(
        CardModel card,
        decimal originalCost,
        out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (!IsDiscountable(card))
        {
            return false;
        }

        var data = GetInternalData<Data>();
        bool hasDiscount = card.Type switch
        {
            CardType.Attack => data.AttackDiscountPending,
            CardType.Skill => data.SkillDiscountPending,
            _ => false
        };
        if (!hasDiscount)
        {
            return false;
        }

        modifiedCost = Math.Max(0m, originalCost - base.Amount);
        return true;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        var card = cardPlay.Card;
        if (!IsDiscountable(card))
        {
            return Task.CompletedTask;
        }

        var data = GetInternalData<Data>();
        bool consumed = false;
        if (card.Type == CardType.Attack && data.AttackDiscountPending)
        {
            data.AttackDiscountPending = false;
            consumed = true;
        }
        else if (card.Type == CardType.Skill && data.SkillDiscountPending)
        {
            data.SkillDiscountPending = false;
            consumed = true;
        }

        if (consumed)
        {
            Flash();
        }

        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != base.Owner)
        {
            return Task.CompletedTask;
        }

        var data = GetInternalData<Data>();
        if (cardPlay.Card.Type == CardType.Attack && !data.AttackPlayedThisTurn)
        {
            data.AttackPlayedThisTurn = true;
            data.SkillDiscountPending = true;
            Flash();
        }
        else if (cardPlay.Card.Type == CardType.Skill && !data.SkillPlayedThisTurn)
        {
            data.SkillPlayedThisTurn = true;
            data.AttackDiscountPending = true;
            Flash();
        }

        return Task.CompletedTask;
    }

    public override Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(base.Owner))
        {
            return Task.CompletedTask;
        }

        var data = GetInternalData<Data>();
        data.AttackPlayedThisTurn = false;
        data.SkillPlayedThisTurn = false;
        data.AttackDiscountPending = false;
        data.SkillDiscountPending = false;
        return Task.CompletedTask;
    }

    private bool IsDiscountable(CardModel card)
    {
        if (card.Owner.Creature != base.Owner
            || card.EnergyCost.CostsX
            || card.Type is not (CardType.Attack or CardType.Skill))
        {
            return false;
        }

        return card.Pile?.Type is PileType.Hand or PileType.Play;
    }
}
