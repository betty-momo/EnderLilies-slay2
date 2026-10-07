using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class Corrosion : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        IsUpgraded
            ? System.Array.Empty<CardKeyword>()
            : new[] { CardKeyword.Exhaust };

    public Corrosion() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override bool ShouldGlowGoldInternal =>
        base.CombatState?.HittableEnemies.Any(e =>
            e != null
            && e.IsAlive
            && (e.GetPower<FilthPower>()?.Amount ?? 0) > 0) ?? false;

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        LilyAnimationHelper.StartCardAttackAnimation(this);
        // 閬嶅巻鎵€鏈夊彲鍙楀嚮鏁屼汉锛涘姣忎釜锛屼激瀹?= 鍏舵薄绉藉眰鏁帮紙Thorns-like锛氬拷鐣ュ姏閲忓姞鎴愶級
        foreach (var enemy in base.CombatState!.HittableEnemies.ToList())
        {
            if (enemy == null || !enemy.IsAlive) continue;
            int filth = enemy.GetPower<FilthPower>()?.Amount ?? 0;
            if (filth <= 0) continue;

            await CreatureCmd.Damage(
                choiceContext,
                enemy,
                filth,
                ValueProp.Unpowered | ValueProp.Move,
                this,
                cardPlay);
        }
    }

    // 鍗囩骇鍗?鍘绘帀娑堣€?锛堥€氳繃 CanonicalKeywords 鐨?IsUpgraded 鍒嗘敮瀹炵幇锛岃繖閲屼笉闇€瑕侀澶栨搷浣滐級
    protected override void OnUpgrade()
    {
        _ = Keywords;
        RemoveKeyword(CardKeyword.Exhaust);
    }
}
