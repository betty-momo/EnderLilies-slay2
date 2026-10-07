using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 鑵愯殌锛? 璐?/ 缃曡 / 鏀诲嚮 / 鍏ㄤ綋鏁屼汉锛孾gold]娑堣€梉/gold]銆?/// 瀵规瘡涓晫浜洪€犳垚绛夊悓浜庡叾[gold]姹＄Ы[/gold]灞傛暟鐨勪激瀹炽€?/// 鍗囩骇锛氬彇娑圼gold]娑堣€梉/gold]銆?/// 娉細鍘熷悕 CorrosionCard锛岀煭 ID 鏄?"Corrosion"銆傝繖閲岀敤 Corrosion 浣滀负绫诲悕浠ュ尮閰嶆湰鍦板寲 key銆?/// </summary>
public class Corrosion : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        IsUpgraded
            ? System.Array.Empty<CardKeyword>()
            : new[] { CardKeyword.Exhaust };

    public Corrosion() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override bool ShouldGlowGoldInternal =>
        base.CombatState?.HittableEnemies.Any(e =>
            e != null
            && e.IsAlive
            && (e.GetPower<FilthPower>()?.Amount ?? 0) > 0) ?? false;

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 閬嶅巻鎵€鏈夊彲鍙楀嚮鏁屼汉锛涘姣忎釜锛屼激瀹?= 鍏舵薄绉藉眰鏁帮紙Thorns-like锛氬拷鐣ュ姏閲忓姞鎴愶級
        foreach (var enemy in base.CombatState!.HittableEnemies.ToList())
        {
            if (enemy == null || !enemy.IsAlive) continue;
            int filth = enemy.GetPower<FilthPower>()?.Amount ?? 0;
            if (filth <= 0) continue;

            await CreatureCmd.Damage(
                choiceContext,
                enemy,
                filth,
                ValueProp.Unpowered | ValueProp.Move,
                this,
                cardPlay);
        }
    }

    // 鍗囩骇鍗?鍘绘帀娑堣€?锛堥€氳繃 CanonicalKeywords 鐨?IsUpgraded 鍒嗘敮瀹炵幇锛岃繖閲屼笉闇€瑕侀澶栨搷浣滐級
    protected override void OnUpgrade()
    {
        _ = Keywords;
        RemoveKeyword(CardKeyword.Exhaust);
    }
}
