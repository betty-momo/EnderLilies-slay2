using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 虚假的黎明：1 费 / 罕见 / 技能 / 自身。
/// 给自己施加[gold]虚假的黎明[/gold]：本回合所受未被格挡的攻击伤害转化为等量[gold]污秽[/gold]施加到自身。
/// 升级：获得[gold]固有[/gold]（Innate）。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class FalseDawn : LilyCard
{
    public FalseDawn() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FalseDawnPower>(base.Owner.Creature, 1m, base.Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}
