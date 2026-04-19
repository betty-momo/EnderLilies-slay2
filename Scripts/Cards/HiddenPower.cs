using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 隐秘之力：1 费 / 普通 / 技能 / 自身
/// 获得 2 层[gold]残渣[/gold]；立即随机强化牌组中的一张[gold]魂灵[/gold]卡，强化量 = 当前残渣层数。
/// 升级：+1 残渣（3 层）。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class HiddenPower : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Amount", 2m)
    };

    public HiddenPower() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        int gain = base.DynamicVars["Amount"].IntValue;

        // 1. 先获得 N 层残渣
        await PowerCmd.Apply<ResiduePower>(creature, gain, creature, this);

        // 2. 立即强化一张魂灵卡（强化量 = 当前残渣层数，不消耗）
        //    一代 ReinforceRandomSpiritAction：扫描 抽/手/弃 三个牌堆，不过滤 residueBonus。
        var residue = creature.GetPower<ResiduePower>();
        if (residue != null && residue.Amount > 0 && creature.Player != null)
        {
            var eligible = CollectSpiritCards(creature.Player);
            if (eligible.Count > 0)
            {
                var rng = creature.Player.RunState.Rng.CombatCardSelection;
                var picked = rng.NextItem(eligible);
                await picked!.ApplyResidue(residue.Amount, choiceContext);
            }
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Amount"].UpgradeValueBy(1m);
    }
}
