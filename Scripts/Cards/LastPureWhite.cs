using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class LastPureWhite : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(9m, ValueProp.Move),
        new DynamicVar("ErosionThreshold", 10m),
        new DynamicVar("ErosionGain", 5m)
    };

    protected override bool ShouldGlowGoldInternal =>
        base.CombatState != null
        && ErosionManager.GetErosion(base.Owner) < base.DynamicVars["ErosionThreshold"].IntValue;

    public LastPureWhite() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null)
        {
            return;
        }

        bool empowered = ErosionManager.GetErosion(base.Owner)
            < base.DynamicVars["ErosionThreshold"].IntValue;
        decimal damage = base.DynamicVars.Damage.BaseValue * (empowered ? 3m : 1m);

        await DamageCmd.Attack(damage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (!empowered)
        {
            return;
        }

        var creature = base.Owner.Creature;
        ErosionManager.AddErosion(base.Owner, base.DynamicVars["ErosionGain"].IntValue);

        int targetErosion = ErosionManager.GetErosion(base.Owner);
        int currentPowerAmount = creature.GetPower<ErosionPower>()?.Amount ?? 0;
        int amountToApply = targetErosion - currentPowerAmount;
        if (amountToApply > 0)
        {
            await PowerCmd.Apply<ErosionPower>(
                choiceContext,
                creature,
                amountToApply,
                creature,
                this);
        }

        var erosionPower = creature.GetPower<ErosionPower>();
        if (erosionPower != null)
        {
            await erosionPower.SyncStrength();
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
