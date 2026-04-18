using System.Collections.Generic;
using System.Linq;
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
/// 黑色魔女伊莱恩：3 费 / 稀有 / 攻击 / 指定敌人 — [gold]魂灵[/gold]。
/// 抽牌堆顶如果是[gold]魂灵[/gold]牌则移入手牌 → 对目标造成 Damage 伤害 → 获得 1 层[gold]残渣[/gold] → 继续循环。
/// 直到抽牌堆顶不是魂灵卡或抽牌堆为空。
/// 升级：变为 2 费。
/// （一代还有 Scry N；二代无 Scry API，暂时省略。Phase D 再补。）
/// </summary>
[Pool(typeof(LilyCardPool))]
public class BlackWitchElaine : LilyCard
{
    public override bool HasSpiritTag => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(1m, ValueProp.Move)
    };

    public BlackWitchElaine() : base(3, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;

        var creature = base.Owner.Creature;
        var player = base.Owner;

        // 安全上限：最多循环 50 次，防止死循环
        for (int i = 0; i < 50; i++)
        {
            if (!cardPlay.Target.IsAlive) break;

            var drawPile = PileType.Draw.GetPile(player);
            var topCard = drawPile.Cards.FirstOrDefault();
            if (topCard == null) break;

            // 判断是否为魂灵牌
            if (topCard is not LilyCard lily || !lily.HasSpiritTag) break;

            // 1. 把它移到手牌
            await CardPileCmd.Add(topCard, PileType.Hand);

            // 2. 造成伤害
            await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
                .FromCard(this)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);

            // 3. 获得 1 点残渣
            await PowerCmd.Apply<ResiduePower>(creature, 1m, creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
