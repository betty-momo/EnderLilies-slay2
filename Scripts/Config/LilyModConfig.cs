using EnderLilies.Scripts;
using STS2RitsuLib;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils.Persistence;

namespace EnderLilies.Scripts.Config;

public enum LilyVisualSet
{
    Lily,
    Alternate
}

public sealed class LilyModSettings
{
    public bool ReplaceMusic { get; set; } = true;
    public bool ReplaceCursor { get; set; } = false;
    public LilyVisualSet CardArtSet { get; set; } = LilyVisualSet.Lily;
    public LilyVisualSet CardFrameSet { get; set; } = LilyVisualSet.Lily;
    public LilyVisualSet EnergyOrbSet { get; set; } = LilyVisualSet.Lily;
}

public static class LilyModConfig
{
    private const string SettingsKey = "settings";
    private const string SettingsFileName = "settings.json";

    public static bool ReplaceMusic
    {
        get => Data.ReplaceMusic;
        set => Set(data => data.ReplaceMusic = value);
    }

    public static bool ReplaceCursor
    {
        get => Data.ReplaceCursor;
        set => Set(data => data.ReplaceCursor = value);
    }

    public static LilyVisualSet CardArtSet
    {
        get => Data.CardArtSet;
        set => Set(data => data.CardArtSet = value);
    }

    public static LilyVisualSet CardFrameSet
    {
        get => Data.CardFrameSet;
        set => Set(data => data.CardFrameSet = value);
    }

    public static LilyVisualSet EnergyOrbSet
    {
        get => Data.EnergyOrbSet;
        set => Set(data => data.EnergyOrbSet = value);
    }

    private static LilyModSettings Data =>
        RitsuLibFramework.GetDataStore(Entry.ModId).Get<LilyModSettings>(SettingsKey);

    public static void Register()
    {
        using (RitsuLibFramework.BeginModDataRegistration(Entry.ModId))
        {
            RitsuLibFramework.GetDataStore(Entry.ModId).Register(
                key: SettingsKey,
                fileName: SettingsFileName,
                scope: SaveScope.Global,
                defaultFactory: () => new LilyModSettings(),
                autoCreateIfMissing: true);
        }

        RegisterSettingsPage();
    }

    private static void Set(Action<LilyModSettings> mutate)
    {
        var store = RitsuLibFramework.GetDataStore(Entry.ModId);
        store.Modify(SettingsKey, mutate);
        store.Save(SettingsKey);
    }

    private static void RegisterSettingsPage()
    {
        RitsuLibFramework.RegisterModSettings(Entry.ModId, page => page
            .WithTitle(T("ENDERLILIES-PAGE.title", "Ender Lilies"))
            .WithModDisplayName(T("ENDERLILIES-PAGE.display_name", "Ender Lilies"))
            .AddSection("audio_input", section => section
                .WithTitle(T("ENDERLILIES-AUDIO_AND_INPUT.title", "Audio & Input"))
                .AddToggle(
                    "replace_music",
                    T("ENDERLILIES-REPLACE_MUSIC.title", "Replace Lily Music"),
                    Binding<bool>(settings => settings.ReplaceMusic, (settings, value) => settings.ReplaceMusic = value),
                    T("ENDERLILIES-REPLACE_MUSIC.hover.desc",
                        "When enabled, uses Lily's custom battle music. When disabled, keeps the original music. Takes effect when entering rooms or combat."))
                .AddToggle(
                    "replace_cursor",
                    T("ENDERLILIES-REPLACE_CURSOR.title", "Replace Mouse Cursor"),
                    Binding<bool>(settings => settings.ReplaceCursor, (settings, value) => settings.ReplaceCursor = value),
                    T("ENDERLILIES-REPLACE_CURSOR.hover.desc",
                        "When enabled, uses Lily's custom cursor and stardust trail. Takes effect after entering the game.")))
            .AddSection("visuals", section => section
                .WithTitle(T("ENDERLILIES-VISUAL_SETS.title", "Visual Sets"))
                .AddEnumChoice(
                    "card_art_set",
                    T("ENDERLILIES-CARD_ART_SET.title", "Card Art Set"),
                    Binding<LilyVisualSet>(settings => settings.CardArtSet, (settings, value) => settings.CardArtSet = value),
                    VisualSetLabel)
                .AddEnumChoice(
                    "card_frame_set",
                    T("ENDERLILIES-CARD_FRAME_SET.title", "Card Frame Set"),
                    Binding<LilyVisualSet>(settings => settings.CardFrameSet, (settings, value) => settings.CardFrameSet = value),
                    VisualSetLabel)
                .AddEnumChoice(
                    "energy_orb_set",
                    T("ENDERLILIES-ENERGY_ORB_SET.title", "Energy Orb Set"),
                    Binding<LilyVisualSet>(settings => settings.EnergyOrbSet, (settings, value) => settings.EnergyOrbSet = value),
                    VisualSetLabel)));
    }

    private static ModSettingsValueBinding<LilyModSettings, TValue> Binding<TValue>(
        Func<LilyModSettings, TValue> getter,
        Action<LilyModSettings, TValue> setter)
    {
        return new(Entry.ModId, SettingsKey, SaveScope.Global, getter, setter);
    }

    private static ModSettingsText VisualSetLabel(LilyVisualSet set)
    {
        return set == LilyVisualSet.Alternate
            ? T("ENDERLILIES-VISUAL_SET.Alternate", "Alternate Set")
            : T("ENDERLILIES-VISUAL_SET.Lily", "Lily Default");
    }

    private static ModSettingsText T(string key, string fallback)
    {
        return ModSettingsText.LocString("settings_ui", key, fallback);
    }
}
