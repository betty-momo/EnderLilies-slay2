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
/// Ciel 庇护：1 费 / 罕见 / 技能 / 自身，[gold]消耗[/gold]。
/// 每个[gold]意图攻击[/gold]的敌人 → 获得 Block 点[gold]格挡[/gold] + 1 层[gold]残渣[/gold]。
/// 若存在任一非攻击意图敌人 → 生成一张[gold]Ciel 处刑[/gold]到手牌（升级版同步升级）。
/// 升级：获得[gold]保留[/gold]（Retain）。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class CielProtection : LilyCard
{
    public override bool GainsBlock => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(5m, ValueProp.Move)
    };

    public CielProtection() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner.Creature;
        bool hasNonAttack = false;

        foreach (var enemy in base.CombatState!.HittableEnemies.ToList())
        {
            if (enemy == null || !enemy.IsAlive) continue;

            bool intendsAttack = enemy.Monster?.IntendsToAttack ?? false;
            if (intendsAttack)
            {
                await CreatureCmd.GainBlock(creature, base.DynamicVars.Block, cardPlay);
                await PowerCmd.Apply<ResiduePower>(creature, 1m, creature, this);
            }
            else
            {
                hasNonAttack = true;
            }
        }

        if (hasNonAttack)
        {
            var punishment = base.CombatState.CreateCard<CielPunishment>(base.Owner);
            if (base.IsUpgraded)
            {
                CardCmd.Upgrade(punishment);
            }
            await CardPileCmd.AddGeneratedCardToCombat(punishment, PileType.Hand, addedByPlayer: true);
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
