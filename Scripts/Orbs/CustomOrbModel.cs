using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Orbs;

/// <summary>
/// EnderLilies mod 的 Orb 基类 — 标记这是一个需要走 mod 资源路径的 Orb。
/// 由 <c>OrbAssetPathPatch</c> 在运行时识别该基类，并将 <see cref="OrbModel.Icon"/>、
/// <see cref="OrbModel.CreateSprite"/> 的资源路径改写到 mod 目录。
/// 子类只需实现常规 <see cref="OrbModel"/> 抽象成员即可。
/// </summary>
public abstract class CustomOrbModel : OrbModel
{
    /// <summary>
    /// Mod 目录下的图标资源（头像 PNG）。
    /// 默认：<c>res://EnderLilies/images/orbs/&lt;entry_slug&gt;.png</c>。
    /// </summary>
    public virtual string ModIconPath =>
        $"res://EnderLilies/images/orbs/{Id.Entry.ToLowerInvariant()}.png";

    /// <summary>
    /// 一代头像外框（通用）。
    /// </summary>
    public virtual string ModFramePath => "res://EnderLilies/images/orbs/frame.png";

    /// <summary>
    /// 可选：指向一个包含 <c>spine_sprite</c> 节点的 Godot 场景（参考 lily_visuals.tscn）。
    /// 若存在，<c>OrbAssetPathPatch.CreateSprite</c> 会直接 Instantiate 该场景作为 Orb 的可视元素
    /// （与莉莉主体角色同一套集成模式）；若为 null 或资源不存在，则回落到「Frame + 头像 PNG」的静态展示。
    /// 子类推荐使用：<c>res://EnderLilies/scenes/orbs/&lt;entry_slug&gt;_visuals.tscn</c>。
    /// </summary>
    public virtual string? ModSpriteScenePath => null;

    /// <summary>
    /// 当 <see cref="ModSpriteScenePath"/> 指向的场景被实例化后要播放的 Spine 动画路径。
    /// 默认 idle_loop（二代原生 Orb 的约定）；子类可覆写。
    /// </summary>
    public virtual string DefaultSpineAnim => "idle_loop";
}
