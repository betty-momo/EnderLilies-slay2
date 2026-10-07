using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Config;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.Utils; // 确保你能引用到 SpineHelper
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content;

namespace EnderLilies.Scripts.Cards;

public abstract class LilyCard : ModCardTemplate
{
    public override string? CustomPortraitPath => LilyAssetPaths.CardPortrait(GetType().Name);
    public override string? CustomFramePath => LilyAssetPaths.CardFrame(Type);
    public override string? CustomEnergyIconPath => LilyAssetPaths.BigEnergyIconPath;
    public override string? CustomPortraitBorderPath => LilyAssetPaths.CardPortraitBorder(Type);
    public override string? CustomBannerTexturePath => LilyAssetPaths.CardBanner(Type);

    public virtual bool HasSpiritTag => false;
    public virtual bool IsGuardianCard => false;
    protected virtual IEnumerable<IHoverTip> RelatedCardHoverTips => [];

    protected override IEnumerable<IHoverTip> AdditionalHoverTips
    {
        get
        {
            var forcedKeys = new List<string>();
            if (HasSpiritTag)
            {
                forcedKeys.Add("SPIRIT");
            }

            if (IsGuardianCard)
            {
                forcedKeys.Add("GUARDIAN");
            }

            foreach (IHoverTip tip in LilyKeywordHoverTips.FromDescription(Description, forcedKeys))
            {
                yield return tip;
            }

            foreach (IHoverTip tip in GuardianHoverTips.FromCard(this))
            {
                yield return tip;
            }

            foreach (IHoverTip tip in RelatedCardHoverTips)
            {
                yield return tip;
            }
        }
    }
    public int ResidueBonus { get; private set; }

    protected LilyCard(int energyCost, CardType type, CardRarity rarity, TargetType targetType, bool shouldShowInCardLibrary = true, bool autoAdd = true) 
        : base(energyCost, type, rarity, targetType, shouldShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 动作统一交给 CreatureAnimator；同次出牌中的伤害指令不再重复启动动作。
        using var animationScope = LilyAnimationHelper.BeginCardPlay(this, cardPlay);

        // 执行子类的具体效果
        await OnPlayEffect(choiceContext, cardPlay);

        // 魂灵卡打出后尚未被残渣强化过 → 获得 1 点残渣
        if (HasSpiritTag && ResidueBonus == 0)
        {
            var creature = base.Owner?.Creature;
            if (creature != null)
            {
                await LilyCombatMechanics.ApplyResidue(creature, 1m, creature, this);
            }
        }
    }

    protected abstract Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay);
    public async Task ApplyResidue(int amount, PlayerChoiceContext context)
    {
        if (amount <= 0) return;

        if (!HasSpiritTag)
        {
            await LilyCombatMechanics.ReinforceSpiritCard(this, amount, context);
            return;
        }

        ResidueBonus += amount;
        OnApplyResidue(amount);
        await WhitePriestessLegacyPower.NotifySpiritCardReinforced(this);
        await TriggerSoulEvocationOnResidue(context);
    }
    protected virtual void OnApplyResidue(int amount)
    {
        ReinforceDynamicVar("Damage", amount);
        ReinforceDynamicVar("Block", amount);
    }

    protected void ReinforceDynamicVar(string name, int amount)
    {
        if (amount <= 0) return;
        if (DynamicVars.TryGetValue(name, out var dynamicVar))
        {
            dynamicVar.UpgradeValueBy(amount);
        }
    }
    private async Task TriggerSoulEvocationOnResidue(PlayerChoiceContext context)
    {
        var creature = base.Owner?.Creature;
        if (creature == null || creature.Player == null) return;
        if (!creature.HasPower<SoulEvocationPower>()) return;

        var soul = creature.GetPower<SoulEvocationPower>();
        if (soul == null || soul.Amount <= 0) return;

        await CardPileCmd.Draw(context, soul.Amount, creature.Player);
    }
    public void RawReinforce(int amount)
    {
        if (amount <= 0) return;
        foreach (var kv in DynamicVars)
        {
            kv.Value.UpgradeValueBy(amount);
        }
        AfterRawReinforce(amount);
    }

    protected virtual void AfterRawReinforce(int amount)
    {
    }
    public static List<CardModel> CollectSpiritCards(Player? player, bool handOnly = false)
    {
        var result = new List<CardModel>();
        if (player == null) return result;

        var piles = handOnly
            ? new[] { PileType.Hand }
            : new[] { PileType.Draw, PileType.Hand, PileType.Discard };

        foreach (var pt in piles)
        {
            foreach (var card in pt.GetPile(player).Cards)
            {
                if (LilyCombatMechanics.IsSpiritCard(card))
                {
                    result.Add(card);
                }
            }
        }
        return result;
    }
}
