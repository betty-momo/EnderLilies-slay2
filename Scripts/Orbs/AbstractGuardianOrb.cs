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
    /// 奥义（Evoke）释放时守护者 Spine 播放的攻击动画名（一次性，播完自动回 idle）。
    /// 对应一代：
    /// <list type="bullet">
    ///   <item><description>BlackKnightOrb.triggerUltimate → <c>s5000_Unknown/attack_SP_Lv3</c></description></item>
    ///   <item><description>CielOrb.triggerUltimate → <c>e5020_Old_Sister/attack_A</c>（二代实际 <c>s5010_Younger_Sister/attack_A</c>）</description></item>
    /// </list>
    /// 返回 null 表示该 Orb 不要求单独攻击动画（Evoke 时不切换动画）。
    /// </summary>
    public virtual string? AttackSpineAnim => null;
}
