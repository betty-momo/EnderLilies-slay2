using Godot;
using EnderLilies.Scripts.Patches;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using STS2RitsuLib.Scaffolding.Godot;
using STS2RitsuLib.Scaffolding.Visuals.Definition;

namespace EnderLilies.Scripts.Ritsu;

public static class LilyRitsuNodeFactories
{
    private static bool _registered;

    public static void Register()
    {
        if (_registered) return;
        _registered = true;

        RitsuGodotNodeFactories.RegisterFactory<NMerchantCharacter>(
            CreateMerchantFromNode,
            CreateMerchantFromResource,
            replaceExisting: true);

        Log.Debug("[EnderLilies] Lily merchant node factory registered.");
    }

    private static NMerchantCharacter CreateMerchantFromNode(Node source, VisualNodeStyle? _)
    {
        if (source is NMerchantCharacter direct)
            return direct;

        return HasDirectLilySpineChild(source)
            ? CreateSpineMerchant(source)
            : CreateWrappedMerchant(source);
    }

    private static NMerchantCharacter CreateMerchantFromResource(object resource, VisualNodeStyle? _)
    {
        return resource switch
        {
            Texture2D texture => CreateMerchantFromTexture(texture),
            _ => throw new NotSupportedException(
                $"Lily merchant node factory does not support {resource.GetType().Name}.")
        };
    }

    private static NMerchantCharacter CreateSpineMerchant(Node source)
    {
        var merchant = new NMerchantCharacter { Name = source.Name };
        CopyCanvasItemProperties(merchant, source);

        foreach (var child in source.GetChildren().ToArray())
        {
            source.RemoveChild(child);
            ClearSubtreeOwners(child);
            merchant.AddChild(child);
            child.Owner = merchant;
            SetSubtreeOwner(merchant, child);
        }

        source.QueueFree();
        return merchant;
    }

    private static NMerchantCharacter CreateWrappedMerchant(Node source)
    {
        var merchant = new NMerchantCharacter { Name = source.Name };
        CopyCanvasItemProperties(merchant, source);

        merchant.AddChild(source);
        source.Owner = merchant;
        SetSubtreeOwner(merchant, source);

        return merchant;
    }

    private static NMerchantCharacter CreateMerchantFromTexture(Texture2D texture)
    {
        var merchant = new NMerchantCharacter();
        var visual = new Sprite2D
        {
            Name = "Visuals",
            Texture = texture,
            Position = new Vector2(0f, -texture.GetSize().Y * 0.5f),
            UniqueNameInOwner = true
        };

        merchant.AddChild(visual);
        visual.Owner = merchant;
        return merchant;
    }

    private static bool HasDirectLilySpineChild(Node source)
    {
        foreach (var child in source.GetChildren())
        {
            if (child is Node2D node2D
                && node2D.HasMethod("get_skeleton")
                && NMerchantCharacterAnimFallbackPatch.IsLilySpine(node2D))
            {
                return true;
            }
        }

        return false;
    }

    private static void CopyCanvasItemProperties(CanvasItem target, Node source)
    {
        if (source is not CanvasItem item) return;

        target.Visible = item.Visible;
        target.Modulate = item.Modulate;
        target.SelfModulate = item.SelfModulate;
        target.ShowBehindParent = item.ShowBehindParent;
        target.TopLevel = item.TopLevel;
        target.ZIndex = item.ZIndex;
        target.ZAsRelative = item.ZAsRelative;
        target.YSortEnabled = item.YSortEnabled;
        target.TextureFilter = item.TextureFilter;
        target.TextureRepeat = item.TextureRepeat;
        target.Material = item.Material;
        target.UseParentMaterial = item.UseParentMaterial;

        if (target is not Node2D target2D || source is not Node2D source2D) return;

        target2D.Position = source2D.Position;
        target2D.Rotation = source2D.Rotation;
        target2D.Scale = source2D.Scale;
        target2D.Skew = source2D.Skew;
    }

    private static void ClearSubtreeOwners(Node node)
    {
        foreach (var child in node.GetChildren())
            ClearSubtreeOwners(child);

        node.Owner = null;
    }

    private static void SetSubtreeOwner(Node owner, Node node)
    {
        foreach (var child in node.GetChildren())
        {
            child.Owner = owner;
            SetSubtreeOwner(owner, child);
        }
    }
}
