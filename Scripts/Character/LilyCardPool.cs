using EnderLilies.Scripts.Config;
using Godot;
using STS2RitsuLib.Scaffolding.Content;

namespace EnderLilies.Scripts.Pools;

public class LilyCardPool : TypeListCardPoolModel
{
    public override string EnergyColorName => "ender_lilies";
    public override string Title => "Lily";
    public override string? TextEnergyIconPath => LilyAssetPaths.TextEnergyIconPath;
    public override string? BigEnergyIconPath => LilyAssetPaths.BigEnergyIconPath;
    public override Color DeckEntryCardColor => new(0.8f, 0.7f, 1f);
    public override string CardFrameMaterialPath => "ender_lilies_frame_passthrough";
    public override bool IsColorless => false;
}
