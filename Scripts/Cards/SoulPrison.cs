using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public class SoulPrison : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<SoulPrisonPower>(20m),
        new DynamicVar("Filth", 2m)
    };

    public SoulPrison() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        int filthPerTurn = creature.GetPower<SoulPrisonPower>()?.FilthPerTurn ?? 0;
        var power = await PowerCmd.Apply<SoulPrisonPower>(creature, base.DynamicVars["SoulPrisonPower"].IntValue, creature, this);

        if (power != null)
        {
            power.FilthPerTurn = filthPerTurn + base.DynamicVars["Filth"].IntValue;
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["SoulPrisonPower"].UpgradeValueBy(10m);
    }
}
