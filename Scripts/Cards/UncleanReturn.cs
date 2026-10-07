using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class UncleanReturn : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(7m, ValueProp.Move),
        new EnergyVar(1),
        new CardsVar(1)
    };

    protected override IEnumerable<IHoverTip> RelatedCardHoverTips =>
        new[] { HoverTipFactory.FromCard<Contamination>() };

    public UncleanReturn() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;

        var player = base.Owner;
        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        var candidates = PileType.Hand.GetPile(player).Cards
            .Where(card => card is Contamination)
            .ToList();
        if (candidates.Count == 0) return;

        var prefs = new CardSelectorPrefs(base.SelectionScreenPrompt, 0, candidates.Count)
        {
            Cancelable = true,
            RequireManualConfirmation = true
        };
        var selected = (await CardSelectCmd.FromSimpleGrid(choiceContext, candidates, player, prefs))?.ToList();
        if (selected == null || selected.Count == 0) return;

        await CardCmd.Discard(choiceContext, selected);
        foreach (var _ in selected)
        {
            await PlayerCmd.GainEnergy(base.DynamicVars.Energy.IntValue, player);
            await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.IntValue, player);
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
