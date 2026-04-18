using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 狂骑士之狼：2 费 / 稀有 / 攻击 / 指定敌人 — [gold]魂灵[/gold]。
/// 造成 Damage × 本回合已打出的攻击牌数量 点伤害（包含本牌自身）。
/// 实际造成的（未被格挡的）伤害 / 2 转化为[gold]格挡[/gold]。
/// 升级：2 费 → 1 费。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class MadKnightWolf : LilyCard
{
    public override bool HasSpiritTag => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(2m, ValueProp.Move)
    };

    public MadKnightWolf() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;

        // 统计本回合（RoundNumber）已打出的攻击牌数量
        int attackCount = CombatManager.Instance.History.CardPlaysStarted
            .Count(e => e.HappenedThisTurn(base.CombatState)
                     && e.CardPlay.Card.Type == CardType.Attack
                     && e.CardPlay.Card.Owner.Creature == base.Owner.Creature);
        if (attackCount <= 0) attackCount = 1; // 保底：至少算这张自己

        int dmgPerHit = base.DynamicVars.Damage.IntValue;
        int totalDamage = dmgPerHit * attackCount;

        AttackCommand cmd = await DamageCmd.Attack(totalDamage)
            .FromCard(this)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        // 未被格挡伤害 / 2 → 格挡
        int actualUnblocked = cmd.Results.Sum(r => r.UnblockedDamage);
        int blockGained = actualUnblocked / 2;
        if (blockGained > 0)
        {
            await CreatureCmd.GainBlock(base.Owner.Creature, (decimal)blockGained, ValueProp.Move, cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
