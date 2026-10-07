using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Orbs;

/// <summary>
/// 一代 <c>examplemod.orbs.AbstractGuardianOrb</c> 的二代等价基类。
/// 所有"召唤守护者"型 Orb（黑骑士、席尔等）都继承它。
///
/// 关键行为：
///   1. <see cref="CustomOrbModel.UsesLilyFormation"/> = true
///      → <c>OrbAssetPathPatch</c> 对这类 Orb 在 Orb 槽里**不创建 Spine**，只保留静态
///      Frame + 头像 PNG，视觉等价于一代的 <c>this.img</c> 小头像。
///   2. 真正的 Spine 动画由 Lily 自己的 <c>GuardianFormationManager</c> 在 Lily Visuals
///      旁边按 FORMATION 坐标创建（和一代 <c>Lily.renderGuardiansInBatch</c> 等价）。
///   3. <see cref="FlyOffsetY"/> 对应一代 <c>AbstractGuardianOrb.flyOffsetY</c>，
///      用于让飞行单位在 FORMATION 位置上额外抬高。
/// </summary>
public abstract class AbstractGuardianOrb : CustomOrbModel
{
    public override bool UsesLilyFormation => true;

    /// <summary>
    /// 守护者在 Lily 身边的 Y 轴额外偏移。正值 = 向上浮（屏幕坐标向上）。
    /// 对应一代 <c>AbstractGuardianOrb.flyOffsetY</c>。默认 0（地面单位）。
    /// 飞行怪子类覆写一个正值让自己飞起来。
    /// </summary>
    public virtual float FlyOffsetY => 0f;

    /// <summary>
    /// 守护者 SpineSprite 在战斗场景里的缩放。
    /// 对应一代 <c>AbstractGuardianOrb.loadSpine38(path, path, scale)</c> 里 <c>json.setScale(1/scale)</c>
    /// 的实际结果：
    /// <list type="bullet">
    ///   <item><description>Ciel: scale=2.0 → 绘制比例 0.5</description></item>
    ///   <item><description>BlackKnight: scale=2.2 → 绘制比例 ≈ 0.4545</description></item>
    /// </list>
    /// 不同守护者骨架原始大小不同，per-orb 覆写该值保持视觉比例接近一代。
    /// </summary>
    public virtual float SpineScale => 0.5f;

    /// <summary>
    /// Horizontal orientation used while <see cref="CustomOrbModel.DefaultSpineAnim"/> is playing.
    /// Some source animations contain their own horizontal flip even when the other
    /// animations in the same skeleton use the standard guardian orientation.
    /// </summary>
    public virtual float IdleSpineFacingMultiplier => 1f;

    /// <summary>
    /// Key used by the Lily-side formation renderer. Guardians with the same key
    /// share one visible Spine body, matching the StS1 "same ID only draws once" behavior.
    /// </summary>
    public virtual string FormationKey => Id.ToString();

    /// <summary>
    /// Extra local offset applied on top of the formation slot. Use this for per-guardian
    /// tuning without changing the shared slot layout.
    /// </summary>
    public virtual Vector2 FormationOffset => Vector2.Zero;

    /// <summary>
    /// Extra visual scale multiplier applied after <see cref="SpineScale"/> and the slot scale.
    /// </summary>
    public virtual float FormationScaleMultiplier => 1f;

    /// <summary>
    /// Extra Z offset for guardians that need to render slightly before/after other guardians
    /// within the Lily formation layer.
    /// </summary>
    public virtual int FormationZIndexOffset => 0;

    /// <summary>
    /// 奥义（Evoke）释放时守护者 Spine 播放的攻击动画名（一次性，播完自动回 idle）。
    /// 对应一代：
    /// <list type="bullet">
    ///   <item><description>BlackKnightOrb.triggerUltimate → <c>s5000_Unknown/attack_SP_Lv3</c></description></item>
    ///   <item><description>CielOrb.triggerUltimate → <c>e5020_Old_Sister/attack_A</c></description></item>
    ///   <item><description>SiegridOrb.triggerUltimate → <c>s5010_Younger_Sister/attack_A</c></description></item>
    /// </list>
    /// 返回 null 表示该 Orb 不要求单独攻击动画（Evoke 时不切换动画）。
    /// </summary>
    public virtual string? AttackSpineAnim => null;

    public virtual string? UltimateSpineDataPath => null;

    public virtual string? UltimateSpineAnim => null;

    public virtual string? UltimateSpineSkin => null;

    public virtual string[]? UltimateSpineSkins => null;

    public virtual float UltimateSpineScale => SpineScale;

    public virtual Vector2 UltimateSpineOffset => Vector2.Zero;

    public virtual double UltimateSpineDuration => 1.25;

    public virtual bool HideFormationSpineDuringUltimate => false;

    /// <summary>
    /// Attack animation to play for this specific ultimate trigger.
    /// Override when an orb has multiple equivalent visual attacks.
    /// </summary>
    public virtual string? PickAttackSpineAnim()
    {
        return AttackSpineAnim;
    }

    /// <summary>
    /// Chooses combat target ids for the custom guardian ultimate action. These ids are
    /// serialized with the action so multiplayer clients resolve the same targets.
    /// </summary>
    public virtual IReadOnlyList<uint> CreateUltimateTargetIds()
    {
        return Array.Empty<uint>();
    }

    /// <summary>
    /// Executes a manually-triggered guardian ultimate using target ids selected when
    /// the synchronized action was enqueued.
    /// </summary>
    public virtual Task<IEnumerable<Creature>> EvokeUltimate(
        PlayerChoiceContext playerChoiceContext,
        IReadOnlyList<uint> targetIds)
    {
        return Evoke(playerChoiceContext);
    }

    public virtual string? UltimateVfxScenePath => null;

    public virtual string? UltimateSfxPath => null;

    public virtual Vector2 UltimateVfxOffset => new(0f, -20f);

    public virtual double UltimateVfxDuration => 0.75;

    public virtual int UltimateVfxZIndex => 2200;

    public virtual float UltimateSfxVolumeDb => 0f;
}
