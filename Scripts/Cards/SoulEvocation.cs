using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 唤魂：0 费 / 罕见 / 能力 / 自身。
/// 获得 Magic 层[gold]唤魂[/gold]：每当一张[gold]魂灵[/gold]牌被[gold]残渣[/gold]强化时，抽 Magic 张牌。
/// 升级：1 → 2。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class SoulEvocation : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<SoulEvocationPower>(1m)
    };

    public SoulEvocation() : base(0, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int magic = base.DynamicVars["SoulEvocationPower"].IntValue;
        if (magic <= 0) return;

        var creature = base.Owner.Creature;
        await PowerCmd.Apply<SoulEvocationPower>(creature, magic, creature, this);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["SoulEvocationPower"].UpgradeValueBy(1m);
    }
}
