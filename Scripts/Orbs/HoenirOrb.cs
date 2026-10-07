using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Vfx;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace EnderLilies.Scripts.Orbs;

public class HoenirOrb : AbstractGuardianOrb
{
    private int _knifeHits = 3;

    protected override string ChannelSfx => "event:/sfx/characters/defect/defect_dark_channel";
    protected override string EvokeSfx => "event:/sfx/actions/damage/damage_impact_heavy";

    public int KnifeHits
    {
        get => _knifeHits;
        set
        {
            AssertMutable();
            _knifeHits = value;
        }
    }

    public override decimal PassiveVal => _knifeHits;
    public override decimal EvokeVal => 5m;

    public override Color DarkenedColor => new Color("3b102d");
    public override Color UltimateAccentColor => new Color(0.8f, 0.2f, 0.65f, 1f);
    public override string ModIconPath => "res://EnderLilies/images/orbs/black_knight_orb.png";

    // 鈹€鈹€ Spine 瀹堟姢鑰呮覆鏌撻厤缃紙瀵瑰簲 GuardianFormationManager 璧勬簮閾捐矾锛?鈹€鈹€

    /// <summary>Spine 楠ㄦ灦鏁版嵁璧勬簮锛坱res 鈫?.spskel + .spatlas锛夈€?/summary>
    public override string? ModSpineDataPath => "res://EnderLilies/spine/guardians/hoenir_spine_data.tres";

    /// <summary>
    /// 缁勫悎鐨偆锛歝loak锛堟姭椋?韬綋鍏辩敤浠讹級+ s5060_Assassin锛堟捣灏煎皵涓撳睘韬綋锛夈€?    /// 鍜岄粦楠戝＋ s5000_Unknown 妯″紡涓€鑷达紝鐢?GuardianFormationManager.ApplyGuardianSkins 鍚堟垚銆?    /// </summary>
    public override string[]? ModSpineSkins => new[] { "cloak", "s5060_Assassin" };

    /// <summary>寰呮満鍔ㄧ敾銆?/summary>
    public override string DefaultSpineAnim => "s5060_Assassin/idle";

    /// <summary>濂ヤ箟閲婃斁鏃剁殑鏀诲嚮鍔ㄧ敾锛堟挱瀹岃嚜鍔ㄥ洖 idle锛夈€?/summary>
    public override string? AttackSpineAnim => "s5060_Assassin/attack_SP_Lv3";

    // 涓€浠?loadSpine38(..., 2.0f) 鈫?1/2.0 = 0.5锛涙捣灏煎皵浣撳瀷鍜屽腑灏旀帴杩戯紝鍏堝彇 0.45 鍚庣画鍙井璋冦€?    public override float SpineScale => 0.45f;

    public override async Task AfterTurnStartOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await Passive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();

        var knife = CombatState.CreateCard<HoenirKnife>(Owner);
        if (_knifeHits > 2)
        {
            CardCmd.Upgrade(knife);
        }

        await CardPileCmd.AddGeneratedCardToCombat(knife, PileType.Hand, addedByPlayer: true);
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        ActivateEvoke(new[] { Owner.Creature });
        PlayEvokeSfx();
        LilyVfx.PlayGuardianUltimateSfx(this);
        GuardianFormationManager.PlayAttackAnimation(Owner, this);

        var hand = PileType.Hand.GetPile(Owner).Cards.ToList();
        foreach (CardModel card in hand)
        {
            await CardPileCmd.Add(card, PileType.Draw);
        }

        if (hand.Count > 0)
        {
            var knives = new List<CardModel>();
            for (int i = 0; i < hand.Count; i++)
            {
                knives.Add(CombatState.CreateCard<HoenirKnifePlus>(Owner));
            }

            await CardPileCmd.AddGeneratedCardsToCombat(knives, PileType.Hand, addedByPlayer: true);
        }

        return Array.Empty<Creature>();
    }
}
