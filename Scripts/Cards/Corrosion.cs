using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 腐蚀：1 费 / 罕见 / 攻击 / 全体敌人，[gold]消耗[/gold]。
/// 对每个敌人造成等同于其[gold]污秽[/gold]层数的伤害。
/// 升级：取消[gold]消耗[/gold]。
/// 注：原名 CorrosionCard，短 ID 是 "Corrosion"。这里用 Corrosion 作为类名以匹配本地化 key。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class Corrosion : LilyCard
{
    // 初始带消耗
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        IsUpgraded
            ? System.Array.Empty<CardKeyword>()
            : new[] { CardKeyword.Exhaust };

    public Corrosion() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 遍历所有可受击敌人；对每个，伤害 = 其污秽层数（Thorns-like：忽略力量加成）
        foreach (var enemy in base.CombatState!.HittableEnemies.ToList())
        {
            if (enemy == null || !enemy.IsAlive) continue;
            int filth = enemy.GetPower<FilthPower>()?.Amount ?? 0;
            if (filth <= 0) continue;

            await CreatureCmd.Damage(
                choiceContext,
                enemy,
                filth,
                ValueProp.Unpowered | ValueProp.Move,
                base.Owner.Creature,
                this);
        }
    }

    // 升级即"去掉消耗"（通过 CanonicalKeywords 的 IsUpgraded 分支实现，这里不需要额外操作）
    protected override void OnUpgrade() { }
}
