using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Utils;

namespace EnderLilies.Scripts.Relics;

// ============================================================================
// FullAmulet - final purified amulet reward.
//
// Event-rarity relic granted by the purify rest-site flow after Erosion reaches
// the final threshold. Runtime state is stored through Ritsu SavedAttachedState.
// ============================================================================
public class FullAmulet : ModRelicTemplate
{
    private static readonly SavedAttachedState<FullAmulet, int> SavedErosionField =
        new("saved_erosion", () => 0);

    private static readonly SavedAttachedState<FullAmulet, int> SavedUltimateGaugeField =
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

    public override RelicRarity Rarity => RelicRarity.Event;

    public override string CustomIconPath => "res://EnderLilies/images/relics/DullAmulet_p.png";
    public override string CustomIconOutlinePath => "res://EnderLilies/images/relics/DullAmulet_p.png";
    public override string CustomBigIconPath => "res://EnderLilies/images/relics/DullAmulet_p.png";
    // No DynamicVars are used by the relic description.
    protected override IEnumerable<DynamicVar> CanonicalVars => System.Array.Empty<DynamicVar>();

    public void SetSavedErosion(int value)
    {
        SavedErosion = Math.Clamp(value, 0, ErosionManager.MaxErosion);
    }

    public void SetSavedUltimateGauge(int value)
    {
        SavedUltimateGauge = Math.Clamp(value, 0, UltimateManager.MaxGauge);
    }

    public override Task BeforeCombatStart()
    {
        ErosionManager.RestorePersistedErosion(base.Owner, force: true);
        UltimateManager.RestorePersistedGauge(base.Owner, force: true);
        return Task.CompletedTask;
    }
}
