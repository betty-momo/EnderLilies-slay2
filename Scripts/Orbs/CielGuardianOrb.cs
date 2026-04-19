using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Vfx;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Orbs;

/// <summary>
/// 席尔守卫（Orb 形态）— 对应一代 CielOrb。
/// 被动（每回合开始）：给予主人 <see cref="CielArmorPower"/> PassiveVal 层。
/// 奥义（Evoke）：对单一随机敌人造成 EvokeVal 点伤害 3 次。
/// 数值与一代大致对应：Passive=2 / Evoke=8。
/// </summary>
public class CielGuardianOrb : AbstractGuardianOrb
{
    protected override string ChannelSfx => "event:/sfx/characters/defect/defect_frost_channel";
    protected override string EvokeSfx => "event:/sfx/actions/damage/damage_impact_small";

    public override decimal PassiveVal => ModifyOrbValue(2m);
    public override decimal EvokeVal => ModifyOrbValue(8m);

    public override Color DarkenedColor => new Color("0e3a4a");

    /// <summary>
    /// Spine 场景（骨架，tres 由 <see cref="ModSpineDataPath"/> 动态注入）。
    /// 用户转换完 ciel.skel + atlas + png 并创建对应 tres 后自动启用动画版本。
    /// </summary>
    public override string? ModSpriteScenePath => "res://EnderLilies/scenes/orbs/ciel_guardian_orb_visuals.tscn";

    /// <inheritdoc/>
    public override string? ModSpineDataPath => "res://EnderLilies/spine/guardians/ciel_spine_data.tres";

    /// <inheritdoc/>
    // 一代 STS1 的命名空间是 "e5020_Old_Sister"（姐姐），但用户转换的 ciel.skel 里
    // **实际命名空间是 "s5010_Younger_Sister"**（妹妹），推测是源资源 / 转换工具差异。
    // 通过 grep 二代 .skel 确认完整动画清单：attack_A/B/C/D/D_LV2/D_LV3/F/F_LV2/F_LV3/idle。
    public override string DefaultSpineAnim => "s5010_Younger_Sister/idle";

    /// <inheritdoc/>
    // 对应一代 CielOrb.triggerUltimate line 52: attack_A。
    public override string? AttackSpineAnim => "s5010_Younger_Sister/attack_A";

    /// <inheritdoc/>
    // 一代 CielOrb 构造器 **根本不调用 setSkin()**（见 STS1 CielOrb.java line 30-32），
    // 直接依赖 Spine 的默认 skin。我们这里返回 null，让 ApplyGuardianSkins 跳过 set_skin
    // 调用。"e5020_Old_Sister" 只是 atlas 里的 attachment **命名空间**，不是 skin 名字。
    public override string? ModSpineSkin => null;

    public override async Task AfterTurnStartOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await Passive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        Trigger();
        int amount = (int)PassiveVal;
        if (amount <= 0) return;
        await PowerCmd.Apply<CielArmorPower>(Owner.Creature, amount, Owner.Creature, null);
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        Trigger();
        var enemies = CombatState.GetOpponentsOf(Owner.Creature)
            .Where(e => e.IsHittable)
            .ToList();
        if (enemies.Count == 0) return Array.Empty<Creature>();

        PlayEvokeSfx();
        // 对应一代 triggerUltimate() line 52-53：播 attack_A 一次，播完自动回 idle。
        GuardianFormationManager.PlayAttackAnimation(Owner, this);
        var hitList = new List<Creature>();
        for (int i = 0; i < 3; i++)
        {
            if (enemies.Count == 0) break;
            var target = Owner.RunState.Rng.CombatTargets.NextItem(enemies);
            if (target == null || !target.IsAlive) continue;

            await CreatureCmd.Damage(
                playerChoiceContext,
                new[] { target },
                EvokeVal,
                ValueProp.Unpowered,
                Owner.Creature);
            hitList.Add(target);
        }
        return hitList;
    }
}
