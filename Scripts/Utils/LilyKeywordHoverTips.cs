using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;

namespace EnderLilies.Scripts.Utils;

public static class LilyKeywordHoverTips
{
    private const string Table = "static_hover_tips";
    private const string KeyPrefix = "ENDERLILIES_KEYWORD_";

    private static readonly (string Text, string Key)[] Matches =
    {
        ("魂灵", "SPIRIT"),
        ("残渣", "RESIDUE"),
        ("侵蚀", "EROSION"),
        ("污秽", "FILTH"),
        ("守护者", "GUARDIAN"),
        ("预见", "SCRY"),
        ("不可打出", "UNPLAYABLE"),
        ("Scry", "SCRY"),
        ("Scries", "SCRY")
    };

    public static IEnumerable<IHoverTip> FromDescription(
        LocString description,
        IEnumerable<string>? forcedKeys = null,
        IEnumerable<string>? excludedKeys = null)
    {
        return FromText(description.GetRawText(), forcedKeys, excludedKeys);
    }

    public static IEnumerable<IHoverTip> FromText(
        string? text,
        IEnumerable<string>? forcedKeys = null,
        IEnumerable<string>? excludedKeys = null)
    {
        var emitted = new HashSet<string>();
        var excluded = excludedKeys == null ? null : new HashSet<string>(excludedKeys);

        foreach (string key in forcedKeys ?? Enumerable.Empty<string>())
        {
            if (TryEmit(key, emitted, excluded, out IHoverTip? tip))
            {
                yield return tip!;
            }
        }

        if (string.IsNullOrEmpty(text))
        {
            yield break;
        }

        foreach (var (needle, key) in Matches)
        {
            if (text.Contains(needle, StringComparison.Ordinal)
                && TryEmit(key, emitted, excluded, out IHoverTip? tip))
            {
                yield return tip!;
            }
        }
    }

    private static bool TryEmit(
        string key,
        ISet<string> emitted,
        ISet<string>? excluded,
        out IHoverTip? tip)
    {
        tip = null;
        if (excluded?.Contains(key) == true || !emitted.Add(key))
        {
            return false;
        }

        var title = new LocString(Table, KeyPrefix + key + ".title");
        var description = new LocString(Table, KeyPrefix + key + ".description");
        if (!title.Exists() || !description.Exists())
        {
            return false;
        }

        tip = new HoverTip(title, description);
        return true;
    }
}
