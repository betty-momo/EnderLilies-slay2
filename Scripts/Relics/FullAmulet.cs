using System.Collections.Generic;
using BaseLib.Abstracts;
using BaseLib.Utils;
using EnderLilis.Scripts.Character;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Relics;

// ============================================================================
// FullAmulet —— 对应一代 FullAmulet.java
// ============================================================================
//
// 一代定义：RelicTier.SPECIAL, LandingSound.MAGICAL，纯"纪念品"无机制。
// 获取途径：火堆净化侵蚀 ≥ 60 时，DullAmulet 被替换为 FullAmulet。
//
// 二代适配：
//   - RelicRarity.Event —— 二代 enum 没有 Special，Event 语义最接近
//     （Event 稀有度不会从普通奖励池生成，只能通过事件/脚本发放）
//   - [Pool(typeof(LilyRelicPool))] —— BaseLib 要求所有 CustomRelicModel 必须
//     标注 PoolAttribute，否则 autoAdd 会抛异常。因 Rarity=Event 所以不会进
//     普通奖励池；玩家唯一获取途径仍是 PurifyRestSiteOption 触发 RelicCmd.Replace
//   - 无机制逻辑 —— 纯"最终奖励"图标，体现"完全清除侵蚀"的成就
// ============================================================================

[Pool(typeof(LilyRelicPool))]
public class FullAmulet : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event;

    public override string PackedIconPath => "res://EnderLilies/images/relics/FullAmulet.png";
    protected override string PackedIconOutlinePath => "res://EnderLilies/images/relics/FullAmulet.png";
    protected override string BigIconPath => "res://EnderLilies/images/relics/FullAmulet.png";

    // 无 DynamicVar —— 没有描述里的占位符需要填
    protected override IEnumerable<DynamicVar> CanonicalVars => System.Array.Empty<DynamicVar>();
}
