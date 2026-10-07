using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class RestingPlace : LilyCard
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(7m, ValueProp.Move),
        new DynamicVar("ExtraBlock", 4m)
    };

    public RestingPlace() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override bool ShouldGlowGoldInternal
    {
        get
        {
            var creature = base.Owner?.Creature;
            return creature != null && (creature.GetPower<FilthPower>()?.Amount ?? 0) <= 0;
        }
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner.Creature;
        decimal block = base.DynamicVars.Block.BaseValue;
        if ((creature.GetPower<FilthPower>()?.Amount ?? 0) <= 0)
        {
            block += base.DynamicVars["ExtraBlock"].BaseValue;
        }

        await CreatureCmd.GainBlock(creature, block, ValueProp.Move, cardPlay);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Block.UpgradeValueBy(2m);
        base.DynamicVars["ExtraBlock"].UpgradeValueBy(2m);
    }
}
