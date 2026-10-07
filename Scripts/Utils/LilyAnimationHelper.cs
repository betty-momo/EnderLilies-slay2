using EnderLilies.Scripts;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Vfx;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Utils;
public static class LilyAnimationHelper
{
    /// <summary>
    /// 根据卡牌类型推断要播放的动画名。可被外部复用（例如手动触发其它动画来源）。
    /// </summary>
    public static string AnimNameFor(CardType type) => type switch
    {
        CardType.Attack => "ATTACKS/attack_SP/attack_SP_5060",
        CardType.Skill  => "EVENTS/event_pain",
        CardType.Power  => "EVENTS/event_pain",
        _ => "locomotion/idle"
    };
    
    public static void PlayForCardPlay(CardModel card, CardPlay cardPlay)
    {
        if (card == null) return;

        Creature? creature = card.Owner?.Creature;
        if (creature == null) return;
        if (creature.Player?.Character is not LilyCharacter) return;

        string animName = AnimNameFor(card.Type);
        Creature? target = cardPlay.Target;
        SpineHelper.PlayLilyAnim(creature, animName, false, target);

        if (card.Type == CardType.Attack)
        {
            GuardianFormationManager.PlayBlackKnightOwnerAnimation(creature.Player, BlackKnightOwnerAnimationTrigger.Attack);
        }
        else if (card.GainsBlock)
        {
            GuardianFormationManager.PlayBlackKnightOwnerAnimation(creature.Player, BlackKnightOwnerAnimationTrigger.Defend);
        }
    }
}
