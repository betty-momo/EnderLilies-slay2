using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Orbs;

/// <summary>
/// 黑骑士守护（Orb 形态）— 对应一代 BlackKnightOrb。
/// 被动（每回合开始）：给予主人 <see cref="VigorPower"/> PassiveVal 层（下次攻击额外伤害）。
/// 奥义（Evoke，如容量溢出或手动触发）：对所有敌人造成 EvokeVal 点伤害。
/// 数值与一代一致：Passive=2 / Evoke=18。
/// </summary>
public class BlackKnightOrb : AbstractGuardianOrb
{
    public override decimal PassiveVal => ModifyOrbValue(2m);
    public override decimal EvokeVal => ModifyOrbValue(18m);

    public override Color DarkenedColor => new Color("4a0e0e");

    // 满奥义时 Frame 变深红（对应一代 `Color.RED.cpy()` 染色）
    public override Color UltimateAccentColor => new Color(1f, 0.25f, 0.25f, 1f);

    /// <summary>
    /// Spine 场景（骨架，tres 由 <see cref="ModSpineDataPath"/> 动态注入）。
    /// 用户转换完 blackknight.skel + atlas + png 并创建对应 tres 后自动启用动画版本。
    /// </summary>
    public override string? ModSpriteScenePath => "res://EnderLilies/scenes/orbs/black_knight_orb_visuals.tscn";

    /// <inheritdoc/>
    public override string? ModSpineDataPath => "res://EnderLilies/spine/guardians/blackknight_spine_data.tres";

    /// <inheritdoc/>
    public override string DefaultSpineAnim => "s5000_Unknown/idle";

    /// <inheritdoc/>
    // 一代 BlackKnightOrb: base="s5000_Unknown" + cloak="_common" 合成 combined_knight。
    // 二代用 ModSpineSkins 数组让 OrbAssetPathPatch 合并两个 skin。
    public override string[]? ModSpineSkins => new[] { "s5000_Unknown", "_common" };

    public override async Task AfterTurnStartOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await Passive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        Trigger();
        int amount = (int)PassiveVal;
        if (amount <= 0) return;
        await PowerCmd.Apply<VigorPower>(Owner.Creature, amount, Owner.Creature, null);
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        Trigger();
        var enemies = CombatState.GetOpponentsOf(Owner.Creature)
            .Where(e => e.IsHittable)
            .ToList();
        if (enemies.Count == 0) return Array.Empty<Creature>();

        PlayEvokeSfx();
        await CreatureCmd.Damage(playerChoiceContext, enemies, EvokeVal, ValueProp.Unpowered, Owner.Creature);
        return enemies;
    }
}
