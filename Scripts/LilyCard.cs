using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils; // 确保你能引用到 SpineHelper
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace EnderLilies.Scripts.Cards;

public abstract class LilyCard : CustomCardModel
{
    // 默认回落图，保证即便某张卡的专属 PNG 还未导入，游戏也能正常启动
    private const string FallbackPortraitPath = "res://EnderLilies/images/cards/LilyStrike.png";

    public override string PortraitPath
    {
        get
        {
            var path = $"res://EnderLilies/images/cards/{GetType().Name}.png";
            return ResourceLoader.Exists(path) ? path : FallbackPortraitPath;
        }
    }

    /// <summary>
    /// 是否是魂灵卡 — 打出后若尚未被残渣强化过，会给主人 1 层残渣（残渣在下回合开始时消耗，随机强化魂灵卡）。
    /// 默认 false。子类覆写为 true 即可。
    /// </summary>
    public virtual bool HasSpiritTag => false;

    /// <summary>
    /// 是否可通过右键"召唤"为常驻守护者（对应一代 GUARDIAN 标签）。
    /// 默认 false。子类覆写为 true 并实现 <see cref="OnSummonEffect"/>。
    /// </summary>
    public virtual bool CanBeSummoned => false;

    /// <summary>
    /// 右键召唤时执行的效果——通常是给主人施加一个常驻 *SummonedPower。
    /// 默认空实现。SpiritSummonManager 在扣能量和消耗卡之外会调用本方法。
    /// </summary>
    public virtual Task OnSummonEffect(PlayerChoiceContext ctx) => Task.CompletedTask;

    /// <summary>
    /// 累计被残渣强化的总量。仅在战斗中变化，随卡牌实例保存。
    /// </summary>
    public int ResidueBonus { get; private set; }

    protected LilyCard(int energyCost, CardType type, CardRarity rarity, TargetType targetType, bool shouldShowInCardLibrary = true, bool autoAdd = true) 
        : base(energyCost, type, rarity, targetType, shouldShowInCardLibrary, autoAdd)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 自动播放动画
        PlayAutoAnimation();

        // 执行子类的具体效果
        await OnPlayEffect(choiceContext, cardPlay);

        // 魂灵卡打出后尚未被残渣强化过 → 获得 1 点残渣
        if (HasSpiritTag && ResidueBonus == 0)
        {
            var creature = base.Owner?.Creature;
            if (creature != null)
            {
                await PowerCmd.Apply<ResiduePower>(creature, 1m, creature, this);
            }
        }
    }

    protected abstract Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay);

    /// <summary>
    /// 残渣强化入口：记录累计强化值 → 调用 OnApplyResidue（子类可定制具体提升哪些 DynamicVar）
    /// → 触发唤魂联动（若存在）。
    /// </summary>
    /// <param name="amount">本次强化点数（通常为 1）。</param>
    /// <param name="context">当前回合的 PlayerChoiceContext（残渣在回合开始时提供；打牌时为本次 OnPlay 的 context）。</param>
    public async Task ApplyResidue(int amount, PlayerChoiceContext context)
    {
        if (amount <= 0) return;

        ResidueBonus += amount;
        OnApplyResidue(amount);
        await TriggerSoulEvocationOnResidue(context);
    }

    /// <summary>
    /// 默认的残渣效果：把 Damage / Block 基础值各提升 amount。
    /// 子类可覆写以改变行为，例如只提升 Damage、或额外提升其他变量。
    /// </summary>
    protected virtual void OnApplyResidue(int amount)
    {
        if (DynamicVars.TryGetValue("Damage", out var damageVar))
        {
            damageVar.BaseValue += amount;
        }
        if (DynamicVars.TryGetValue("Block", out var blockVar))
        {
            blockVar.BaseValue += amount;
        }
    }

    /// <summary>
    /// 唤魂联动：若主人有唤魂 Power，则抽 N 张牌（N = 唤魂的 Amount）。
    /// </summary>
    private async Task TriggerSoulEvocationOnResidue(PlayerChoiceContext context)
    {
        var creature = base.Owner?.Creature;
        if (creature == null || creature.Player == null) return;
        if (!creature.HasPower<SoulEvocationPower>()) return;

        var soul = creature.GetPower<SoulEvocationPower>();
        if (soul == null || soul.Amount <= 0) return;

        await CardPileCmd.Draw(context, soul.Amount, creature.Player);
    }

    /// <summary>
    /// 扫描玩家的 抽/手/弃 三个牌堆，返回所有"可被再次强化"的魂灵卡（尚未被强化过的）。
    /// 供 ResiduePower（回合开始消耗残渣）、HiddenPower（立即强化一张）等逻辑复用。
    /// </summary>
    public static List<LilyCard> CollectReinforcibleSpiritCards(Player? player)
    {
        var result = new List<LilyCard>();
        if (player == null) return result;

        foreach (var pt in new[] { PileType.Draw, PileType.Hand, PileType.Discard })
        {
            foreach (var card in pt.GetPile(player).Cards)
            {
                if (card is LilyCard lily && lily.HasSpiritTag && lily.ResidueBonus == 0)
                {
                    result.Add(lily);
                }
            }
        }
        return result;
    }

    private void PlayAutoAnimation()
    {
        // 关键修正：直接从卡牌的 Owner 属性获取对应的生物节点 (NCreature)
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        string animName = Type switch
        {
            CardType.Attack => "ATTACKS/attack_SP/attack_SP_5060",
            CardType.Skill  => "EVENTS/event_pain",
            CardType.Power  => "EVENTS/event_pain",
            _ => "locomotion/idle"
        };

        SpineHelper.PlayLilyAnim(creature, animName, false);
    }
}