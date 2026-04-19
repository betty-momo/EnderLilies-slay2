using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Commands;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 魔女的智慧：1 费 / 罕见 / 技能 / 自身。
/// 预见 N（查看抽牌堆顶 N 张，选择任意数量弃置）→ 抽 1 张牌。
/// 升级：变为 0 费。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class WitchWisdom : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new CardsVar(2)
    };

    public WitchWisdom() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int scryAmount = base.DynamicVars.Cards.IntValue;
        await ScryCmd.Scry(choiceContext, base.Owner, scryAmount);
        await CardPileCmd.Draw(choiceContext, 1, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
