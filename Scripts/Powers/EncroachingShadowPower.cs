using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace EnderLilies.Scripts.Powers;

public class EncroachingShadowPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != base.Owner.Side) return;
        if (base.Amount <= 0) return;

        var enemies = combatState.HittableEnemies.Where(e => e != null && e.IsAlive).ToList();
        if (enemies.Count == 0) return;

        var target = base.Owner.Player?.RunState.Rng.CombatTargets.NextItem(enemies);
        if (target == null) return;

        Flash();
        await LilyCombatMechanics.ApplyFilth(target, base.Amount, base.Owner, null);
    }
}
