using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Cards;

public class ThingsOnceLost : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public ThingsOnceLost() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        var residue = creature.GetPower<ResiduePower>();
        if (residue == null || residue.Amount <= 0) return;

        int amount = residue.Amount;
        LilyCombatMechanics.RecordResidueSpent(base.Owner, amount);
        await PowerCmd.Remove(residue);
        await CreatureCmd.Heal(creature, amount);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
