using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using EnderLilies.Scripts.Utils; // 确保你能引用到 SpineHelper
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Cards;

public abstract class LilyCard : CustomCardModel
{
    public override string PortraitPath => $"res://EnderLilies/images/cards/{GetType().Name}.png";

    protected LilyCard(int energyCost, CardType type, CardRarity rarity, TargetType targetType, bool shouldShowInCardLibrary = true) 
        : base(energyCost, type, rarity, targetType, shouldShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 自动播放动画
        PlayAutoAnimation();

        // 执行子类的具体效果
        await OnPlayEffect(choiceContext, cardPlay);
    }

    protected abstract Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay);

    private void PlayAutoAnimation()
    {
        // 关键修正：直接从卡牌的 Owner 属性获取对应的生物节点 (NCreature)
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        string animName = Type switch
        {
            CardType.Attack => "ATTACKS/attack_SP/attack_SP_5060",
            CardType.Skill  => "EVENTS/event_pain",
            CardType.Power  => "EVENTS/event_pain",
            _ => "locomotion/idle"
        };

        SpineHelper.PlayLilyAnim(creature, animName, false);
    }
}