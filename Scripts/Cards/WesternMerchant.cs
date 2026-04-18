using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 西方商人：1 费 / 罕见 / 能力 / 自身 — 魂灵卡。
/// 给自己施加 WesternMerchantPower：回合结束时 3 次随机敌人造成 Amount 点伤害，
/// Amount = 本卡的 Damage（可被残渣提升）。
/// 升级：+1 伤害。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class WesternMerchant : LilyCard
{
    public override bool HasSpiritTag => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(1m, ValueProp.Unpowered)
    };

    public WesternMerchant() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int dmg = base.DynamicVars.Damage.IntValue;
        await PowerCmd.Apply<WesternMerchantPower>(base.Owner.Creature, dmg, base.Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(1m);
    }
}
