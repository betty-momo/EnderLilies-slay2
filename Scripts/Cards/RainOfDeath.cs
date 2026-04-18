using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 死亡之雨：3 费 / 稀有 / 能力 / 自身。
/// 给自己施加[gold]死亡之雨[/gold]：每回合开始时所有生物获得最大生命值 10% 的[gold]污秽[/gold]。
/// 升级：变为 2 费。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class RainOfDeath : LilyCard
{
    public RainOfDeath() : base(3, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<RainOfDeathPower>(base.Owner.Creature, 1m, base.Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
