using System.Collections.Generic;
using System.Threading.Tasks;
using STS2RitsuLib.Scaffolding.Content;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 鍛ㄦ棆锛圖ebuff on enemy锛夛細鏈洖鍚堝唴锛屾瘡褰撶帺瀹跺鎸佹湁姝?Power 鐨勬晫浜洪€犳垚鏈鏍兼尅鐨勪激瀹筹紝
/// 鐜╁鑷韩鑾峰緱璇ヤ激瀹充竴鍗婏紙鍚戜笅鍙栨暣锛夌殑鏍兼尅銆傜帺瀹跺洖鍚堢粨鏉熸椂鑷姩绉婚櫎銆?/// </summary>
public class ManeuverPower : ModPowerTemplate
{
    private sealed class Data
    {
        public readonly HashSet<ulong> BeneficiaryPlayerIds = new();
    }

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override bool IsVisibleInternal => true;

    protected override object InitInternalData()
    {
        return new Data();
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        var player = applier?.Player ?? cardSource?.Owner;
        if (player != null)
        {
            GetInternalData<Data>().BeneficiaryPlayerIds.Add(player.NetId);
        }
        return Task.CompletedTask;
    }

    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != base.Owner) return;
        if (dealer == null || dealer.Player == null) return;
        if (dealer.Side == target.Side) return;
        if (!GetInternalData<Data>().BeneficiaryPlayerIds.Contains(dealer.Player.NetId)) return;
        if (result.UnblockedDamage <= 0) return;

        int blockGain = (int)result.UnblockedDamage / 2;
        if (blockGain <= 0) return;

        await CreatureCmd.GainBlock(dealer, blockGain, ValueProp.Move, null);
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        // 鍛ㄦ棆鏄?鏈洖鍚?鏁堟灉 鈥?鍦ㄧ帺瀹跺洖鍚堢粨鏉熷悗鑷姩娑堝け
        if (side == CombatSide.Player)
        {
            await PowerCmd.Remove(this);
        }
    }
}
