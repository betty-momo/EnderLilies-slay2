using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.RestSite;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Utils;

namespace EnderLilies.Scripts.Relics;

public class PureAmulet : ModRelicTemplate
{
    private const int FilthOnSuccessfulBlock = 4;
    private const int FilthOnUnblockedDamage = 2;
    private const int ResidueRetainInterval = 2;

    private static readonly SavedAttachedState<PureAmulet, int> SavedErosionField =
        new("saved_erosion", () => 0);

    private static readonly SavedAttachedState<PureAmulet, int> SavedUltimateGaugeField =
        new("saved_ultimate_gauge", () => 0);

    private static readonly SavedAttachedState<PureAmulet, int> ResidueRetainTurnCounterField =
        new("residue_retain_turn_counter", () => 0);

    private static readonly SavedAttachedState<PureAmulet, bool> RetainResidueThisTurnField =
        new("retain_residue_this_turn", () => false);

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

    public int ResidueRetainTurnCounter
    {
        get => ResidueRetainTurnCounterField[this];
        set
        {
            AssertMutable();
            ResidueRetainTurnCounterField[this] = value;
        }
    }

    public bool RetainResidueThisTurn
    {
        get => RetainResidueThisTurnField[this];
        set
        {
            AssertMutable();
            RetainResidueThisTurnField[this] = value;
        }
    }

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override string CustomIconPath => "res://EnderLilies/images/relics/DullAmulet_p.png";
    public override string CustomIconOutlinePath => "res://EnderLilies/images/relics/DullAmulet_p.png";
    public override string CustomBigIconPath => "res://EnderLilies/images/relics/DullAmulet_p.png";

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new("BlockFilth", FilthOnSuccessfulBlock),
        new("DamageFilth", FilthOnUnblockedDamage),
        new("ResidueInterval", ResidueRetainInterval)
    };

    public void SetSavedErosion(int value)
    {
        SavedErosion = Math.Clamp(value, 0, ErosionManager.MaxErosion);
    }

    public void SetSavedUltimateGauge(int value)
    {
        SavedUltimateGauge = Math.Clamp(value, 0, UltimateManager.MaxGauge);
    }

    public bool ShouldRetainResidueThisTurn(Player player)
    {
        return player == base.Owner && RetainResidueThisTurn;
    }

    public override Task AfterObtained()
    {
        SetSavedErosion(ErosionManager.GetErosion(base.Owner));
        SetSavedUltimateGauge(UltimateManager.GetGauge(base.Owner));
        return Task.CompletedTask;
    }

    public override async Task BeforeCombatStart()
    {
        ErosionManager.RestorePersistedErosion(base.Owner, force: true);
        UltimateManager.RestorePersistedGauge(base.Owner, force: true);
        ResidueRetainTurnCounter = 0;
        RetainResidueThisTurn = false;
        base.Status = RelicStatus.Normal;
        await ErosionManager.ApplyErosionAtCombatStart(base.Owner.Creature);
    }

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != base.Owner) return false;

        options.Add(new PurifyRestSiteOption(player));
        return true;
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
        if (target.Side == ownerCreature.Side) return;
        if (result.UnblockedDamage <= 0) return;

        Flash(new[] { target });
        await LilyCombatMechanics.ApplyFilth(
            target,
            FilthOnUnblockedDamage,
            ownerCreature,
            cardSource,
            choiceContext);
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        Creature ownerCreature = base.Owner.Creature;
        if (target != ownerCreature) return;
        if (dealer == null || dealer.Side == ownerCreature.Side) return;
        if (!props.IsPoweredAttack()) return;
        if (!result.WasFullyBlocked && result.TotalDamage > 0) return;

        Flash(new[] { dealer });
        await LilyCombatMechanics.ApplyFilth(
            dealer,
            FilthOnSuccessfulBlock,
            ownerCreature,
            null,
            choiceContext);
    }

    public override Task AfterPlayerTurnStartEarly(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != base.Owner) return Task.CompletedTask;

        ResidueRetainTurnCounter = (ResidueRetainTurnCounter + 1) % ResidueRetainInterval;
        RetainResidueThisTurn = ResidueRetainTurnCounter == 0;
        base.Status = RetainResidueThisTurn ? RelicStatus.Active : RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        RetainResidueThisTurn = false;
        base.Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }
}
