using BaseLib.Config;

namespace EnderLilies.Scripts.Config;

public enum LilyVisualSet
{
    Lily,
    Alternate
}

[ConfigHoverTipsByDefault]
public sealed class LilyModConfig : SimpleModConfig
{
    [ConfigSection("AudioAndInput")]
    public static bool ReplaceMusic { get; set; } = true;

    public static bool ReplaceCursor { get; set; } = true;

    [ConfigSection("VisualSets")]
    public static LilyVisualSet CardArtSet { get; set; } = LilyVisualSet.Lily;

    public static LilyVisualSet CardFrameSet { get; set; } = LilyVisualSet.Lily;

    public static LilyVisualSet EnergyOrbSet { get; set; } = LilyVisualSet.Lily;
}
