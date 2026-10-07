using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class FilthHomecoming : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(8m, ValueProp.Move)
    };

    protected override bool ShouldGlowGoldInternal =>
        base.CombatState?.HittableEnemies.Any(enemy =>
            enemy.IsAlive
            && enemy != CurrentTarget
            && (enemy.GetPower<FilthPower>()?.Amount ?? 0) > 0) ?? false;

    public FilthHomecoming() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null || base.CombatState == null)
        {
            return;
        }

        var sources = base.CombatState.HittableEnemies
            .Where(enemy => enemy.IsAlive && enemy != cardPlay.Target)
            .Select(enemy => enemy.GetPower<FilthPower>())
            .Where(power => power is { Amount: > 0 })
            .ToList();
        int filthToTransfer = sources.Sum(power => power!.Amount);

        foreach (var power in sources)
        {
            await PowerCmd.Remove(power);
        }

        if (filthToTransfer > 0)
        {
            await PowerCmd.Apply<FilthPower>(
                choiceContext,
                cardPlay.Target,
                filthToTransfer,
                base.Owner.Creature,
                this);
            cardPlay.Target.GetPower<FilthPower>()?.RefreshDescriptionValues();
        }

        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(4m);
    }
}
