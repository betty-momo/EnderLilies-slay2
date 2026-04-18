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
/// Ciel 守卫：1 费 / 罕见 / 技能 / 自身。
/// 获得 Amount 层[gold]Ciel 装甲[/gold]（回合开始时获得等量格挡）。
/// 升级：2 → 3。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class CielGuardian : LilyCard
{
    public override bool CanBeSummoned => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<CielArmorPower>(2m)
    };

    public CielGuardian() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override async Task OnSummonEffect(PlayerChoiceContext ctx)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        int amount = base.DynamicVars["CielArmorPower"].IntValue;
        if (amount <= 0) return;

        await PowerCmd.Apply<CielGuardianSummonedPower>(creature, amount, creature, this);
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int amount = base.DynamicVars["CielArmorPower"].IntValue;
        if (amount <= 0) return;

        var creature = base.Owner.Creature;
        await PowerCmd.Apply<CielArmorPower>(creature, amount, creature, this);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["CielArmorPower"].UpgradeValueBy(1m);
    }
}
