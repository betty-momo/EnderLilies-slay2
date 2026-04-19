using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using EnderLilies.Scripts.Cards;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Powers;

/// <summary>
/// 残渣：一代"每回合开始从手牌中挑选一张魂灵卡，把全部残渣层数作为强化量给它"的能力。
/// 触发机制：打出任意魂灵卡时（若该卡未被强化过）获得 1 层；在玩家回合开始前消耗。
/// 与一代完全一致：
///   1. 只从手牌中选目标（ResidueSelectAction 行为）。
///   2. 选中 1 张卡，给它全部 Amount 的强化（不是拆成 N 张各 +1）。
///   3. 不过滤 ResidueBonus（同一张卡可被多次强化）。
///   4. 若有"本我"（EgoPower），改为玩家手动选择。
/// </summary>
public class ResiduePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    // 复用一代的 Residue 大图（tooltip / 详情用）。小图标（HUD 上那枚 atlas 小标签）
    // 需要 .tres atlas 资源，暂不做，走二代 missing_power.png fallback。
    public override string CustomBigIconPath => "res://EnderLilies/images/powers/residue.png";

    public override async Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side, CombatState combatState)
    {
        if (side != base.Owner.Side) return;

        var player = base.Owner.Player;
        if (player == null)
        {
            await PowerCmd.Remove(this);
            return;
        }

        // 一代逻辑：只从手牌中收集魂灵卡（不过滤 ResidueBonus）
        var eligible = LilyCard.CollectSpiritCards(player, handOnly: true);

        if (eligible.Count == 0)
        {
            // 手牌无魂灵卡 → 直接消耗残渣（一代也是如此）
            await PowerCmd.Remove(this);
            return;
        }

        int reinforceAmount = base.Amount;
        LilyCard? picked;

        // 一代逻辑：若有"本我"则玩家手动选 1 张，否则随机 1 张
        if (base.Owner.HasPower<EgoPower>())
        {
            var prefs = new CardSelectorPrefs(
                CardSelectorPrefs.UpgradeSelectionPrompt, 1, 1);
            var selected = await CardSelectCmd.FromHand(
                choiceContext, player, prefs,
                c => c is LilyCard lily && lily.HasSpiritTag,
                this);
            picked = selected.FirstOrDefault() as LilyCard;
        }
        else
        {
            var rng = player.RunState.Rng.CombatCardSelection;
            picked = rng.NextItem(eligible);
        }

        if (picked != null)
        {
            await picked.ApplyResidue(reinforceAmount, choiceContext);
        }

        // 消耗残渣
        await PowerCmd.Remove(this);
    }
}
