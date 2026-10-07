using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public class We : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Multiplier", 1m)
    };

    public We() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override bool ShouldGlowGoldInternal
    {
        get
        {
            var creature = base.Owner?.Creature;
            return creature != null && (creature.GetPower<FilthPower>()?.Amount ?? 0) > 0;
        }
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        var selfFilth = creature.GetPower<FilthPower>();
        int filth = selfFilth?.Amount ?? 0;
        if (filth <= 0) return;

        await PowerCmd.Remove<FilthPower>(creature);

        int erosionGain = filth / 5;
        if (erosionGain > 0)
        {
            ErosionManager.AddErosion(base.Owner, erosionGain);
            await PowerCmd.Apply<ErosionPower>(creature, erosionGain, creature, this);

            var erosionPower = creature.GetPower<ErosionPower>();
            if (erosionPower != null)
            {
                await erosionPower.SyncStrength();
            }
        }

        if (cardPlay.Target != null)
        {
            int multiplier = base.DynamicVars["Multiplier"].IntValue;
            int toApply = filth * multiplier;
            if (toApply > 0)
            {
                await LilyCombatMechanics.ApplyFilth(cardPlay.Target, toApply, creature, this, choiceContext);
            }
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Multiplier"].UpgradeValueBy(1m);
    }
}
