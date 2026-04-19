using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 堕落的弓兵：2 费 / 普通 / 攻击 / 所有敌人 — 魂灵卡。
/// 对所有敌人造成 6 点伤害，重复 2 次。升级：重复次数 +1。
/// 残渣只提升伤害，不影响次数（自定义 OnApplyResidue）。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class FallenArcher : LilyCard
{
    public override bool HasSpiritTag => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(6m, ValueProp.Move),
        new DynamicVar("Hits", 2m)
    };

    public FallenArcher() : base(2, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int hits = base.DynamicVars["Hits"].IntValue;
        for (int i = 0; i < hits; i++)
        {
            await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
                .FromCard(this)
                .TargetingAllOpponents(base.CombatState!)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }
    }

    // 残渣只提升 Damage，不提升 Hits —— 攻击次数永远不会被残渣改变。
    protected override void OnApplyResidue(int amount)
    {
        if (DynamicVars.TryGetValue("Damage", out var d))
        {
            d.BaseValue += amount;
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Hits"].UpgradeValueBy(1m);
    }
}
