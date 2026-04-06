using BaseLib.Abstracts;
using Godot;

namespace EnderLilies.Scripts.Pools;

public class LilyCardPool : CustomCardPoolModel
{
    public override string Title => "Lily"; // 内部ID
    
    // 能量图标（你可以先用官方 icon.svg 占位，或者留空）
    public override string? TextEnergyIconPath => "res://EnderLilies/images/ui/energy_icon.png";
    public override string? BigEnergyIconPath => "res://EnderLilies/images/ui/energy_icon_big.png";

    // 莉莉的主题色（淡紫色/白色调）
    public override Color DeckEntryCardColor => new(0.8f, 0.7f, 1f); 
    public override Color ShaderColor => new(0.8f, 0.7f, 1f);

    public override bool IsColorless => false;
}