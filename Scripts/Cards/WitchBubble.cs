using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 榄斿コ鐨勬场娌細2 璐?/ 绋€鏈?/ 鑳藉姏 / 鑷韩銆?/// 鑾峰緱 1 灞俒gold]鏃犲疄浣揫/gold] + Dexterity 灞俒gold]鏁忔嵎[/gold]銆?/// 鍗囩骇锛?1 鏁忔嵎銆?/// </summary>
public class WitchBubble : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<DexterityPower>(1m),
        new PowerVar<IntangiblePower>(1m)
    };

    public WitchBubble() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner.Creature;
        await PowerCmd.Apply<IntangiblePower>(creature, base.DynamicVars["IntangiblePower"].BaseValue, creature, this);
        await PowerCmd.Apply<DexterityPower>(creature, base.DynamicVars.Dexterity.BaseValue, creature, this);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Dexterity.UpgradeValueBy(1m);
    }
}
