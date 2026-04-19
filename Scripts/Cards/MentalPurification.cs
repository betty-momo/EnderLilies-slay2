using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 心灵净化：1 费 / 罕见 / 技能 / 自身。
/// 本回合造成的所有伤害提升 Percent%。默认 30%，升级 50%。
/// 若已存在 MentalPurificationPower，取 max(旧, 新) 避免被较小值覆盖。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class MentalPurification : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Percent", 30m)
    };

    public MentalPurification() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int percent = base.DynamicVars["Percent"].IntValue;
        var creature = base.Owner.Creature;

        // 先记录旧的百分比（若已有）
        var existing = creature.GetPower<MentalPurificationPower>();
        int oldPercent = existing?.Percent ?? 0;
        int bestPercent = Math.Max(oldPercent, percent);

        // 施加 1 回合（Counter 叠加：打两次 = 2 回合持续）
        await PowerCmd.Apply<MentalPurificationPower>(creature, 1, creature, this);

        // 设置增伤百分比（取 max 避免被较小值覆盖）
        var power = creature.GetPower<MentalPurificationPower>();
        if (power != null)
        {
            power.Percent = bestPercent;
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Percent"].UpgradeValueBy(20m);
    }
}
