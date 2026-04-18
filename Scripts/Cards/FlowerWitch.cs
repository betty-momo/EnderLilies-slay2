using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 花之魔女：1 费 / 罕见 / 技能 / 自身 — [gold]魂灵[/gold]。
/// 给自己施加 FlowerWitchPower：本回合每打出一张攻击，对所有敌人造成 Damage 伤害 + 获得 Residue 层[gold]残渣[/gold]。
/// 升级：每次获得的残渣 1 → 2。
/// 残渣只增强 Damage（攻击部分），不增强 Residue 数量。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class FlowerWitch : LilyCard
{
    public override bool HasSpiritTag => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(2m, ValueProp.Unpowered),
        new DynamicVar("Residue", 1m)
    };

    public FlowerWitch() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int residue = base.DynamicVars["Residue"].IntValue;
        int dmg = base.DynamicVars.Damage.IntValue;

        var creature = base.Owner.Creature;
        var power = await PowerCmd.Apply<FlowerWitchPower>(creature, residue, creature, this);
        if (power != null)
        {
            power.DamagePerTrigger = dmg;
        }
    }

    // 残渣只增强 Damage；不影响 Residue 层数
    protected override void OnApplyResidue(int amount)
    {
        if (DynamicVars.TryGetValue("Damage", out var d))
        {
            d.BaseValue += amount;
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Residue"].UpgradeValueBy(1m);
    }
}
