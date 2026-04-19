using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 救赎：1 费 / 普通 / 技能 / 全体敌人，[gold]消耗[/gold]。
/// 清除所有敌人的[gold]污秽[/gold]层数，记为 total：
/// 1. 对所有敌人造成 total 点伤害（忽略格挡，Thorns 类型）
/// 2. 获得 total 点[gold]格挡[/gold]
/// 3. 全局[gold]侵蚀度[/gold] +(total / 5)
/// 升级：1 费 → 0 费。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class Salvation : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public Salvation() : base(1, CardType.Skill, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int total = 0;

        // 1. 清除每个敌人的污秽层数并累加
        foreach (var enemy in base.CombatState!.HittableEnemies.ToList())
        {
            if (enemy == null || !enemy.IsAlive) continue;
            var power = enemy.GetPower<FilthPower>();
            if (power == null || power.Amount <= 0) continue;

            total += power.Amount;
            await PowerCmd.Remove<FilthPower>(enemy);
        }

        if (total <= 0) return;

        // 2. 对所有敌人造成 total 点伤害（Unpowered 近似 Thorns，忽略力量加成）
        foreach (var enemy in base.CombatState!.HittableEnemies.ToList())
        {
            if (enemy == null || !enemy.IsAlive) continue;
            await CreatureCmd.Damage(
                choiceContext,
                enemy,
                total,
                ValueProp.Unpowered | ValueProp.Move,
                base.Owner.Creature,
                this);
        }

        // 3. 获得等量格挡
        await CreatureCmd.GainBlock(base.Owner.Creature, (decimal)total, ValueProp.Move, cardPlay);

        // 4. 侵蚀度 += total/5
        int erosionGain = total / 5;
        if (erosionGain > 0)
        {
            ErosionManager.AddErosion(base.Owner, erosionGain);
            await PowerCmd.Apply<ErosionPower>(base.Owner.Creature, erosionGain, base.Owner.Creature, this);

            // 叠加时 AfterApplied 不触发，需手动同步力量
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
