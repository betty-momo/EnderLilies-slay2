using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Cards;

public class Julius : LilyCard
{
    public override bool IsGuardianCard => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[]
    {
        CardKeyword.Exhaust
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Evoke", 20m)
    };

    public Julius() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.None)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (base.Owner == null) return;

        await GuardianSummonHelper.EnsureGuardianSlots(choiceContext, base.Owner);
        var orb = (JuliusOrb)ModelDb.Orb<JuliusOrb>().ToMutable();
        orb.EvokeDamage = base.DynamicVars["Evoke"].IntValue;
        await OrbCmd.Channel(choiceContext, orb, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Evoke"].UpgradeValueBy(5m);
    }
}
