using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Orbs;
using EnderLilies.Scripts.Pools;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Cards;

public class LastGuardian : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        IsUpgraded ? Array.Empty<CardKeyword>() : new[] { CardKeyword.Exhaust };

    public LastGuardian() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = base.Owner;
        var orbQueue = player.PlayerCombatState?.OrbQueue;
        if (orbQueue == null || orbQueue.Orbs.Count == 0) return;
        if (orbQueue.Orbs[0] is not AbstractGuardianOrb guardian) return;

        var returnedCard = CreateReturnedGuardianCard(guardian);
        await OrbCmd.EvokeNext(choiceContext, player, dequeue: true);

        if (returnedCard != null)
        {
            await CardPileCmd.AddGeneratedCardToCombat(
                returnedCard,
                PileType.Draw,
                addedByPlayer: true,
                CardPilePosition.Random);
        }
    }

    protected override void OnUpgrade()
    {
        _ = Keywords;
        RemoveKeyword(CardKeyword.Exhaust);
    }

    private CardModel? CreateReturnedGuardianCard(AbstractGuardianOrb guardian)
    {
        if (base.CombatState == null) return null;

        CardModel? card = guardian switch
        {
            BlackKnightOrb => base.CombatState.CreateCard<BlackKnight>(base.Owner),
            CielGuardianOrb => base.CombatState.CreateCard<CielGuardian>(base.Owner),
            HoenirOrb => base.CombatState.CreateCard<Hoenir>(base.Owner),
            BlackWitchElaineOrb => base.CombatState.CreateCard<BlackWitchElaine>(base.Owner),
            GerrodOrb => base.CombatState.CreateCard<Gerrod>(base.Owner),
            MadKnightWolfOrb => base.CombatState.CreateCard<MadKnightWolf>(base.Owner),
            SiegridOrb => base.CombatState.CreateCard<Siegrid>(base.Owner),
            _ => null
        };

        if (card != null && WasSummonedFromUpgradedCard(guardian))
        {
            CardCmd.Upgrade(card);
        }

        return card;
    }

    private static bool WasSummonedFromUpgradedCard(AbstractGuardianOrb guardian)
    {
        return guardian switch
        {
            BlackKnightOrb blackKnight => blackKnight.PassiveAmount > 2 || blackKnight.EvokeAmount > 18,
            CielGuardianOrb ciel => ciel.PassiveAmount > 2 || ciel.EvokeAmount > 8,
            HoenirOrb hoenir => hoenir.KnifeHits > 3,
            BlackWitchElaineOrb elaine => elaine.AttackDamage > 12 || elaine.WeakAmount > 3 || elaine.BlockAmount > 16 || elaine.StrengthDexterityAmount > 2,
            GerrodOrb gerrod => gerrod.VulnerableAmount > 1 || gerrod.EvokeDamage > 8,
            MadKnightWolfOrb wolf => wolf.MaxHpGain > 3,
            SiegridOrb siegrid => siegrid.EvokeMultiplier > 3 || siegrid.GeneratedCardCostReduction > 0,
            _ => false
        };
    }
}
