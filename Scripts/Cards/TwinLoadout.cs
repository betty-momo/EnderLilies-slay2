using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Cards;

public class TwinLoadout : LilyCard
{
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        IsUpgraded ? new[] { CardKeyword.Exhaust } : new[] { CardKeyword.Exhaust, CardKeyword.Ethereal };

    public TwinLoadout() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var source = base.Owner?.Creature;
        var combatState = base.CombatState;
        if (source == null || combatState == null) return;

        var buffs = source.Powers
            .Where(IsShareableBuff)
            .Select(power => (power.Id, power.Amount))
            .ToList();
        if (buffs.Count == 0) return;

        foreach (var target in combatState.PlayerCreatures.Where(c => c.IsAlive))
        {
            foreach (var buff in buffs)
            {
                var copy = ModelDb.GetById<PowerModel>(buff.Id).ToMutable();
                await PowerCmd.Apply(choiceContext, copy, target, buff.Amount, source, this);
            }
        }
    }

    private static bool IsShareableBuff(PowerModel power)
    {
        return power.Amount > 0 && power.TypeForCurrentAmount == PowerType.Buff;
    }

    protected override void OnUpgrade()
    {
        base.RemoveKeyword(CardKeyword.Ethereal);
    }
}
