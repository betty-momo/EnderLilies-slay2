using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 残骸裹身：2 费 / 普通 / 技能 / 自身。
/// 获得 18 点格挡；往抽牌堆随机插入 1 张[gold]污染[/gold]。
/// 升级：+3 格挡。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class RemainsWrap : LilyCard
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(18m, ValueProp.Move)
    };

    public RemainsWrap() : base(2, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 1. 获得大量格挡
        await CreatureCmd.GainBlock(base.Owner.Creature, base.DynamicVars.Block, cardPlay);

        // 2. 往抽牌堆随机插入一张污染
        var contam = base.CombatState!.CreateCard<Contamination>(base.Owner!);
        await CardPileCmd.AddGeneratedCardToCombat(contam, PileType.Draw, addedByPlayer: true, CardPilePosition.Random);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Block.UpgradeValueBy(3m);
    }
}
