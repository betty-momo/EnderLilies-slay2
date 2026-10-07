using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class NoLongerPure : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(18m, ValueProp.Move),
        new PowerVar<FilthPower>(5m)
    };

    protected override bool ShouldGlowGoldInternal => OwnerHasFilth;

    public NoLongerPure() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    public override bool TryModifyEnergyCostInCombatLate(
        CardModel card,
        decimal originalCost,
        out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (card != this || !OwnerHasFilth)
        {
            return false;
        }

        modifiedCost = 0m;
        return true;
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null)
        {
            return;
        }

        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        var creature = base.Owner.Creature;
        await LilyCombatMechanics.ApplyFilth(
            creature,
            base.DynamicVars["FilthPower"].IntValue,
            creature,
            this,
            choiceContext);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(6m);
    }

    private bool OwnerHasFilth =>
        base.CombatState != null &&
        (base.Owner?.Creature.GetPower<FilthPower>()?.Amount ?? 0) > 0;
}
