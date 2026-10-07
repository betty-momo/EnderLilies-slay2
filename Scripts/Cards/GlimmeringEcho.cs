using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Commands;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public class GlimmeringEcho : LilyCard
{
    public override bool HasSpiritTag => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Scry", 1m),
        new EnergyVar(1)
    };

    public GlimmeringEcho() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = base.Owner;
        if (player == null) return;

        int scryAmount = base.DynamicVars["Scry"].IntValue;
        var drawPile = PileType.Draw.GetPile(player);
        int count = System.Math.Min(scryAmount, drawPile.Cards.Count);
        int spiritCount = count <= 0
            ? 0
            : drawPile.Cards
                .Take(count)
                .Count(LilyCombatMechanics.IsSpiritCard);

        await ScryCmd.Scry(choiceContext, player, scryAmount);

        int energyGain = spiritCount * base.DynamicVars.Energy.IntValue;
        if (energyGain > 0)
        {
            await PlayerCmd.GainEnergy(energyGain, player);
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Energy.UpgradeValueBy(1m);
    }

    protected override void OnApplyResidue(int amount)
    {
        ReinforceDynamicVar("Scry", amount);
    }
}
