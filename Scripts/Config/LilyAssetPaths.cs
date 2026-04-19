using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace EnderLilies.Scripts.Config;

public static class LilyAssetPaths
{
    private const string Root = "res://EnderLilies";
    private const string CardPortraitFallback = Root + "/images/cards/LilyStrike.png";
    private const string EnergyCounterFallback = Root + "/scenes/lily_energy_counter.tscn";

    public static string CardPortrait(string cardName)
    {
        string fallback = $"{Root}/images/cards/{cardName}.png";
        string selected = LilyModConfig.CardArtSet switch
        {
            LilyVisualSet.Alternate => $"{Root}/images/cards_alt/{cardName}.png",
            _ => fallback
        };

        return ResolveExisting(selected, fallback, CardPortraitFallback);
    }

    public static string CardFrame(CardType cardType)
    {
        string fileName = cardType switch
        {
            CardType.Attack => "card_frame_attack.png",
            CardType.Power => "card_frame_power.png",
            _ => "card_frame_skill.png"
        };

        string fallback = $"{Root}/images/ui/{fileName}";
        string selected = LilyModConfig.CardFrameSet switch
        {
            LilyVisualSet.Alternate => $"{Root}/images/ui/card_frames_alt/{fileName}",
            _ => fallback
        };

        return ResolveExisting(selected, fallback);
    }

    public static string TextEnergyIconPath => ResolveExisting(
        LilyModConfig.EnergyOrbSet == LilyVisualSet.Alternate
            ? $"{Root}/images/ui/energy_icons_alt/energy_icon.png"
            : $"{Root}/images/ui/energy_icon.png",
        $"{Root}/images/ui/energy_icon.png");

    public static string BigEnergyIconPath => ResolveExisting(
        LilyModConfig.EnergyOrbSet == LilyVisualSet.Alternate
            ? $"{Root}/images/ui/energy_icons_alt/energy_icon_big.png"
            : $"{Root}/images/ui/energy_icon_big.png",
        $"{Root}/images/ui/energy_icon_big.png");

    public static string EnergyCounterPath => ResolveExisting(
        LilyModConfig.EnergyOrbSet == LilyVisualSet.Alternate
            ? $"{Root}/scenes/lily_energy_counter_alt.tscn"
            : EnergyCounterFallback,
        EnergyCounterFallback);

    public static string EnergyOrbDirectory => LilyModConfig.EnergyOrbSet == LilyVisualSet.Alternate
        && ResourceExists($"{Root}/images/ui/orb_alt/layer0.png")
            ? $"{Root}/images/ui/orb_alt/"
            : $"{Root}/images/ui/orb/";

    public static string CursorPath => ResolveExisting(
        $"{Root}/images/ui/cursor.png",
        $"{Root}/images/ui/cursor.png");

    private static string ResolveExisting(string selected, string fallback)
    {
        return ResourceExists(selected) ? selected : fallback;
    }

    private static string ResolveExisting(string selected, string fallback, string finalFallback)
    {
        if (ResourceExists(selected)) return selected;
        if (ResourceExists(fallback)) return fallback;
        return finalFallback;
    }

    private static bool ResourceExists(string path)
    {
        if (!ResourceLoader.Exists(path)) return false;
        if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return true;
        return Godot.FileAccess.FileExists(path + ".import");
    }
}
