using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 暗处的处刑者：2 费 / 罕见 / 攻击 / 指定敌人 — [gold]魂灵[/gold]。
/// 造成 Damage 伤害，目标获得等量[gold]污秽[/gold]，
/// 随机强化手牌中一张其他[gold]魂灵[/gold]牌（+1 残渣强化）。
/// 升级：15 → 18 伤害。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class SecretExecutor : LilyCard
{
    public override bool HasSpiritTag => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(15m, ValueProp.Move)
    };

    public SecretExecutor() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;

        // 1. 伤害
        AttackCommand cmd = await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        // 2. 给目标施加 **实际打出** 伤害等量的污秽
        // 一代 `new CorruptionPower(m, this.damage)` 的 this.damage 是 calculateCardDamage 后
        // 的动态值（含力量/易伤/Erosion Additive 等 hook 加成）。二代的等价是 DamageResult.TotalDamage
        // （被格挡 + 实际扣血）加上 OverkillDamage（超出血量的部分）—— 代表"命中前的期望伤害"。
        int filthLayers = cmd.Results.Sum(r => r.TotalDamage + r.OverkillDamage);
        if (cardPlay.Target.IsAlive && filthLayers > 0)
        {
            await PowerCmd.Apply<FilthPower>(cardPlay.Target, filthLayers, base.Owner.Creature, this);
        }

        // 3. 随机强化手牌中一张其他魂灵牌
        var hand = PileType.Hand.GetPile(base.Owner);
        var spirits = hand.Cards
            .OfType<LilyCard>()
            .Where(c => c != this && c.HasSpiritTag)
            .ToList();

        if (spirits.Count > 0)
        {
            var rng = base.Owner.RunState.Rng.CombatCardSelection;
            var picked = rng.NextItem(spirits);
            if (picked != null)
            {
                await picked.ApplyResidue(1, choiceContext);
            }
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
