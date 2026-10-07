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
public class BlackKnight : LilyCard
{
    public override bool IsGuardianCard => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[]
    {
        CardKeyword.Exhaust
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Passive", 2m),
        new DynamicVar("Evoke", 18m)
    };

    public BlackKnight() : base(1, CardType.Skill, CardRarity.Common, TargetType.None)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (base.Owner == null) return;

        await GuardianSummonHelper.EnsureGuardianSlots(choiceContext, base.Owner);
        var orb = (BlackKnightOrb)ModelDb.Orb<BlackKnightOrb>().ToMutable();
        orb.PassiveAmount = base.DynamicVars["Passive"].IntValue;
        orb.EvokeAmount = base.DynamicVars["Evoke"].IntValue;
        await OrbCmd.Channel(choiceContext, orb, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Passive"].UpgradeValueBy(1m);
        base.DynamicVars["Evoke"].UpgradeValueBy(4m);
    }
}
