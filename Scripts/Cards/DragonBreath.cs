using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 腐龙之息：1 费 / 罕见 / 技能 / 自身。
/// 给自己施加[gold]腐龙之息[/gold]：本回合对敌人造成未被格挡伤害时，给目标等量[gold]污秽[/gold]。
/// 升级：变为 0 费。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class DragonBreath : LilyCard
{
    public DragonBreath() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DragonBreathPower>(base.Owner.Creature, 1m, base.Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
