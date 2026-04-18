using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 魔女的泡沫：2 费 / 稀有 / 能力 / 自身。
/// 获得 1 层[gold]无实体[/gold] + Dexterity 层[gold]敏捷[/gold]。
/// 升级：+1 敏捷。
/// </summary>
[Pool(typeof(LilyCardPool))]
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
