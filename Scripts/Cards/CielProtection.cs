using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class CielProtection : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    protected override IEnumerable<IHoverTip> RelatedCardHoverTips =>
        new[] { HoverTipFactory.FromCard<CielPunishment>(base.IsUpgraded) };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(5m, ValueProp.Move)
    };

    public CielProtection() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;

        var creature = base.Owner.Creature;
        var enemies = base.CombatState!.HittableEnemies
            .Where(enemy => enemy != null && enemy.IsAlive)
            .ToList();
        int attackCount = enemies.Count(enemy => enemy.Monster?.IntendsToAttack ?? false);
        bool hasNonAttack = enemies.Any(enemy => !(enemy.Monster?.IntendsToAttack ?? false));

        if (attackCount > 0)
        {
            await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
                .WithHitCount(attackCount)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);

            await LilyCombatMechanics.ApplyResidue(creature, attackCount, creature, this);
        }

        if (hasNonAttack)
        {
            var punishment = base.CombatState.CreateCard<CielPunishment>(base.Owner);
            if (base.IsUpgraded)
            {
                CardCmd.Upgrade(punishment);
            }
            await CardPileCmd.AddGeneratedCardToCombat(punishment, PileType.Hand, addedByPlayer: true);
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
