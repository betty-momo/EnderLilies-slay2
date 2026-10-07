using System.Collections.Generic;
using STS2RitsuLib.Scaffolding.Content;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 鍞ら瓊锛氱函鏍囪鍨?Buff銆傚疄闄呮晥鏋滅敱 LilyCard.ApplyResidue 鏌ヨ姝?Power 鐨?Amount 鏉ヨЕ鍙戞娊鐗屻€?/// 鍥犳鏈?Power 涓嶉渶瑕佷换浣曠敓鍛藉懆鏈熷洖璋冦€?/// </summary>
public class SoulEvocationPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomIconPath => "res://EnderLilies/images/powers/soul_evocation.png";
    public override string CustomBigIconPath => "res://EnderLilies/images/powers/soul_evocation.png";

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);
}
