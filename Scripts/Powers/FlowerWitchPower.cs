using System.Threading.Tasks;
using BaseLib.Abstracts;
using EnderLilies.Scripts.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 花之魔女：本回合内，每当主人打出一张[gold]攻击[/gold]牌，对所有敌人造成 DamagePerTrigger 点伤害，
/// 并获得 Amount 层[gold]残渣[/gold]。
/// DamagePerTrigger 是 FlowerWitch 卡调用 PowerCmd.Apply 后额外设置的字段（避免 Power API 只能传一个数值的限制）。
/// 玩家回合结束时自动移除。
/// </summary>
public class FlowerWitchPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    private int _damagePerTrigger;

    public int DamagePerTrigger
    {
        get => _damagePerTrigger;
        set
        {
            AssertMutable();
            _damagePerTrigger = value;
            InvokeDisplayAmountChanged();
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != base.Owner) return;
        if (cardPlay.Card.Type != CardType.Attack) return;
        if (cardPlay.Card is FlowerWitch) return; // 防止 FlowerWitch 本身触发自己（虽然它是 Skill 类型已经自然跳过）
        if (_damagePerTrigger <= 0) return;

        Flash();

        await CreatureCmd.Damage(
            context,
            base.Owner.CombatState!.HittableEnemies,
            _damagePerTrigger,
            ValueProp.Unpowered,
            base.Owner,
            null);

        if (base.Amount > 0)
        {
            await PowerCmd.Apply<ResiduePower>(base.Owner, base.Amount, base.Owner, null);
        }
    }

    public override async Task AfterTurnEnd(PlayerChoiceContext choiceContext, CombatSide side)
    {
        if (side == base.Owner.Side)
        {
            await PowerCmd.Remove(this);
        }
    }
}
