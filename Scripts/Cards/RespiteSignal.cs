using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public class RespiteSignal : LilyCard
{
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new("Filth", 1m)
    };

    public RespiteSignal() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyAlly)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target?.Player == null) return;

        await PowerCmd.Apply<RespiteSignalPower>(target, base.DynamicVars["Filth"].IntValue, base.Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        _ = Keywords;
        RemoveKeyword(CardKeyword.Exhaust);
        AddKeyword(CardKeyword.Retain);
    }
}
