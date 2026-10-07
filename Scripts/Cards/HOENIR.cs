using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Config;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Cards;

public class Hoenir : LilyCard
{
    public override bool IsGuardianCard => true;
    public override string? CustomPortraitPath => LilyAssetPaths.CardPortrait("HOENIR");

    protected override IEnumerable<IHoverTip> RelatedCardHoverTips => new[]
    {
        HoverTipFactory.FromCard<HoenirKnife>(base.IsUpgraded),
        HoverTipFactory.FromCard<HoenirKnifePlus>()
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[]
    {
        CardKeyword.Exhaust
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("KnifeHits", 2m)
    };

    public Hoenir() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.None)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (base.Owner == null) return;

        await GuardianSummonHelper.EnsureGuardianSlots(choiceContext, base.Owner);
        var orb = (HoenirOrb)ModelDb.Orb<HoenirOrb>().ToMutable();
        orb.KnifeHits = base.DynamicVars["KnifeHits"].IntValue;
        await OrbCmd.Channel(choiceContext, orb, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["KnifeHits"].UpgradeValueBy(1m);
    }
}
