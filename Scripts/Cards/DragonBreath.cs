using System;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Cards;

public class DragonBreath : LilyCard
{
    public override TargetType TargetType =>
        IsUpgraded ? TargetType.AllEnemies : TargetType.AnyEnemy;

    public DragonBreath() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int filth = GetUnblockedDamageDealtThisTurn();
        if (filth <= 0) return;

        if (IsUpgraded)
        {
            foreach (var enemy in base.CombatState!.HittableEnemies.ToList())
            {
                await LilyCombatMechanics.ApplyFilth(
                    enemy,
                    filth,
                    base.Owner.Creature,
                    this,
                    choiceContext);
            }

            return;
        }

        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await LilyCombatMechanics.ApplyFilth(
            cardPlay.Target,
            filth,
            base.Owner.Creature,
            this,
            choiceContext);
    }

    private int GetUnblockedDamageDealtThisTurn()
    {
        var owner = base.Owner.Creature;
        decimal total = CombatManager.Instance.History.Entries
            .OfType<DamageReceivedEntry>()
            .Where(entry =>
                entry.HappenedThisTurn(base.CombatState)
                && entry.Dealer == owner
                && entry.Receiver.Side != owner.Side)
            .Sum(entry => entry.Result.UnblockedDamage);

        return (int)total;
    }

    protected override void OnUpgrade()
    {
    }
}
