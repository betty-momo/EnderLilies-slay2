using System;
using System.Reflection;
using EnderLilies.Scripts.Config;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens;

namespace EnderLilies.Scripts.Patches;

[HarmonyPatch(typeof(NDeckViewScreen), "_Ready")]
public static class LilyDeckViewThemePatch
{
    private static readonly FieldInfo? DeckViewPlayerField = AccessTools.Field(typeof(NDeckViewScreen), "_player");
    private static Texture2D? DefaultDeckSortBarTexture;
    private static Texture2D? DefaultDeckSortButtonTexture;

    public static void Postfix(NDeckViewScreen __instance)
    {
        try
        {
            if (DeckViewPlayerField?.GetValue(__instance) is not Player player) return;
            if (player.Character is not LilyCharacter) return;

            var sortingBg = __instance.GetNodeOrNull<TextureRect>("%SortingBg");
            if (sortingBg == null) return;

            string? customBarPath = LilyAssetPaths.DeckSortBarPath;
            var customBar = customBarPath == null
                ? null
                : ResourceLoader.Load<Texture2D>(customBarPath, null, ResourceLoader.CacheMode.Reuse);
            if (customBar != null)
            {
                sortingBg.Texture = customBar;
                sortingBg.Material = null;
            }
            else
            {
                sortingBg.Texture = DefaultDeckSortBarTexture ??= CreatePastelTabTexture(
                    1284,
                    56,
                    new Color(0.86f, 0.95f, 1f, 1f),
                    new Color(0.68f, 0.84f, 0.92f, 1f));
                sortingBg.Material = null;
            }

            ApplySortButtonTheme(__instance.GetNodeOrNull<NCardViewSortButton>("%ObtainedSorter"));
            ApplySortButtonTheme(__instance.GetNodeOrNull<NCardViewSortButton>("%CardTypeSorter"));
            ApplySortButtonTheme(__instance.GetNodeOrNull<NCardViewSortButton>("%CostSorter"));
            ApplySortButtonTheme(__instance.GetNodeOrNull<NCardViewSortButton>("%AlphabeticalSorter"));
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] LilyDeckViewThemePatch failed: {e.Message}");
        }
    }

    private static void ApplySortButtonTheme(NCardViewSortButton? button)
    {
        if (button?.FindChild("ButtonImage", true, false) is not TextureRect buttonImage) return;

        buttonImage.Modulate = Colors.White;
        buttonImage.Texture = DefaultDeckSortButtonTexture ??= CreatePastelTabTexture(
            512,
            84,
            new Color(0.78f, 0.93f, 1f, 1f),
            new Color(0.52f, 0.76f, 0.88f, 1f));
        buttonImage.Material = null;
    }

    private static ImageTexture CreatePastelTabTexture(int width, int height, Color center, Color edge)
    {
        var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        float maxDistance = MathF.Max(width * 0.5f, 1f);

        for (int y = 0; y < height; y++)
        {
            float vertical = height <= 1 ? 0f : y / (float)(height - 1);
            float topBottomShade = MathF.Abs(vertical - 0.5f) * 0.18f;

            for (int x = 0; x < width; x++)
            {
                float distance = MathF.Abs(x - width * 0.5f) / maxDistance;
                float t = Mathf.Clamp(MathF.Pow(distance, 1.8f) * 0.62f + topBottomShade, 0f, 1f);
                var color = center.Lerp(edge, t);
                image.SetPixel(x, y, color);
            }
        }

        return ImageTexture.CreateFromImage(image);
    }
}
