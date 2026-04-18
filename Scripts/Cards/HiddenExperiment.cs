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
/// 隐藏的实验体：0 费 / 罕见 / 能力 / 自身 — 魂灵卡。
/// 给自己施加 HiddenExperimentPower，初始反伤 = ExtraDamage（默认 0，可被残渣提升）。
/// 升级：+2 基础反伤。
/// 残渣只提升 ExtraDamage（不影响 Damage/Block —— 本卡没有这两个变量）。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class HiddenExperiment : LilyCard
{
    public override bool HasSpiritTag => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new ExtraDamageVar(0m)
    };

    public HiddenExperiment() : base(0, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int extra = base.DynamicVars.ExtraDamage.IntValue;
        await PowerCmd.Apply<HiddenExperimentPower>(base.Owner.Creature, extra, base.Owner.Creature, this);
    }

    protected override void OnApplyResidue(int amount)
    {
        // 残渣只增加反伤的 ExtraDamage 值
        if (DynamicVars.TryGetValue("ExtraDamage", out var ed))
        {
            ed.BaseValue += amount;
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.ExtraDamage.UpgradeValueBy(2m);
    }
}
