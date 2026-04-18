using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 魔女的智慧：1 费 / 罕见 / 技能 / 自身。
/// 一代为"预见 N + 抽 1"。由于二代没有内置 Scry UI，Phase B 临时简化为"抽 N+1 张牌"。
/// （TODO Phase D：改为真正的 Scry — 展示抽牌堆顶 N 张，允许选择性弃置，再抽 1。）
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
        int draw = base.DynamicVars.Cards.IntValue + 1;
        await CardPileCmd.Draw(choiceContext, draw, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
