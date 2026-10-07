using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class ContaminationBurst : LilyCard
{
    protected override IEnumerable<IHoverTip> RelatedCardHoverTips =>
        new[] { HoverTipFactory.FromCard<Contamination>() };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(4m, ValueProp.Move),
        new PowerVar<FilthPower>(4m)
    };

    public ContaminationBurst() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = base.Owner;
        var target = cardPlay.Target;
        if (player == null || target == null || base.CombatState == null) return;

        var candidates = PileType.Hand.GetPile(player).Cards
            .Where(card => card != this && card is not Contamination)
            .ToList();
        if (candidates.Count == 0) return;

        var prefs = new CardSelectorPrefs(base.SelectionScreenPrompt, 0, candidates.Count)
        {
            Cancelable = true,
            RequireManualConfirmation = true
        };
        var selected = (await CardSelectCmd.FromSimpleGrid(choiceContext, candidates, player, prefs))?.ToList();
        if (selected == null || selected.Count == 0) return;

        var transformedCards = new List<CardModel>(selected.Count);
        foreach (var card in selected)
        {
            var contamination = base.CombatState.CreateCard<Contamination>(player);
            Contamination.SuppressNextHandEntryEffect(contamination);
            await CardCmd.Transform(card, contamination);
            transformedCards.Add(contamination);
        }

        await CardCmd.Discard(choiceContext, transformedCards);
        foreach (var card in transformedCards)
        {
            Contamination.ClearSuppressedHandEntryEffect(card);
        }

        int changedCount = transformedCards.Count;
        decimal damage = base.DynamicVars.Damage.BaseValue;
        int filth = base.DynamicVars["FilthPower"].IntValue;

        if (damage > 0)
        {
            await DamageCmd.Attack(damage)
                .WithHitCount(changedCount)
                .FromCard(this, cardPlay)
                .Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }

        for (int i = 0; i < changedCount; i++)
        {
            await LilyCombatMechanics.ApplyFilth(target, filth, base.Owner.Creature, this, choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(2m);
        base.DynamicVars["FilthPower"].UpgradeValueBy(3m);
    }
}
