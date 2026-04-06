using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

[Pool(typeof(LilyCardPool))] // 记得换成你自己的莉莉卡池
public class LilyDefend : LilyCard
{
    // 告诉引擎这是张防御牌
    public override bool GainsBlock => true;

    protected override HashSet<CardTag> CanonicalTags => new HashSet<CardTag> { CardTag.Defend };
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(5m, ValueProp.Move)];

    public LilyDefend() : base(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
    {
    }

    // 实现基类要求的 OnPlayEffect
    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 调用官方防御逻辑：给主人加格挡
        await CreatureCmd.GainBlock(base.Owner.Creature, base.DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Block.UpgradeValueBy(3m);
    }
}