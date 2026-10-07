using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Cards;

public class Siegrid : LilyCard
{
    public override bool IsGuardianCard => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[]
    {
        CardKeyword.Exhaust
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Multiplier", 3m),
        new DynamicVar("CostReduction", 0m)
    };

    public Siegrid() : base(1, CardType.Skill, CardRarity.Common, TargetType.None)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (base.Owner == null) return;

        await GuardianSummonHelper.EnsureGuardianSlots(choiceContext, base.Owner);
        var orb = (SiegridOrb)ModelDb.Orb<SiegridOrb>().ToMutable();
        orb.EvokeMultiplier = base.DynamicVars["Multiplier"].IntValue;
        orb.GeneratedCardCostReduction = base.DynamicVars["CostReduction"].IntValue;
        await OrbCmd.Channel(choiceContext, orb, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Multiplier"].UpgradeValueBy(1m);
        base.DynamicVars["CostReduction"].UpgradeValueBy(1m);
    }
}
