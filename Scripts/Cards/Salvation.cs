using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 鏁戣祹锛? 璐?/ 鏅€?/ 鎶€鑳?/ 鍏ㄤ綋鏁屼汉锛孾gold]娑堣€梉/gold]銆?/// 娓呴櫎鎵€鏈夋晫浜虹殑[gold]姹＄Ы[/gold]灞傛暟锛岃涓?total锛?/// 1. 瀵规墍鏈夋晫浜洪€犳垚 total 鐐逛激瀹筹紙蹇界暐鏍兼尅锛孴horns 绫诲瀷锛?/// 2. 鑾峰緱 total 鐐筟gold]鏍兼尅[/gold]
/// 3. 鍏ㄥ眬[gold]渚佃殌搴/gold] +(total / 5)
/// 鍗囩骇锛? 璐?鈫?0 璐广€?/// </summary>
public class Salvation : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public Salvation() : base(1, CardType.Skill, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int total = 0;

        // 1. 娓呴櫎姣忎釜鏁屼汉鐨勬薄绉藉眰鏁板苟绱姞
        foreach (var enemy in base.CombatState!.HittableEnemies.ToList())
        {
            if (enemy == null || !enemy.IsAlive) continue;
            var power = enemy.GetPower<FilthPower>();
            if (power == null || power.Amount <= 0) continue;

            total += power.Amount;
            await PowerCmd.Remove<FilthPower>(enemy);
        }

        if (total <= 0) return;

        // 2. 瀵规墍鏈夋晫浜洪€犳垚 total 鐐逛激瀹筹紙Unpowered 杩戜技 Thorns锛屽拷鐣ュ姏閲忓姞鎴愶級
        foreach (var enemy in base.CombatState!.HittableEnemies.ToList())
        {
            if (enemy == null || !enemy.IsAlive) continue;
            await CreatureCmd.Damage(
                choiceContext,
                enemy,
                total,
                ValueProp.Unpowered | ValueProp.Move,
                this,
                cardPlay);
        }

        // 3. 鑾峰緱绛夐噺鏍兼尅
        await CreatureCmd.GainBlock(base.Owner.Creature, (decimal)total, ValueProp.Move, cardPlay);

        // 4. 渚佃殌搴?+= total/5
        int erosionGain = total / 5;
        if (erosionGain > 0)
        {
            ErosionManager.AddErosion(base.Owner, erosionGain);
            await PowerCmd.Apply<ErosionPower>(base.Owner.Creature, erosionGain, base.Owner.Creature, this);

            // 鍙犲姞鏃?AfterApplied 涓嶈Е鍙戯紝闇€鎵嬪姩鍚屾鍔涢噺
            var erosionPower = base.Owner.Creature.GetPower<ErosionPower>();
            if (erosionPower != null)
            {
                await erosionPower.SyncStrength();
            }
        }
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
