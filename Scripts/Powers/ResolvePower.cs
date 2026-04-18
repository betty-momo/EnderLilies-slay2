using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 决心：纯标记 Buff。由 FilthPower.AfterTurnEnd 查询 —— 有此 Power 的生物，
/// 只有在"污秽层数 ≥ 最大生命值"时才被污秽判死；否则判定线为当前生命值。
/// </summary>
public class ResolvePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
}
