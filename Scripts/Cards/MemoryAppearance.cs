using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 记忆的显现：0 费 / 稀有 / 技能 / 自身 — [gold]消耗[/gold]。
/// 弃掉所有手牌 → 从弃牌堆选择 (弃掉的张数 + 1) 张返回手牌。
/// 升级：获得[gold]保留[/gold]（Retain）。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class MemoryAppearance : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public MemoryAppearance() : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = base.Owner;
        var hand = PileType.Hand.GetPile(player);

        // 1. 记录当前手牌数（不含本卡，因为打出时已离开手牌）
        int handSize = hand.Cards.Count;
        int targetPick = handSize + 1;

        // 2. 弃掉所有当前手牌
        if (handSize > 0)
        {
            var toDiscard = hand.Cards.ToList();
            await CardCmd.Discard(choiceContext, toDiscard);
        }

        // 3. 从弃牌堆选择 targetPick 张回手
        var discardPile = PileType.Discard.GetPile(player);
        if (discardPile.Cards.Count == 0) return;

        int pickCount = Math.Min(targetPick, discardPile.Cards.Count);
        int maxHandSpace = Math.Max(0, 10 - hand.Cards.Count);
        pickCount = Math.Min(pickCount, maxHandSpace);
        if (pickCount <= 0) return;

        var prefs = new CardSelectorPrefs(base.SelectionScreenPrompt, pickCount);
        var selected = await CardSelectCmd.FromSimpleGrid(choiceContext, discardPile.Cards, player, prefs);

        if (selected != null)
        {
            foreach (var card in selected)
            {
                if (PileType.Hand.GetPile(player).Cards.Count >= 10) break;
                await CardPileCmd.Add(card, PileType.Hand);
            }
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
