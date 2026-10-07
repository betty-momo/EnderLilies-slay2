using System.Collections.Generic;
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

public class CielPunishment : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    protected override IEnumerable<IHoverTip> RelatedCardHoverTips =>
        new[] { HoverTipFactory.FromCard<CielProtection>(base.IsUpgraded) };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(6m, ValueProp.Move)
    };

    public CielPunishment() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;

        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        int residueAmount = LilyCombatMechanics.GetCurrentResidueAmount(base.Owner);

        var picked = LilyCombatMechanics.PickRandomSpiritCard(
            base.Owner,
            handOnly: true,
            c => !c.Keywords.Contains(CardKeyword.Unplayable));

        if (picked != null)
        {
            await LilyCombatMechanics.ReinforceSpiritCard(picked, residueAmount, choiceContext);

            var target = picked.TargetType == TargetType.AnyEnemy
                ? base.Owner.RunState.Rng.CombatTargets.NextItem(base.CombatState!.HittableEnemies)
                : null;

            await CardCmd.AutoPlay(choiceContext, picked, target);
        }

        if (residueAmount < 2)
        {
            var protection = base.CombatState!.CreateCard<CielProtection>(base.Owner!);
            if (base.IsUpgraded)
            {
                CardCmd.Upgrade(protection);
            }
            await CardPileCmd.AddGeneratedCardToCombat(protection, PileType.Hand, addedByPlayer: true);
        }
    }

    protected override void OnUpgrade()
    {
    }
}
