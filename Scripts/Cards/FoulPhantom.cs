using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 污秽的幻影：1 费 / 稀有 / 技能 / 自身。
/// 失去 6 生命；获得 3 层[gold]残渣[/gold]；获得 1 点能量；抽 3 张牌。
/// 升级：变为 0 费。
/// </summary>
[Pool(typeof(LilyCardPool))]
public class FoulPhantom : LilyCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new HpLossVar(6m),
        new CardsVar(3),
        new EnergyVar(1)
    };

    public FoulPhantom() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var creature = base.Owner?.Creature;
        if (creature == null || creature.Player == null) return;

        int draws = base.DynamicVars.Cards.IntValue;

        // 1. 失去生命（HP_LOSS：无视格挡，无视 Unpowered）
        await CreatureCmd.Damage(
            choiceContext,
            creature,
            base.DynamicVars["HpLoss"].BaseValue,
            ValueProp.Unblockable | ValueProp.Unpowered | ValueProp.Move,
            this);

        // 2. 获得残渣（层数 = Cards 值）
        await PowerCmd.Apply<ResiduePower>(creature, draws, creature, this);

        // 3. 获得 1 点能量
        await PlayerCmd.GainEnergy(base.DynamicVars.Energy.IntValue, base.Owner!);

        // 4. 抽 N 张
        await CardPileCmd.Draw(choiceContext, draws, base.Owner!);
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
    }
}
