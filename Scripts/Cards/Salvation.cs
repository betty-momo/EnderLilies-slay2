using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Vfx;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 救赎：1 费 / 普通 / 技能 / 全体敌人，消耗。
/// 清除所有敌人的污秽层数（total），对所有敌人造成 total 点伤害，获得 total 点格挡，并获得 total/5 点侵蚀。
/// 击杀敌人时触发原著石化化灰净化演出。
/// </summary>
public class Salvation : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public Salvation() : base(1, CardType.Skill, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int total = 0;
        var enemies = base.CombatState!.HittableEnemies.ToList();

        foreach (var enemy in enemies)
        {
            if (enemy == null || !enemy.IsAlive) continue;
            var power = enemy.GetPower<FilthPower>();
            if (power == null || power.Amount <= 0) continue;

            total += power.Amount;
            await PowerCmd.Remove<FilthPower>(enemy);
        }

        if (total <= 0) return;

        using (LilyVfx.BeginPurificationKillScope())
        {
            foreach (var enemy in base.CombatState!.HittableEnemies.ToList())
            {
                if (enemy == null || !enemy.IsAlive) continue;
                await CreatureCmd.Damage(
                    choiceContext,
                    enemy,
                    total,
                    ValueProp.Unpowered | ValueProp.Move,
                    this,
                    cardPlay);
            }
        }

        await CreatureCmd.GainBlock(base.Owner.Creature, (decimal)total, ValueProp.Move, cardPlay);

        int erosionGain = total / 5;
        if (erosionGain > 0)
        {
            ErosionManager.AddErosion(base.Owner, erosionGain);
            await PowerCmd.Apply<ErosionPower>(base.Owner.Creature, erosionGain, base.Owner.Creature, this);

            var erosionPower = base.Owner.Creature.GetPower<ErosionPower>();
            if (erosionPower != null)
            {
                await erosionPower.SyncStrength();
            }
        }
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
