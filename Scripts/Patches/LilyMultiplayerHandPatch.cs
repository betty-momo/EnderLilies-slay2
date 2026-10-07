using System;
using EnderLilies.Scripts.Config;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.TreasureRelicPicking;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;

namespace EnderLilies.Scripts.Patches;

[HarmonyPatch(typeof(NHandImage), "_Ready")]
public static class LilyMultiplayerHandReadyPatch
{
    private static readonly Vector2 PointingPivot = new(163f, 10f);

    public static bool Prefix(NHandImage __instance)
    {
        if (__instance.Player?.Character is not LilyCharacter)
        {
            return true;
        }

        try
        {
            var textureRect = __instance.GetNode<TextureRect>("TextureRect");
            var grabMarker = __instance.GetNode<Marker2D>("GrabMarker");
            Traverse.Create(__instance).Field("_textureRect").SetValue(textureRect);
            Traverse.Create(__instance).Field("_grabMarker").SetValue(grabMarker);
            Traverse.Create(__instance).Field("_originalPosition").SetValue(textureRect.Position);

            __instance.Rotation = (__instance.Index % 4) switch
            {
                0 => 0f,
                1 => (float)Math.PI / 2f,
                2 => -(float)Math.PI / 2f,
                3 => (float)Math.PI,
                _ => throw new ArgumentOutOfRangeException(nameof(__instance.Index))
            };

            if (!LocalContext.IsMe(__instance.Player))
            {
                __instance.Modulate = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            }

            textureRect.PivotOffset = PointingPivot;
            textureRect.Texture = LilyMultiplayerHandTextures.Point;
            return false;
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] Lily multiplayer hand _Ready failed: {e.Message}");
            return true;
        }
    }
}

[HarmonyPatch(typeof(NHandImage), "SetTextureToFightMove")]
public static class LilyMultiplayerHandFightMovePatch
{
    public static bool Prefix(NHandImage __instance, RelicPickingFightMove move)
    {
        if (__instance.Player?.Character is not LilyCharacter)
        {
            return true;
        }

        try
        {
            var textureRect = Traverse.Create(__instance).Field("_textureRect").GetValue<TextureRect>();
            if (textureRect == null)
            {
                return true;
            }

            textureRect.Texture = LilyMultiplayerHandTextures.ForMove(move);
            return false;
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] Lily multiplayer hand move texture failed: {e.Message}");
            return true;
        }
    }
}

public static class LilyMultiplayerHandTextures
{
    private const string Root = "res://EnderLilies/images/ui/hands";
    private const string Prefix = Root + "/multiplayer_hand_enderlilies-lily_character_";

    public static Texture2D? Point => Load("point");

    public static Texture2D? ForMove(RelicPickingFightMove move)
    {
        return move switch
        {
            RelicPickingFightMove.Rock => Load("rock"),
            RelicPickingFightMove.Paper => Load("paper"),
            RelicPickingFightMove.Scissors => Load("scissors"),
            _ => throw new ArgumentOutOfRangeException(nameof(move), move, null)
        };
    }

    private static Texture2D? Load(string suffix)
    {
        string path = $"{Prefix}{suffix}.png";
        if (!ResourceLoader.Exists(path))
        {
            GD.PrintErr($"[EnderLilies] Missing multiplayer hand texture: {path}");
            return null;
        }

        return ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
    }
}
