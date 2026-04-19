using BaseLib.Abstracts;
using EnderLilies.Scripts.Config;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Assets;

namespace EnderLilies.Scripts.Pools;

public class LilyCardPool : CustomCardPoolModel
{
    public override string Title => "Lily"; // 内部ID
    
    // 能量图标（对应一代 small_orb.png / card_orb.png）
    // 注意：新增 png 后需要在 Godot editor 里打开一次让它生成 .import 元数据，
    // 否则 pck 里不会包含 .ctex，运行时 ResourceLoader 找不到。
    public override string? TextEnergyIconPath => LilyAssetPaths.TextEnergyIconPath;
    public override string? BigEnergyIconPath => LilyAssetPaths.BigEnergyIconPath;

    // 莉莉的主题色（淡紫色/白色调）
    public override Color DeckEntryCardColor => new(0.8f, 0.7f, 1f); 
    public override Color ShaderColor => new(0.8f, 0.7f, 1f);

    public override bool IsColorless => false;

    // 自定义卡框：根据卡牌类型返回对应的 DIY 卡框图片
    public override Texture2D? CustomFrame(CustomCardModel card)
    {
        return PreloadManager.Cache.GetAsset<Texture2D>(LilyAssetPaths.CardFrame(card.Type));
    }
}