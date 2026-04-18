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
/// 黑骑士：1 费 / 普通 / 攻击 / 指定敌人。
/// 左键打出：对目标造成 Damage 伤害 Hits 次（默认 2×4 = 8 总伤害）。
/// 右键召唤：消耗卡并给予主人 <see cref="BlackKnightSummonedPower"/>（每回合开始 +Damage Vigor）。
/// 升级：2 → 3 伤害（3×4=12 总伤害，召唤层数同步 +1）。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class BlackKnight : LilyCard
{
    public override bool CanBeSummoned => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(2m, ValueProp.Move),
        new DynamicVar("Hits", 4m)
    };

    public BlackKnight() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    public override async Task OnSummonEffect(PlayerChoiceContext ctx)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        int amount = base.DynamicVars.Damage.IntValue;
        if (amount <= 0) return;

        await PowerCmd.Apply<BlackKnightSummonedPower>(creature, amount, creature, this);
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;

        int hits = base.DynamicVars["Hits"].IntValue;
        for (int i = 0; i < hits; i++)
        {
            if (!cardPlay.Target.IsAlive) break;

            await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
                .FromCard(this)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(1m);
    }
}
