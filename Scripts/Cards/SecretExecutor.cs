using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 閺嗘顦╅惃鍕槱閸掓垼鈧拑绱? 鐠?/ 缂冩洝顫?/ 閺€璇插毊 / 閹稿洤鐣鹃弫灞兼眽 閳?[gold]姒勫倻浼抂/gold]閵?/// 闁姵鍨?Damage 娴笺倕顔婇敍灞借嫙闂呭繑婧€瀵搫瀵查幍瀣娑擃厺绔村鐘插従娴犳湷gold]姒勫倻浼抂/gold]閻楀矉绱?1 濞堝绂忓鍝勫閿涘鈧?/// 閸楀洨楠囬敍?5 閳?18 娴笺倕顔婇妴?/// </summary>
public class SecretExecutor : LilyCard
{
    public override bool HasSpiritTag => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(15m, ValueProp.Move)
    };

    public SecretExecutor() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;

        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        // 2. 闂呭繑婧€瀵搫瀵查幍瀣娑擃厺绔村鐘插従娴犳牠鐡婇悘鐢靛
        await LilyCombatMechanics.ReinforceRandomSpiritCardWithCurrentResidue(
            choiceContext,
            base.Owner,
            handOnly: true,
            c => c != this);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
