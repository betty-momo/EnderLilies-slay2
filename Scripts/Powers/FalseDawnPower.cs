using System.Collections.Generic;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Powers;

public class FalseDawnPower : ModPowerTemplate
{
    private sealed class Data
    {
        public int PendingFilth;
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    protected override object InitInternalData()
    {
        return new Data();
    }

    public override decimal ModifyHpLostAfterOsty(
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != base.Owner) return amount;
        if (dealer == base.Owner) return amount;
        if (!props.IsPoweredAttack()) return amount;
        if (amount <= 0m) return amount;

        int converted = (int)amount;
        if (converted <= 0) return amount;

        GetInternalData<Data>().PendingFilth += converted;
        Flash();
        return 0m;
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != base.Owner) return;

        var data = GetInternalData<Data>();
        if (data.PendingFilth <= 0) return;

        int filth = data.PendingFilth;
        data.PendingFilth = 0;
        await LilyCombatMechanics.ApplyFilth(base.Owner, filth, base.Owner, null, choiceContext);
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == base.Owner.Side) return;

        if (base.Amount <= 1)
        {
            await PowerCmd.Remove(this);
        }
        else
        {
            await PowerCmd.Apply<FalseDawnPower>(base.Owner, -1, base.Owner, null);
        }
    }
}
