using System.Collections.Generic;
using EnderLilies.Scripts.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;

namespace EnderLilies.Scripts.Utils;

public static class GuardianHoverTips
{
    private const string Table = "static_hover_tips";
    private const string KeyPrefix = "ENDERLILIES_GUARDIAN_";

    public static IEnumerable<IHoverTip> FromCard(LilyCard card)
    {
        if (!card.IsGuardianCard)
        {
            yield break;
        }

        switch (card)
        {
            case BlackKnight:
                foreach (IHoverTip tip in CreatePair(
                             "BLACK_KNIGHT_PASSIVE",
                             "BLACK_KNIGHT_ULTIMATE",
                             ("Passive", Value(card, "Passive")),
                             ("Evoke", Value(card, "Evoke"))))
                {
                    yield return tip;
                }
                break;

            case CielGuardian:
                foreach (IHoverTip tip in CreatePair(
                             "CIEL_PASSIVE",
                             "CIEL_ULTIMATE",
                             ("Passive", Value(card, "Passive")),
                             ("Evoke", Value(card, "Evoke"))))
                {
                    yield return tip;
                }
                break;

            case Hoenir:
                foreach (IHoverTip tip in CreatePair(
                             Value(card, "KnifeHits") > 2 ? "HOENIR_PASSIVE_UPGRADED" : "HOENIR_PASSIVE",
                             "HOENIR_ULTIMATE"))
                {
                    yield return tip;
                }
                break;

            case Gerrod:
                foreach (IHoverTip tip in CreatePair(
                             "GERROD_PASSIVE",
                             "GERROD_ULTIMATE",
                             ("Passive", Value(card, "VulnerablePower")),
                             ("Evoke", Value(card, "Evoke"))))
                {
                    yield return tip;
                }
                break;

            case Faden:
                foreach (IHoverTip tip in CreatePair(
                             "FADEN_PASSIVE",
                             "FADEN_ULTIMATE",
                             ("Passive", Value(card, "Passive")),
                             ("Evoke", Value(card, "Evoke"))))
                {
                    yield return tip;
                }
                break;

            case Julius:
                foreach (IHoverTip tip in CreatePair(
                             "JULIUS_PASSIVE",
                             "JULIUS_ULTIMATE",
                             ("Evoke", Value(card, "Evoke"))))
                {
                    yield return tip;
                }
                break;

            case MadKnightWolf:
                foreach (IHoverTip tip in CreatePair(
                             "MAD_KNIGHT_WOLF_PASSIVE",
                             "MAD_KNIGHT_WOLF_ULTIMATE",
                             ("MaxHp", Value(card, "MaxHp"))))
                {
                    yield return tip;
                }
                break;

            case Siegrid:
                foreach (IHoverTip tip in CreatePair(
                             Value(card, "CostReduction") > 0 ? "SIEGRID_PASSIVE_UPGRADED" : "SIEGRID_PASSIVE",
                             "SIEGRID_ULTIMATE",
                             ("Multiplier", Value(card, "Multiplier"))))
                {
                    yield return tip;
                }
                break;

            case BlackWitchElaine:
                foreach (IHoverTip tip in CreatePair(
                             "ELAINE_PASSIVE",
                             "ELAINE_ULTIMATE",
                             ("Passive", Value(card, "Scry")),
                             ("Evoke", Value(card, "Damage")),
                             ("Weak", Value(card, "WeakPower")),
                             ("Block", Value(card, "Block")),
                             ("StrengthDexterity", Value(card, "StrengthDexterity"))))
                {
                    yield return tip;
                }
                break;
        }
    }

    private static IEnumerable<IHoverTip> CreatePair(
        string passiveDescriptionKey,
        string ultimateDescriptionKey,
        params (string Key, decimal Value)[] values)
    {
        IHoverTip? passive = CreateTip("PASSIVE", passiveDescriptionKey, values);
        if (passive != null)
        {
            yield return passive;
        }

        IHoverTip? ultimate = CreateTip("ULTIMATE", ultimateDescriptionKey, values);
        if (ultimate != null)
        {
            yield return ultimate;
        }
    }

    private static IHoverTip? CreateTip(
        string titleKey,
        string descriptionKey,
        IEnumerable<(string Key, decimal Value)> values)
    {
        var title = new LocString(Table, KeyPrefix + titleKey + ".title");
        var description = new LocString(Table, KeyPrefix + descriptionKey + ".description");
        if (!title.Exists() || !description.Exists())
        {
            return null;
        }

        foreach (var (key, value) in values)
        {
            description.Add(key, value);
        }

        return new HoverTip(title, description);
    }

    private static decimal Value(LilyCard card, string key)
    {
        return card.DynamicVars.TryGetValue(key, out var dynamicVar) ? dynamicVar.IntValue : 0m;
    }
}
