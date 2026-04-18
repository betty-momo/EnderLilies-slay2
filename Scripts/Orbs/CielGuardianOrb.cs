using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using EnderLilies.Scripts.Powers;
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
public class CielGuardianOrb : CustomOrbModel
{
    public override decimal PassiveVal => ModifyOrbValue(2m);
    public override decimal EvokeVal => ModifyOrbValue(8m);

    public override Color DarkenedColor => new Color("0e3a4a");

    /// <summary>
    /// 可选 Spine 场景。存在时自动启用动画版本；不存在时 fallback 静态图。
    /// </summary>
    public override string? ModSpriteScenePath => "res://EnderLilies/scenes/orbs/ciel_guardian_orb_visuals.tscn";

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
        var hitList = new List<Creature>();
        for (int i = 0; i < 3; i++)
        {
            if (enemies.Count == 0) break;
            var target = Owner.RunState.Rng.CombatTargets.NextItem(enemies);
            if (!target.IsAlive) continue;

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
