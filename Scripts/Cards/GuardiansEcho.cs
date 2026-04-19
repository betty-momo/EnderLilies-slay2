using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 守护者的回响：1 费 / 普通 / 攻击 / 全体（实为随机） — 分两次：每次随机指定一个存活敌人，
/// 造成 Damage 伤害并施加 Vulnerable。
/// 升级：伤害 +1、易伤 +1。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class GuardiansEcho : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(5m, ValueProp.Move),
        new PowerVar<VulnerablePower>(1m)
    };

    public GuardiansEcho() : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int vulnerable = base.DynamicVars["VulnerablePower"].IntValue;
        var rng = base.Owner.RunState.Rng.CombatTargets;

        for (int i = 0; i < 2; i++)
        {
            var candidates = base.CombatState!.HittableEnemies.Where(e => e != null && e.IsAlive).ToList();
            if (candidates.Count == 0) break;

            var target = rng.NextItem(candidates);
            if (target == null) continue;

            await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
                .FromCard(this)
                .Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);

            if (target.IsAlive && vulnerable > 0)
            {
                await PowerCmd.Apply<VulnerablePower>(target, vulnerable, base.Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(1m);
        base.DynamicVars["VulnerablePower"].UpgradeValueBy(1m);
    }
}
