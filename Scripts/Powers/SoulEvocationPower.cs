using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 唤魂：纯标记型 Buff。实际效果由 LilyCard.ApplyResidue 查询此 Power 的 Amount 来触发抽牌。
/// 因此本 Power 不需要任何生命周期回调。
/// </summary>
public class SoulEvocationPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
}
