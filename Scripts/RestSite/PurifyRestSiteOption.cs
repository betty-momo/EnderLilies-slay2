using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;

namespace EnderLilies.Scripts.RestSite;

/// <summary>
/// 火堆"净化"选项，对应一代 <c>PurifyOption</c>：
///   - 可用条件：<see cref="ErosionManager.Erosion"/> ≥ 10
///   - 选择后：<see cref="ErosionManager.ReduceErosion"/>(10)
///
/// Icon 路径：<c>res://images/ui/rest_site/option_purify.png</c>
/// （二代 <see cref="RestSiteOption"/> 按 <c>ui/rest_site/option_{optionId_lower}.png</c> 查）。
///
/// 挂入方式：由 <see cref="EnderLilies.Scripts.Relics.DullAmulet"/> 的
/// <c>TryModifyRestSiteOptions</c> 动态加入（Lily 必有该遗物）。
/// </summary>
public class PurifyRestSiteOption : RestSiteOption
{
    public override string OptionId => "PURIFY";

    public PurifyRestSiteOption(Player owner) : base(owner)
    {
    }

    public override async Task<bool> OnSelect()
    {
        ErosionManager.ReduceErosion(10);
        GD.Print($"[EnderLilies] Purify selected; erosion -> {ErosionManager.Erosion}");
        return await Task.FromResult(true);
    }
}
