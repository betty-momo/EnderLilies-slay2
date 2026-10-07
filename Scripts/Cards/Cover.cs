using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

public class Cover : LilyCard
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Cards", 3m),
        new DynamicVar("Block", 3m)
    };

    public Cover() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = base.Owner;
        if (player == null) return;

        int drawCount = base.DynamicVars["Cards"].IntValue;
        if (drawCount > 0)
        {
            await CardPileCmd.Draw(choiceContext, drawCount, player);
        }

        var attacks = PileType.Hand.GetPile(player).Cards
            .Where(c => c != this && c.Type == CardType.Attack)
            .ToList();

        if (attacks.Count == 0) return;

        await CardCmd.Discard(choiceContext, attacks);

        int blockPerCard = base.DynamicVars["Block"].IntValue;
        int totalBlock = attacks.Count * blockPerCard;
        if (totalBlock > 0)
        {
            await CreatureCmd.GainBlock(player.Creature, totalBlock, ValueProp.Move, cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Cards"].UpgradeValueBy(1m);
        base.DynamicVars["Block"].UpgradeValueBy(1m);
    }
}
