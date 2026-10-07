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
using MegaCrit.Sts2.Core.Models.Powers;

namespace EnderLilies.Scripts.Cards;

public class BlackWitchElaine : LilyCard
{
    public override bool IsGuardianCard => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[]
    {
        CardKeyword.Exhaust
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Scry", 2m),
        new DynamicVar("Damage", 12m),
        new PowerVar<WeakPower>(3m),
        new DynamicVar("Block", 16m),
        new DynamicVar("StrengthDexterity", 2m)
    };

    public BlackWitchElaine() : base(3, CardType.Skill, CardRarity.Rare, TargetType.None)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (base.Owner == null) return;

        await GuardianSummonHelper.EnsureGuardianSlots(choiceContext, base.Owner);
        var orb = (BlackWitchElaineOrb)ModelDb.Orb<BlackWitchElaineOrb>().ToMutable();
        orb.ScryAmount = base.DynamicVars["Scry"].IntValue;
        orb.AttackDamage = base.DynamicVars["Damage"].IntValue;
        orb.WeakAmount = base.DynamicVars["WeakPower"].IntValue;
        orb.BlockAmount = base.DynamicVars["Block"].IntValue;
        orb.StrengthDexterityAmount = base.DynamicVars["StrengthDexterity"].IntValue;
        await OrbCmd.Channel(choiceContext, orb, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Scry"].UpgradeValueBy(1m);
        base.DynamicVars["Damage"].UpgradeValueBy(4m);
        base.DynamicVars["WeakPower"].UpgradeValueBy(1m);
        base.DynamicVars["Block"].UpgradeValueBy(4m);
        base.DynamicVars["StrengthDexterity"].UpgradeValueBy(1m);
    }
}
