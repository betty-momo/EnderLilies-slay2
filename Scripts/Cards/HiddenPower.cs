using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 闅愮涔嬪姏锛? 璐?/ 鏅€?/ 鎶€鑳?/ 鑷韩
/// 鑾峰緱 2 灞俒gold]娈嬫福[/gold]锛涚珛鍗抽殢鏈哄己鍖栫墝缁勪腑鐨勪竴寮燵gold]榄傜伒[/gold]鍗★紝寮哄寲閲?= 褰撳墠娈嬫福灞傛暟銆?/// 鍗囩骇锛?1 娈嬫福锛? 灞傦級銆?/// </summary>
public class HiddenPower : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Amount", 2m)
    };

    public HiddenPower() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        int gain = base.DynamicVars["Amount"].IntValue;

        await LilyCombatMechanics.ApplyResidue(creature, gain, creature, this);

        // 2. 绔嬪嵆寮哄寲涓€寮犻瓊鐏靛崱锛堝己鍖栭噺 = 褰撳墠娈嬫福灞傛暟锛屼笉娑堣€楋級
        await LilyCombatMechanics.ReinforceRandomSpiritCardWithCurrentResidue(
            choiceContext,
            creature.Player);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Amount"].UpgradeValueBy(1m);
    }
}
