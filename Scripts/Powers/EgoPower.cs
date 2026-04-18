using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 本我：纯标记 Buff，本身无行为。
/// 将来 ResiduePower 回合开始处理残渣时，会检查主人是否有本 Power：
/// 若有 → 打开选卡界面让玩家手动选择要强化的魂灵卡；
/// 若无 → 维持随机挑选的默认行为。
/// 手动选卡 UI 尚未接入（Phase D），当前阶段此 Power 存在但暂无实际效果。
/// </summary>
public class EgoPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override bool IsVisibleInternal => true;
}
