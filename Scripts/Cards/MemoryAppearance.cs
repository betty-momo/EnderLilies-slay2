using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 璁板繂鐨勬樉鐜帮細0 璐?/ 绋€鏈?/ 鎶€鑳?/ 鑷韩 鈥?[gold]娑堣€梉/gold]銆?/// 寮冩帀鎵€鏈夋墜鐗?鈫?浠庡純鐗屽爢閫夋嫨 (寮冩帀鐨勫紶鏁?+ 1) 寮犺繑鍥炴墜鐗屻€?/// 鍗囩骇锛氳幏寰梉gold]淇濈暀[/gold]锛圧etain锛夈€?/// </summary>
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

        int handSize = hand.Cards.Count;
        int targetPick = handSize + 1;

        if (handSize > 0)
        {
            var toDiscard = hand.Cards.ToList();
            await CardCmd.Discard(choiceContext, toDiscard);
        }

        var discardPile = PileType.Discard.GetPile(player);
        if (discardPile.Cards.Count == 0) return;

        int pickCount = Math.Min(targetPick, discardPile.Cards.Count);
        int maxHandSpace = Math.Max(0, 10 - hand.Cards.Count);
        pickCount = Math.Min(pickCount, maxHandSpace);
        if (pickCount <= 0) return;

        var prefs = new CardSelectorPrefs(base.SelectionScreenPrompt, pickCount, pickCount);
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
