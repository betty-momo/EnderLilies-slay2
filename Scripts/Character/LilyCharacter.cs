using System.Collections.Generic;
using BaseLib.Abstracts;
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Config;
using EnderLilies.Scripts.Pools;
using EnderLilis.Scripts.Character;
using MegaCrit.Sts2.Core.Animation;        // 必须：对应 AnimState
using MegaCrit.Sts2.Core.Bindings.MegaSpine; // 必须：对应 MegaSprite
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;
using Godot;

namespace EnderLilies.Scripts;

public class LilyCharacter : PlaceholderCharacterModel
{
    public override Color NameColor => new(0.8f, 0.7f, 1f);
    public override CharacterGender Gender => CharacterGender.Feminine;
    public override int StartingHp => 60;

    // 初始卡组（与一代一致：4 打击 + 4 防御 + 终焉一击 + 咏叹调）
    public override IEnumerable<CardModel> StartingDeck => [
        ModelDb.Card<LilyStrike>(), ModelDb.Card<LilyStrike>(), ModelDb.Card<LilyStrike>(), ModelDb.Card<LilyStrike>(),
        ModelDb.Card<LilyDefend>(), ModelDb.Card<LilyDefend>(), ModelDb.Card<LilyDefend>(), ModelDb.Card<LilyDefend>(),
        ModelDb.Card<FinalStrike>(),
        ModelDb.Card<Aria>()
    ];
    public const string CharacterId = "EnderLilies-Lily_Character"; 
    
    // 初始遗物
// 在 LilyCharacter.cs 中修改
    public override IReadOnlyList<RelicModel> StartingRelics => [ 
        ModelDb.Relic<EnderLilies.Scripts.Relics.DullAmulet>() 
    ];
    public override CardPoolModel CardPool => ModelDb.CardPool<LilyCardPool>();
    public override RelicPoolModel RelicPool => ModelDb.RelicPool<LilyRelicPool>();
    public override PotionPoolModel PotionPool => ModelDb.PotionPool<LilyPotionPool>();

    // 资源路径 (确保大小写与 Godot 目录一致)
    public override string CustomVisualPath => "res://EnderLilies/scenes/lily_visuals.tscn";
    public override string CustomCharacterSelectBg => "res://EnderLilies/scenes/lily_select_bg.tscn";
    public override string CustomCharacterSelectIconPath => "res://EnderLilies/images/ui/char_select_icon.png";

    // 能量表盘（HUD 右下角的能量球。对应 BaseLib 教程 CustomEnergyCounterPath）。
    // 不 override 时 BaseLib 的 PlaceholderCharacterModel 会 fallback 到占位场景，
    // 显示不正常 ("人物能量没有成功")。
    public override string CustomEnergyCounterPath => LilyAssetPaths.EnergyCounterPath;

    // 能量图标轮廓颜色（Label 描边，可让数字更醒目）
    public override Color EnergyLabelOutlineColor => new(0.3f, 0.2f, 0.5f);

    // 商店与火堆场景（解决原本 fallback 到铁甲战士的 bug）
    // 这两个 tscn 的根节点必须分别继承自 NMerchantCharacter / NRestSiteCharacter，
    // 详见 res://EnderLilies/scenes/README_merchant_restsite.md
    public override string CustomMerchantAnimPath => "res://EnderLilies/scenes/lily_merchant.tscn";
    public override string CustomRestSiteAnimPath => "res://EnderLilies/scenes/lily_rest_site.tscn";
    
    // 核心:重写动画生成器，彻底解决 idle_loop 找不到的问题
    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        // 1. 定义Spine 里真实的动画路径
        AnimState idle = new AnimState("locomotion/idle", true);
        AnimState attack = new AnimState("ATTACKS/attack_SP/attack_SP_5060", false);
        AnimState hurt = new AnimState("EVENTS/event_pain", false);
        AnimState die = new AnimState("EVENTS/event_shock", false);

        // 2. 设置连招：播放完攻击/受击后，自动回到待机
        attack.NextState = idle;
        hurt.NextState = idle;

        // 3. 创建动画控制器
        CreatureAnimator animator = new CreatureAnimator(idle, controller);

        // 4. 建立映射：把游戏逻辑触发器映射到真实动画上
        animator.AddAnyState("Idle", idle);
        animator.AddAnyState("Attack", attack);
        animator.AddAnyState("Hit", hurt);
        animator.AddAnyState("Dead", die);
        animator.AddAnyState("Relaxed", idle);

        return animator;
    }
}