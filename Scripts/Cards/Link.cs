using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 连携：1 费 / 普通 / 攻击 / 指定敌人
/// 造成 9 伤害；若目标处于虚弱，则额外 +1 能量 +1 抽牌。升级：+3 伤害。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class Link : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(9m, ValueProp.Move)
    };

    public Link() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;

        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        // 命中后目标仍然存活并带有虚弱 → 奖励能量与抽牌
        if (cardPlay.Target.IsAlive && cardPlay.Target.HasPower<WeakPower>())
        {
            await PlayerCmd.GainEnergy(1, base.Owner);
            await CardPileCmd.Draw(choiceContext, 1, base.Owner);
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
