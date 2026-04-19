using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 侵蚀：战斗开始时根据 ErosionManager 的全局侵蚀度施加。
/// 每 10 点侵蚀给予主人 +1 点力量（通过施加 StrengthPower），与一代行为一致。
/// </summary>
public class ErosionPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private int _strengthGiven;

    // 初次施加时同步力量
    public override async Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        await SyncStrength();
    }

    // 被移除时收回已给予的力量
    public override async Task AfterRemoved(Creature oldOwner)
    {
        if (_strengthGiven != 0 && oldOwner != null)
        {
            await PowerCmd.Apply<StrengthPower>(oldOwner, -_strengthGiven, oldOwner, null);
            _strengthGiven = 0;
        }
    }

    /// <summary>
    /// 同步 StrengthPower 到 Amount / 10。
    /// 初次施加时由 AfterApplied 自动调用；
    /// 后续叠加（如 Contamination.AfterCardDrawn）需外部显式调用。
    /// </summary>
    public async Task SyncStrength()
    {
        int expected = base.Amount / 10;
        int diff = expected - _strengthGiven;
        if (diff != 0)
        {
            await PowerCmd.Apply<StrengthPower>(base.Owner, diff, base.Owner, null);
            _strengthGiven = expected;
            Godot.GD.Print($"[ErosionPower.SyncStrength] 力量 {_strengthGiven - diff} → {_strengthGiven} (erosion={base.Amount})");
        }
    }
}
