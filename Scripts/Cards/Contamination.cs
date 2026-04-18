using System.Collections.Generic;
using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace EnderLilies.Scripts.Cards;

/// <summary>
/// 污染（状态牌）：自保留 + 消耗。
/// 抽到时：全局侵蚀度 +1；若主人尚未拥有[gold]侵蚀[/gold]，自动挂上（对应 ErosionManager 同步）。
/// 打出时：给所有敌人施加 5 层[gold]污秽[/gold]。
/// 不放进 LilyCardPool（因此不会在奖励里出现）。
/// </summary>
public class Contamination : LilyCard
{
    public override bool HasSpiritTag => false;

    // 保留（Retain）+ 消耗（Exhaust）
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Retain, CardKeyword.Exhaust };

    // 打出时给全体敌人施加 5 层污秽
    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<FilthPower>(5m)
    };

    public override bool CanBeGeneratedInCombat => true;

    public Contamination()
        // 1 费、状态、状态稀有度、全体敌人；不显示在卡牌图鉴；不注册进任何卡池（status 牌只能战斗中生成）
        : base(1, CardType.Status, CardRarity.Status, TargetType.AllEnemies, shouldShowInCardLibrary: false, autoAdd: false)
    {
    }

    // 当本卡被抽到时：全局侵蚀度 +1 并同步 ErosionPower 显示
    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card != this) return;

        ErosionManager.AddErosion(1);

        var creature = base.Owner?.Creature;
        if (creature == null) return;

        // 同步战斗内的 ErosionPower 到全局值
        var currentPower = creature.GetPower<ErosionPower>();
        int currentAmount = currentPower?.Amount ?? 0;
        int target = ErosionManager.Erosion;
        int delta = target - currentAmount;
        if (delta > 0)
        {
            await PowerCmd.Apply<ErosionPower>(creature, delta, creature, this);
        }
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 给所有存活敌人上污秽
        int filth = (int)base.DynamicVars["FilthPower"].BaseValue;
        if (filth <= 0) return;

        foreach (var enemy in base.CombatState.HittableEnemies)
        {
            if (enemy == null || !enemy.IsAlive) continue;
            await PowerCmd.Apply<FilthPower>(enemy, filth, base.Owner.Creature, this);
        }
    }

    // 不升级
    protected override void OnUpgrade() { }
}
