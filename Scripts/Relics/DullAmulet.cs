using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.RestSite;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Utils;

namespace EnderLilies.Scripts.Relics;

public class DullAmulet : ModRelicTemplate
{
    private const int FilthPerUnblockedHit = 1;
    private const int ResiduePerRemainingEnergy = 2;

    private static readonly SavedAttachedState<DullAmulet, int> SavedErosionField =
        new("saved_erosion", () => 0);

    private static readonly SavedAttachedState<DullAmulet, int> SavedUltimateGaugeField =
        new("saved_ultimate_gauge", () => 0);

    public int SavedErosion
    {
        get => SavedErosionField[this];
        set
        {
            AssertMutable();
            SavedErosionField[this] = value;
        }
    }

    public int SavedUltimateGauge
    {
        get => SavedUltimateGaugeField[this];
        set
        {
            AssertMutable();
            SavedUltimateGaugeField[this] = value;
        }
    }

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override string CustomIconPath => "res://EnderLilies/images/relics/DullAmulet.png";
    public override string CustomIconOutlinePath => "res://EnderLilies/images/relics/DullAmulet.png";
    public override string CustomBigIconPath => "res://EnderLilies/images/relics/DullAmulet.png";

    public void SetSavedErosion(int value)
    {
        SavedErosion = Math.Clamp(value, 0, ErosionManager.MaxErosion);
    }

    public void SetSavedUltimateGauge(int value)
    {
        SavedUltimateGauge = Math.Clamp(value, 0, UltimateManager.MaxGauge);
    }

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        Creature ownerCreature = base.Owner.Creature;
        if (dealer != ownerCreature) return;
        if (result.UnblockedDamage <= 0) return;

        Flash(new[] { target });
        await LilyCombatMechanics.ApplyFilth(target, FilthPerUnblockedHit, ownerCreature, cardSource, choiceContext);
    }

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        Creature ownerCreature = base.Owner.Creature;
        if (side != ownerCreature.Side) return;

        int remainingEnergy = base.Owner.PlayerCombatState?.Energy ?? 0;
        if (remainingEnergy <= 0) return;

        Flash();
        await LilyCombatMechanics.ApplyResidue(
            ownerCreature,
            remainingEnergy * ResiduePerRemainingEnergy,
            ownerCreature,
            null);
    }

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != base.Owner) return false;

        options.Add(new PurifyRestSiteOption(player));
        return true;
    }

    public override async Task BeforeCombatStart()
    {
        Player owner = base.Owner;
        Creature creature = owner.Creature;
        ErosionManager.RestorePersistedErosion(owner, force: true);
        UltimateManager.RestorePersistedGauge(owner, force: true);
        await ErosionManager.ApplyErosionAtCombatStart(creature);
    }
}
