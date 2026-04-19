using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// Ciel 处刑：1 费 / 罕见 / 技能 / 无目标，[gold]消耗[/gold]。
/// 若自身有[gold]残渣[/gold] R（且手牌存在[gold]魂灵[/gold]牌）：随机选一张魂灵牌
/// 强化数值 +R（不消耗残渣），立即免费打出。
/// 若残渣 < 2 → 生成一张[gold]Ciel 庇护[/gold]到手牌。
/// 升级：无数值升级（占位）。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class CielPunishment : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public CielPunishment() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.None)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner.Creature;
        var residue = creature.GetPower<ResiduePower>();
        int residueAmount = residue?.Amount ?? 0;

        // 1. 若残渣 > 0 且手牌有魂灵牌 → 随机强化 + 自动打出
        if (residueAmount > 0)
        {
            var hand = PileType.Hand.GetPile(base.Owner);
            var spirits = hand.Cards
                .OfType<LilyCard>()
                .Where(c => c.HasSpiritTag)
                .ToList();

            if (spirits.Count > 0)
            {
                var picked = base.Owner.RunState.Rng.CombatCardSelection.NextItem(spirits);
                if (picked != null)
                {
                    // 不消耗残渣的"原始强化"（一代直接改 baseDamage/baseBlock/baseMagicNumber，
                    // 不调 applyResidue → residueBonus 仍为 0 → 卡牌打出时仍能触发获得残渣）
                    picked.RawReinforce(residueAmount);

                    // 选定自动打出的目标：攻击牌则取一个随机敌人
                    var target = picked.TargetType == TargetType.AnyEnemy
                        ? base.Owner.RunState.Rng.CombatTargets.NextItem(base.CombatState!.HittableEnemies)
                        : null;

                    await CardCmd.AutoPlay(choiceContext, picked, target);
                }
            }
        }

        // 2. 若残渣 < 2 → 生成一张 Ciel 庇护到手牌（同步升级）
        if (residueAmount < 2)
        {
            var protection = base.CombatState!.CreateCard<CielProtection>(base.Owner!);
            if (base.IsUpgraded)
            {
                CardCmd.Upgrade(protection);
            }
            await CardPileCmd.AddGeneratedCardToCombat(protection, PileType.Hand, addedByPlayer: true);
        }
    }

    protected override void OnUpgrade()
    {
        // 一代也只是升级文本。此处保持原样，保留升级占位（例如升级后 Ciel 庇护也随之升级）
    }
}
