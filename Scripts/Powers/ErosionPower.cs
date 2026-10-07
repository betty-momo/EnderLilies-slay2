using System.Collections.Generic;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace EnderLilies.Scripts.Powers;

public class ErosionPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomIconPath => "res://EnderLilies/images/powers/erosion.png";
    public override string CustomBigIconPath => "res://EnderLilies/images/powers/erosion.png";

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("AttackDamageBonus", 0m)
    };

    private int _strengthGiven;

    public override async Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        await SyncStrength();
    }

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power == this)
        {
            await SyncStrength();
        }
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        if (_strengthGiven != 0 && oldOwner != null)
        {
            await PowerCmd.Apply<StrengthPower>(oldOwner, -_strengthGiven, oldOwner, null);
            _strengthGiven = 0;
        }
    }

    public async Task SyncStrength()
    {
        int expected = base.Amount / 10;
        SyncDescriptionValues(expected);

        int diff = expected - _strengthGiven;
        if (diff != 0)
        {
            await PowerCmd.Apply<StrengthPower>(base.Owner, diff, base.Owner, null);
            _strengthGiven = expected;
            Godot.GD.Print($"[ErosionPower.SyncStrength] 鍔涢噺 {_strengthGiven - diff} -> {_strengthGiven} (erosion={base.Amount})");
        }
    }

    private void SyncDescriptionValues(int attackDamageBonus)
    {
        if (base.DynamicVars.TryGetValue("AttackDamageBonus", out var bonus))
        {
            bonus.BaseValue = attackDamageBonus;
        }
        InvokeDisplayAmountChanged();
    }
}
