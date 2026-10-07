using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Utils;

namespace EnderLilies.Scripts.Cards;

public class ShadowTracker : LilyCard
{
    private const int BaseDamage = 18;
    private const int BaseResidue = 4;

    private int _increasedDamage;
    private int _increasedResidue;

    private static readonly SavedAttachedState<ShadowTracker, int> IncreasedDamageField =
        new("increased_damage", card => card._increasedDamage);

    private static readonly SavedAttachedState<ShadowTracker, int> IncreasedResidueField =
        new("increased_residue", card => card._increasedResidue);

    public int IncreasedDamage
    {
        get
        {
            _increasedDamage = IncreasedDamageField[this];
            return _increasedDamage;
        }
        set
        {
            AssertMutable();
            _increasedDamage = value;
            IncreasedDamageField[this] = value;
            SyncVarsFromGrowth();
        }
    }

    public int IncreasedResidue
    {
        get
        {
            _increasedResidue = IncreasedResidueField[this];
            return _increasedResidue;
        }
        set
        {
            AssertMutable();
            _increasedResidue = value;
            IncreasedResidueField[this] = value;
            SyncVarsFromGrowth();
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(BaseDamage + IncreasedDamage, ValueProp.Move),
        new DynamicVar("Residue", BaseResidue + IncreasedResidue),
        new DynamicVar("ResidueGrowth", 2m),
        new DynamicVar("DamageGrowth", 2m)
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public ShadowTracker() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;
        var target = cardPlay.Target;
        var creature = base.Owner?.Creature;

        if (creature != null)
        {
            await LilyCombatMechanics.ApplyResidue(creature, base.DynamicVars["Residue"].IntValue, creature, this);
        }

        AttackCommand cmd = await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        bool killedPrimaryTarget = cmd.Results
            .SelectMany(r => r)
            .Any(r => r.Receiver == target && r.WasTargetKilled && r.Receiver.IsPrimaryEnemy);
        if (killedPrimaryTarget)
        {
            int residueGrowth = base.DynamicVars["ResidueGrowth"].IntValue;
            int damageGrowth = base.DynamicVars["DamageGrowth"].IntValue;
            GrowBy(damageGrowth, residueGrowth);
            (base.DeckVersion as ShadowTracker)?.GrowBy(damageGrowth, residueGrowth);
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(5m);
        base.DynamicVars["ResidueGrowth"].UpgradeValueBy(1m);
    }

    protected override void AfterDowngraded()
    {
        SyncVarsFromGrowth();
    }

    protected override void AfterDeserialized()
    {
        _increasedDamage = IncreasedDamageField[this];
        _increasedResidue = IncreasedResidueField[this];
        SyncVarsFromGrowth();
    }

    private void GrowBy(int extraDamage, int extraResidue)
    {
        IncreasedDamage += extraDamage;
        IncreasedResidue += extraResidue;
    }

    private void SyncVarsFromGrowth()
    {
        if (base.DynamicVars.Damage != null)
        {
            decimal upgradeBonus = CurrentUpgradeLevel * 5m;
            base.DynamicVars.Damage.BaseValue = BaseDamage + IncreasedDamage + upgradeBonus;
        }

        if (base.DynamicVars.TryGetValue("Residue", out var residue))
        {
            residue.BaseValue = BaseResidue + IncreasedResidue;
        }
    }
}
