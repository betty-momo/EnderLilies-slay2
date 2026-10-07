using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Powers;

public class SoulPrisonPower : ModPowerTemplate
{
    private int _filthPerTurn = 2;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("FilthPerTurn", 2m)
    };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    public int FilthPerTurn
    {
        get => _filthPerTurn;
        set
        {
            AssertMutable();
            _filthPerTurn = value;
            if (base.DynamicVars.TryGetValue("FilthPerTurn", out var filthPerTurn))
            {
                filthPerTurn.BaseValue = value;
            }
            InvokeDisplayAmountChanged();
        }
    }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target != base.Owner) return 1m;
        if (dealer == null || dealer == base.Owner) return 1m;
        if (!props.IsPoweredAttack()) return 1m;
        if ((dealer.GetPower<FilthPower>()?.Amount ?? 0) <= 0) return 1m;

        return 1m - base.Amount / 100m;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != base.Owner.Side) return;
        if (_filthPerTurn <= 0) return;

        Flash();
        foreach (var enemy in base.Owner.CombatState!.HittableEnemies.ToList())
        {
            if (enemy == null || !enemy.IsAlive) continue;
            await LilyCombatMechanics.ApplyFilth(enemy, _filthPerTurn, base.Owner, null, choiceContext);
        }
    }
}
