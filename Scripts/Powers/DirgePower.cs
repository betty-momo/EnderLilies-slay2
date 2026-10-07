using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace EnderLilies.Scripts.Powers;

public class DirgePower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        LilyKeywordHoverTips.FromDescription(Description);

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented
            || creature.Side == base.Owner.Side
            || base.Owner.IsDead
            || base.Amount <= 0)
        {
            return;
        }

        decimal block = creature.MaxHp * base.Amount;
        if (block <= 0m) return;

        Flash();
        await CreatureCmd.GainBlock(base.Owner, block, ValueProp.Unpowered, null);
    }
}
