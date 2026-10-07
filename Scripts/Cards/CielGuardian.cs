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

/// <summary>
/// 瑗垮埄浜氾細瀹堟姢鑰呭崱鐗屻€傛墦鍑哄悗鍦ㄥゥ涔夋Ы涓彫鍞よタ鍒╀簹瀹堟姢鑰呫€?/// 鍗囩骇锛氳鍔?+1锛堟瘡鍥炲悎缁欎簣鐨刐gold]瑕嗙敳[/gold]锛夛紝濂ヤ箟浼ゅ +2銆?/// </summary>
public class CielGuardian : LilyCard
{
    public override bool IsGuardianCard => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[]
    {
        CardKeyword.Exhaust
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Passive", 2m),
        new DynamicVar("Evoke", 8m)
    };

    public CielGuardian() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.None)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (base.Owner == null) return;

        await GuardianSummonHelper.EnsureGuardianSlots(choiceContext, base.Owner);
        var orb = (CielGuardianOrb)ModelDb.Orb<CielGuardianOrb>().ToMutable();
        orb.PassiveAmount = base.DynamicVars["Passive"].IntValue;
        orb.EvokeAmount = base.DynamicVars["Evoke"].IntValue;
        await OrbCmd.Channel(choiceContext, orb, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Passive"].UpgradeValueBy(1m);
        base.DynamicVars["Evoke"].UpgradeValueBy(2m);
    }
}
