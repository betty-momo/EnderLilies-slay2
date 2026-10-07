using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 绉界棔鎵╂暎锛? 璐?/ 鏅€?/ 鎶€鑳?/ 鍏ㄤ綋鏁屼汉锛孾gold]娑堣€梉/gold]銆?/// 娑堣€?2 灞傛畫娓ｏ紝浣挎墍鏈夋晫浜鸿幏寰?1 灞傝櫄寮卞拰鏄撲激銆?/// 鍗囩骇锛氳櫄寮?鏄撲激灞傛暟 +1銆?/// </summary>
public class BlightedBrand : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Residue", 2m),
        new PowerVar<WeakPower>(1m),
        new PowerVar<VulnerablePower>(1m)
    };

    public BlightedBrand() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override bool ShouldGlowGoldInternal
    {
        get
        {
            var creature = base.Owner?.Creature;
            var residue = creature?.GetPower<ResiduePower>();
            return residue != null && residue.Amount >= base.DynamicVars["Residue"].IntValue;
        }
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        var residue = creature.GetPower<ResiduePower>();
        int residuePerBonus = base.DynamicVars["Residue"].IntValue;
        int bonusStacks = residue == null || residuePerBonus <= 0
            ? 0
            : residue.Amount / residuePerBonus;
        int residueSpent = bonusStacks * residuePerBonus;

        if (residue != null && residueSpent > 0)
        {
            LilyCombatMechanics.RecordResidueSpent(base.Owner, residueSpent);
            if (residueSpent == residue.Amount)
            {
                await PowerCmd.Remove(residue);
            }
            else
            {
                await PowerCmd.Apply<ResiduePower>(creature, -residueSpent, creature, this);
            }
        }

        int weak = base.DynamicVars["WeakPower"].IntValue + bonusStacks;
        int vulnerable = base.DynamicVars["VulnerablePower"].IntValue + bonusStacks;
        foreach (var enemy in base.CombatState!.HittableEnemies.Where(e => e != null && e.IsAlive).ToList())
        {
            if (weak > 0)
            {
                await PowerCmd.Apply<WeakPower>(enemy, weak, creature, this);
            }

            if (vulnerable > 0)
            {
                await PowerCmd.Apply<VulnerablePower>(enemy, vulnerable, creature, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Residue"].UpgradeValueBy(-1m);
    }
}
