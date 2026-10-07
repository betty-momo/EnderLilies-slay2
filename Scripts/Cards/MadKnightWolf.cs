using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Commands;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Cards;

public class MadKnightWolf : LilyCard
{
    public override bool IsGuardianCard => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[]
    {
        CardKeyword.Exhaust
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("MaxHp", 2m),
        new DynamicVar("StartingHp", MadKnightWolfManager.DefaultStartingHp)
    };

    public MadKnightWolf() : base(1, CardType.Skill, CardRarity.Rare, TargetType.None)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (base.Owner == null) return;

        await GuardianSummonHelper.EnsureGuardianSlots(choiceContext, base.Owner);
        int startingHp = MadKnightWolfManager.GetStartingHp(base.Owner);
        await MadKnightWolfCmd.Summon(choiceContext, base.Owner, startingHp);

        var orb = (MadKnightWolfOrb)ModelDb.Orb<MadKnightWolfOrb>().ToMutable();
        orb.MaxHpGain = base.DynamicVars["MaxHp"].IntValue;
        await OrbCmd.Channel(choiceContext, orb, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["MaxHp"].UpgradeValueBy(2m);
    }
}
