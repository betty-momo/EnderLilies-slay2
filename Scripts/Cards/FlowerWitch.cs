using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 鑺变箣榄斿コ锛? 璐?/ 缃曡 / 鎶€鑳?/ 鑷韩 鈥?[gold]榄傜伒[/gold]銆?/// 缁欒嚜宸辨柦鍔?FlowerWitchPower锛氭湰鍥炲悎姣忔墦鍑轰竴寮犳敾鍑伙紝瀵规墍鏈夋晫浜洪€犳垚 Damage 浼ゅ + 鑾峰緱 Residue 灞俒gold]娈嬫福[/gold]銆?/// 鍗囩骇锛氭瘡娆¤幏寰楃殑娈嬫福 1 鈫?2銆?/// 娈嬫福鍙寮?Damage锛堟敾鍑婚儴鍒嗭級锛屼笉澧炲己 Residue 鏁伴噺銆?/// </summary>
public class FlowerWitch : LilyCard
{
    public override bool HasSpiritTag => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(2m, ValueProp.Unpowered),
        new DynamicVar("Residue", 1m)
    };

    public FlowerWitch() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int residue = base.DynamicVars["Residue"].IntValue;
        int dmg = base.DynamicVars.Damage.IntValue;

        var creature = base.Owner.Creature;
        var power = await PowerCmd.Apply<FlowerWitchPower>(creature, residue, creature, this);
        if (power != null)
        {
            power.DamagePerTrigger = dmg;
        }
    }

    protected override void OnApplyResidue(int amount)
    {
        ReinforceDynamicVar("Damage", amount);
        ReinforceDynamicVar("Residue", amount);
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
