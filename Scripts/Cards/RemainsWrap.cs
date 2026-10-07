using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 娈嬮瑁硅韩锛? 璐?/ 鏅€?/ 鎶€鑳?/ 鑷韩銆?/// 鑾峰緱 18 鐐规牸鎸★紱寰€鎶界墝鍫嗛殢鏈烘彃鍏?1 寮燵gold]姹℃煋[/gold]銆?/// 鍗囩骇锛?3 鏍兼尅銆?/// </summary>
public class RemainsWrap : LilyCard
{
    public override bool GainsBlock => true;

    protected override IEnumerable<IHoverTip> RelatedCardHoverTips =>
        new[] { HoverTipFactory.FromCard<Contamination>() };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(18m, ValueProp.Move)
    };

    public RemainsWrap() : base(2, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 1. 鑾峰緱澶ч噺鏍兼尅
        await CreatureCmd.GainBlock(base.Owner.Creature, base.DynamicVars.Block, cardPlay);

        var contam = base.CombatState!.CreateCard<Contamination>(base.Owner!);
        await CardPileCmd.AddGeneratedCardToCombat(contam, PileType.Draw, addedByPlayer: true, CardPilePosition.Random);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Block.UpgradeValueBy(3m);
    }
}
