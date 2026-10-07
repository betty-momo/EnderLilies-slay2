using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace EnderLilies.Scripts.Powers;

public class RainOfDeathPower : ModPowerTemplate
{
    private const int MaxFilthPerCreature = 50;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player) return;

        Flash();

        foreach (var player in combatState.PlayerCreatures)
        {
            if (player == null || !player.IsAlive) continue;
            await LilyCombatMechanics.ApplyFilth(player, CalculateFilth(player), base.Owner, null);
        }

        foreach (var enemy in combatState.HittableEnemies)
        {
            if (enemy == null || !enemy.IsAlive) continue;
            await LilyCombatMechanics.ApplyFilth(enemy, CalculateFilth(enemy), base.Owner, null);
        }
    }

    private static int CalculateFilth(Creature creature)
    {
        return Math.Min(MaxFilthPerCreature, Math.Max(1, creature.MaxHp / 10));
    }
}
