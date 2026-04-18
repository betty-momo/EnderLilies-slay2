using System;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 死亡之雨：每次玩家回合开始时，所有角色（玩家自己 + 所有敌人）获得等同于其最大生命值 10% 的污秽（最少 1）。
/// </summary>
public class RainOfDeathPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override async Task AfterSideTurnStart(CombatSide side, CombatState combatState)
    {
        if (side != CombatSide.Player) return;

        Flash();

        // 1. 给主人自己 (MaxHp * 10%, 至少 1)
        int ownerGain = Math.Max(1, base.Owner.MaxHp / 10);
        await PowerCmd.Apply<FilthPower>(base.Owner, ownerGain, base.Owner, null);

        // 2. 给所有存活敌人
        foreach (var enemy in combatState.HittableEnemies)
        {
            if (enemy == null || !enemy.IsAlive) continue;
            int enemyGain = Math.Max(1, enemy.MaxHp / 10);
            await PowerCmd.Apply<FilthPower>(enemy, enemyGain, base.Owner, null);
        }
    }
}
