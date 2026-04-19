using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 我们：2 费 / 罕见 / 技能 / 指定敌人，[gold]消耗[/gold]。
/// 若自身有[gold]污秽[/gold]：清除全部污秽 → 获得清除层数 1/5 的[gold]侵蚀[/gold]
/// → 给目标等量（或升级后 2 倍）的[gold]污秽[/gold]。
/// 升级：给予目标倍率 1 → 2。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class We : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Multiplier", 1m)
    };

    public We() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        var selfFilth = creature.GetPower<FilthPower>();
        int filth = selfFilth?.Amount ?? 0;
        if (filth <= 0) return;

        // 1. 清除自身污秽
        await PowerCmd.Remove<FilthPower>(creature);

        // 2. 获得 filth/5 侵蚀（更新全局值 + 施加 ErosionPower 差值）
        int erosionGain = filth / 5;
        if (erosionGain > 0)
        {
            ErosionManager.AddErosion(base.Owner, erosionGain);
            await PowerCmd.Apply<ErosionPower>(creature, erosionGain, creature, this);

            // 叠加时 AfterApplied 不触发，需手动同步力量
            var erosionPower = creature.GetPower<ErosionPower>();
            if (erosionPower != null)
            {
                await erosionPower.SyncStrength();
            }
        }

        // 3. 给目标 (filth * multiplier) 污秽
        if (cardPlay.Target != null)
        {
            int multiplier = base.DynamicVars["Multiplier"].IntValue;
            int toApply = filth * multiplier;
            if (toApply > 0)
            {
                await PowerCmd.Apply<FilthPower>(cardPlay.Target, toApply, creature, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Multiplier"].UpgradeValueBy(1m);
    }
}
