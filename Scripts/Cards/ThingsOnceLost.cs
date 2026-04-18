using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 曾经失去的东西：1 费 / 稀有 / 技能 / 自身，消耗。
/// 失去全部[gold]残渣[/gold]，回复等量生命。升级：获得[gold]保留[/gold]。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class ThingsOnceLost : LilyCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public ThingsOnceLost() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null) return;

        var residue = creature.GetPower<ResiduePower>();
        if (residue == null || residue.Amount <= 0) return;

        int amount = residue.Amount;
        await PowerCmd.Remove(residue);
        await CreatureCmd.Heal(creature, amount);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
