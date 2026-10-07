using System.Collections.Generic;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 鑺变箣榄斿コ锛氭湰鍥炲悎鍐咃紝姣忓綋涓讳汉鎵撳嚭涓€寮燵gold]鏀诲嚮[/gold]鐗岋紝瀵规墍鏈夋晫浜洪€犳垚 DamagePerTrigger 鐐逛激瀹筹紝
/// 骞惰幏寰?Amount 灞俒gold]娈嬫福[/gold]銆?/// DamagePerTrigger 鏄?FlowerWitch 鍗¤皟鐢?PowerCmd.Apply 鍚庨澶栬缃殑瀛楁锛堥伩鍏?Power API 鍙兘浼犱竴涓暟鍊肩殑闄愬埗锛夈€?/// 鐜╁鍥炲悎缁撴潫鏃惰嚜鍔ㄧЩ闄ゃ€?/// </summary>
public class FlowerWitchPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    private int _damagePerTrigger;

    public int DamagePerTrigger
    {
        get => _damagePerTrigger;
        set
        {
            AssertMutable();
            _damagePerTrigger = value;
            InvokeDisplayAmountChanged();
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != base.Owner) return;
        if (cardPlay.Card.Type != CardType.Attack) return;
        if (cardPlay.Card is FlowerWitch) return; // 闃叉 FlowerWitch 鏈韩瑙﹀彂鑷繁锛堣櫧鐒跺畠鏄?Skill 绫诲瀷宸茬粡鑷劧璺宠繃锛?        if (_damagePerTrigger <= 0) return;

        Flash();

        await CreatureCmd.Damage(
            context,
            base.Owner.CombatState!.HittableEnemies,
            _damagePerTrigger,
            ValueProp.Unpowered,
            base.Owner);

        if (base.Amount > 0)
        {
            await LilyCombatMechanics.ApplyResidue(base.Owner, base.Amount, base.Owner, null);
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == base.Owner.Side)
        {
            await PowerCmd.Remove(this);
        }
    }
}
