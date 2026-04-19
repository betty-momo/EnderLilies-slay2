using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Pools;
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
/// [Pool] 属性是 BaseLib 必须的（否则 autoAdd 抛异常），但 CardRarity.Status
/// 保证它不会进任何常规卡牌奖励池，只能靠 DullAmulet 注入到弃牌堆。
/// </summary>
[Pool(typeof(LilyCardPool))]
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
        // 1 费、状态、状态稀有度、全体敌人；不显示在卡牌图鉴；autoAdd:true 让 BaseLib 把它注册到 ModelDb，
        // 否则 CombatState.CreateCard<Contamination>() 内部 ModelDb.Card<Contamination>() 拿不到模板
        // （DullAmulet.BeforeCombatStart 要 CreateCard 往弃牌堆塞这张卡），会抛 NRE 导致污染机制失效。
        : base(1, CardType.Status, CardRarity.Status, TargetType.AllEnemies, shouldShowInCardLibrary: false, autoAdd: true)
    {
    }

    // 当本卡被抽到时：全局侵蚀度 +1 并同步 ErosionPower 显示
    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card != this) return;

        var creature = base.Owner?.Creature;
        if (creature == null)
        {
            Godot.GD.PrintErr("[Contamination.AfterCardDrawn] Owner.Creature 为 null，无法同步 ErosionPower");
            return;
        }

        int before = ErosionManager.GetErosion(base.Owner);
        ErosionManager.AddErosion(base.Owner, 1);
        Godot.GD.Print($"[Contamination.AfterCardDrawn] 被抽到 → erosion {before} -> {ErosionManager.GetErosion(base.Owner)}");

        // 同步战斗内的 ErosionPower 到全局值
        var currentPower = creature.GetPower<ErosionPower>();
        int currentAmount = currentPower?.Amount ?? 0;
        int target = ErosionManager.GetErosion(base.Owner);
        int delta = target - currentAmount;
        if (delta > 0)
        {
            await PowerCmd.Apply<ErosionPower>(creature, delta, creature, this);
            Godot.GD.Print($"[Contamination.AfterCardDrawn] ErosionPower +{delta} -> {target}");

            // 叠加时 AfterApplied 不会触发，需手动同步力量
            var erosionPower = creature.GetPower<ErosionPower>();
            if (erosionPower != null)
            {
                await erosionPower.SyncStrength();
            }
        }
    }

    protected override async Task OnPlayEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 给所有存活敌人上污秽
        int filth = (int)base.DynamicVars["FilthPower"].BaseValue;
        Godot.GD.Print($"[Contamination.OnPlayEffect] 打出 → 尝试给所有敌人施加 {filth} 层 Filth");
        if (filth <= 0) return;

        int applied = 0;
        foreach (var enemy in base.CombatState!.HittableEnemies)
        {
            if (enemy == null || !enemy.IsAlive) continue;
            await PowerCmd.Apply<FilthPower>(enemy, filth, base.Owner.Creature, this);
            applied++;
        }
        Godot.GD.Print($"[Contamination.OnPlayEffect] ✓ 已对 {applied} 个敌人施加 Filth");
    }

    // 不升级
    protected override void OnUpgrade() { }
}
