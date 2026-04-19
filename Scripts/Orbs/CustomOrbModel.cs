using Godot;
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
    /// 可选：指向 SpineSkeletonDataResource (.tres) 的绝对路径。OrbAssetPathPatch 在 Instantiate
    /// <see cref="ModSpriteScenePath"/> 后，会动态 Load 此 tres 并赋值给场景里名为 "Visuals" 的
    /// SpineSprite 节点的 <c>skeleton_data_res</c>。
    ///
    /// 这样 tscn 本身不需要在文件层面引用 tres —— 用户还没转换完 spine 时 tscn 依然能正常加载，
    /// 只是视觉空白；转换完后 tres 就位自动恢复。
    /// </summary>
    public virtual string? ModSpineDataPath => null;

    /// <summary>
    /// 当 <see cref="ModSpriteScenePath"/> 指向的场景被实例化后要播放的 Spine 动画路径。
    /// 默认 idle_loop（二代原生 Orb 的约定）；子类可覆写。
    /// </summary>
    public virtual string DefaultSpineAnim => "idle_loop";

    /// <summary>
    /// <see cref="ModSpriteScenePath"/> 对应 skel 里要用的 skin 名（单皮肤）。若为空且
    /// <see cref="ModSpineSkins"/> 也为空则不主动换装（保持 tscn preview_skin 或默认）。
    /// 若两者都提供，<see cref="ModSpineSkins"/> 优先（多皮肤合并）。
    /// </summary>
    public virtual string? ModSpineSkin => null;

    /// <summary>
    /// 多皮肤合并（对应一代 BlackKnight <c>combined_knight = "s5000_Unknown" + "_common"</c>）。
    /// 若非空，<c>OrbAssetPathPatch</c> 会 new 一个空 skin，按顺序 add 每个名字对应的子 skin，
    /// 最后 <c>set_skin</c>。
    /// </summary>
    public virtual string[]? ModSpineSkins => null;

    /// <summary>
    /// 标记此 Orb 走"Lily 身边阵型"渲染（一代 <c>AbstractGuardianOrb</c> 的行为）。
    /// 为 true 时：
    ///   • Orb 槽里只显示 Frame + 头像 PNG（不创建 Spine 节点，即 <see cref="ModSpriteScenePath"/>/<see cref="ModSpineDataPath"/> 对 Orb 槽无效）。
    ///   • 真正 Spine 动画由 Lily 的 GuardianFormationManager 在 Lily Visuals 旁边按 FORMATION 坐标独立渲染，支持去重（同 ID 只画第一个）+ flyOffsetY。
    /// 默认 false（走 Orb 槽里的 Spine 渲染，像 Observer/Spark 等常规能量 Orb）。
    /// </summary>
    public virtual bool UsesLilyFormation => false;

    /// <summary>
    /// 奥义槽满时 overlay 框边的"发光"着色（对应一代满奥义时 Frame 变色：
    /// 黑骑士 <see cref="Colors.Red"/>、席尔 <see cref="Colors.Gold"/>）。
    /// 默认金色；子类可覆写。
    /// </summary>
    public virtual Color UltimateAccentColor => new Color(1f, 0.85f, 0.2f, 1f); // GOLD
}
