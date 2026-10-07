using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 姝讳骸涔嬮洦锛? 璐?/ 绋€鏈?/ 鑳藉姏 / 鑷韩銆?/// 缁欒嚜宸辨柦鍔燵gold]姝讳骸涔嬮洦[/gold]锛氭瘡鍥炲悎寮€濮嬫椂鎵€鏈夌敓鐗╄幏寰楁渶澶х敓鍛藉€?10% 鐨刐gold]姹＄Ы[/gold]銆?/// 鍗囩骇锛氬彉涓?2 璐广€?/// </summary>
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
