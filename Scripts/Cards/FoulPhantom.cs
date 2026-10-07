using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;
public class FoulPhantom : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<FilthPower>(10m),
        new CardsVar(3),
        new EnergyVar(1)
    };

    public FoulPhantom() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null || creature.Player == null) return;

        int draws = base.DynamicVars.Cards.IntValue;

        await PowerCmd.Apply<FilthPower>(creature, base.DynamicVars["FilthPower"].IntValue, creature, this);
        await LilyCombatMechanics.ApplyResidue(creature, draws, creature, this);
        await PlayerCmd.GainEnergy(base.DynamicVars.Energy.IntValue, base.Owner!);
        await CardPileCmd.Draw(choiceContext, draws, base.Owner!);
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
