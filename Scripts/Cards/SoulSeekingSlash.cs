using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class SoulSeekingSlash : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(10m, ValueProp.Move),
        new DynamicVar("Discard", 3m),
        new DynamicVar("ScryPerCard", 1m)
    };

    public SoulSeekingSlash() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = base.Owner;
        var target = cardPlay.Target;
        if (player == null || target == null) return;

        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        var hand = PileType.Hand.GetPile(player);
        int maxDiscard = base.DynamicVars["Discard"].IntValue;
        int discardCount = System.Math.Min(maxDiscard, hand.Cards.Count);
        if (discardCount <= 0) return;

        var discardPrefs = new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 0, discardCount)
        {
            Cancelable = true,
            RequireManualConfirmation = true
        };
        var discarded = (await CardSelectCmd.FromSimpleGrid(choiceContext, hand.Cards, player, discardPrefs))?.ToList();
        if (discarded == null || discarded.Count == 0) return;

        await CardCmd.Discard(choiceContext, discarded);
        await ScryAndReinforceSpirits(choiceContext, player, discarded.Count * base.DynamicVars["ScryPerCard"].IntValue);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Discard"].UpgradeValueBy(2m);
    }

    private async Task ScryAndReinforceSpirits(PlayerChoiceContext choiceContext, MegaCrit.Sts2.Core.Entities.Players.Player player, int amount)
    {
        var drawPile = PileType.Draw.GetPile(player);
        int count = System.Math.Min(amount, drawPile.Cards.Count);
        if (count <= 0) return;

        var topCards = drawPile.Cards.Take(count).ToList();
        int reinforce = LilyCombatMechanics.GetCurrentResidueAmount(player);
        if (reinforce > 0)
        {
            foreach (var card in topCards.OfType<LilyCard>().Where(card => card.HasSpiritTag))
            {
                await LilyCombatMechanics.ReinforceSpiritCard(card, reinforce, choiceContext);
            }
        }

        var scryPrefs = new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 0, count);
        var selected = (await CardSelectCmd.FromSimpleGrid(choiceContext, topCards, player, scryPrefs))?.ToList();
        if (selected != null && selected.Count > 0)
        {
            await CardCmd.Discard(choiceContext, selected);
        }
    }
}
