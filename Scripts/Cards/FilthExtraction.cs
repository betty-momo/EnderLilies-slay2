using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 姹＄Ы钀冨彇锛? 璐?/ 缃曡 / 鎶€鑳?/ 鎸囧畾鐩爣銆?/// 鐩爣姣忔湁 5 灞傛薄绉斤紝鑾峰緱 1 鐐硅兘閲忥紝鏈€澶?2 鐐广€?/// 鍗囩骇锛氭渶澶?2 -> 3 鐐硅兘閲忋€?/// </summary>
public class FilthExtraction : LilyCard
{
    private const int FilthPerEnergy = 5;
    private const int BaseMaxEnergy = 2;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new EnergyVar(1)
    };

    public FilthExtraction() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var owner = base.Owner;
        var creature = owner?.Creature;
        var target = cardPlay.Target;
        if (owner == null || creature == null || target == null) return;

        var filthPower = target.GetPower<FilthPower>();
        int currentFilth = filthPower?.Amount ?? 0;
        if (currentFilth <= 0) return;

        int maxEnergy = BaseMaxEnergy + (IsUpgraded ? 1 : 0);
        int energyFromFilth = currentFilth / FilthPerEnergy;
        int energyGain = Math.Min(energyFromFilth, maxEnergy);
        if (energyGain <= 0) return;

        await PlayerCmd.GainEnergy(energyGain, owner);
    }

    protected override void OnUpgrade()
    {
    }
}
