using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;             
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Entities.Relics;      
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;          
using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Pools;
using EnderLilies.Scripts.Powers;
using EnderLilies.Scripts.RestSite;
using EnderLilis.Scripts.Character;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Helpers; // 必须，为了使用 AddChildSafely

namespace EnderLilies.Scripts.Relics;[Pool(typeof(LilyRelicPool))]
public class DullAmulet : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Starter; 

    public override string PackedIconPath => "res://EnderLilies/images/relics/DullAmulet.png";
    protected override string PackedIconOutlinePath => "res://EnderLilies/images/relics/DullAmulet.png";
    protected override string BigIconPath => "res://EnderLilies/images/relics/DullAmulet.png";

    protected override IEnumerable<DynamicVar> CanonicalVars => new List<DynamicVar> 
    {
        new DamageVar(3m, ValueProp.Unpowered),
        new BlockVar(3m, ValueProp.Move),
        new PowerVar<ArtifactPower>(1m)
    };

    private bool _isFirstCard = true;

    [SavedProperty]
    public bool IsFirstCard
    {
        get => _isFirstCard;
        set
        {
            AssertMutable();
            _isFirstCard = value;
            base.Status = (RelicStatus)(value ? 0 : 1);
            InvokeDisplayAmountChanged();
        }
    }

    public override async Task AfterSideTurnStart(CombatSide side, CombatState combatState)
    {
        if (side == base.Owner.Creature.Side)
        {
            this.IsFirstCard = true;
        }
        await Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay cardPlay)
    {
        try 
        {
            if (cardPlay.Card.Owner != base.Owner) return;
            if (!this.IsFirstCard) return;
            var playerEnt = cardPlay.Card.Owner?.Creature;
            if (playerEnt == null) return;

            // 1. 立即锁定状态并让遗物变灰（补回了这里！）
            this.IsFirstCard = false;
            var relicEntity = cardPlay.Card.Owner?.GetRelic<DullAmulet>();
            if (relicEntity != null)
            {
                relicEntity.Status = RelicStatus.Disabled;
                base.InvokeDisplayAmountChanged();
            }

            // 2. 播放完全自定义的 Godot VFX 场景
            var nRoom = NCombatRoom.Instance;
            if (nRoom != null)
            {
                var vfxScene = ResourceLoader.Load<PackedScene>("res://EnderLilies/scenes/relic_vfx.tscn");
                if (vfxScene != null)
                {
                    var vfxNode = vfxScene.Instantiate<Node2D>();
                    var nCreature = nRoom.GetCreatureNode(playerEnt);
                    
                    if (nCreature != null)
                    {
                        // 💥 偏移量：在这里可以微调高度 (负数向上，正数向下)
                        // 如果官方的 VfxSpawnPosition 偏低，就把 -30f 改得更小，比如 -80f
                        Vector2 offset = new Vector2(0, -80f);
                        vfxNode.GlobalPosition = nCreature.VfxSpawnPosition + offset;
                        
                        vfxNode.ZIndex = 2000;
                        vfxNode.TopLevel = true; // 确保不受莉莉自身缩小 0.35 倍的影响
                        
                        // 使用二代底层的安全添加方法
                        nRoom.CombatVfxContainer.AddChildSafely(vfxNode);

                        // 播放你调好的动画
                        var anim = vfxNode.GetNodeOrNull<AnimationPlayer>("AnimationPlayer");
                        if (anim != null)
                        {
                            anim.Play("play");
                            anim.AnimationFinished += (name) => vfxNode.QueueFreeSafely();
                        }
                        else
                        {
                            vfxNode.QueueFreeSafely(); // 没找到动画就删掉防泄露
                        }
                    }
                }
                else
                {
                    MegaCrit.Sts2.Core.Logging.Log.Error("[DullAmulet] 找不到特效文件 relic_vfx.tscn！");
                }
            }

            // 3. 节奏等待
            await Cmd.Wait(0.2f);

            // 4. 逻辑分支
            if (cardPlay.Card.Type == CardType.Attack)
            {
                await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
                    .FromCard(cardPlay.Card) 
                    .TargetingAllOpponents(playerEnt.CombatState!)
                    .WithHitFx("vfx/vfx_attack_slash")
                    .Execute(context);
            }
            else if (cardPlay.Card.Type == CardType.Skill)
            {
                await CreatureCmd.GainBlock(playerEnt, base.DynamicVars.Block, cardPlay);
            }
            else if (cardPlay.Card.Type == CardType.Power)
            {
                await PowerCmd.Apply<ArtifactPower>(playerEnt, 1m, playerEnt, cardPlay.Card, true);
            }
        }
        catch (Exception e)
        {
            MegaCrit.Sts2.Core.Logging.Log.Error($"[DullAmulet] 运行时异常: {e.Message}");
        }
    }

    /// <summary>
    /// 火堆"净化"选项：对应一代 <c>PurifyOption</c>。<b>总是加入</b>该选项（即使
    /// 侵蚀 &lt; 10 也能看见），通过 <see cref="RestSiteOption.IsEnabled"/> 灰掉不可用状态，
    /// 与一代 <c>new PurifyOption(active)</c> 行为一致。
    ///
    /// 挂在 DullAmulet 是因为它是莉莉的起始且唯一基础遗物，此 hook 只会对持有者触发。
    /// </summary>
    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != base.Owner) return false;
        bool usable = ErosionManager.GetErosion(base.Owner) >= 10;
        var opt = new PurifyRestSiteOption(player) { IsEnabled = usable };
        options.Add(opt);
        Godot.GD.Print($"[EnderLilies] DullAmulet added PurifyRestSiteOption (erosion={ErosionManager.GetErosion(base.Owner)}, enabled={usable})");
        return true;
    }

    /// <summary>
    /// 战斗开始时：根据全局侵蚀度施加 ErosionPower，并按 erosion/10 向弃牌堆注入对应数量的[gold]污染[/gold]。
    /// 这是侵蚀系统与战斗的唯一联动点；由于 DullAmulet 是莉莉的起始（且唯一）基础遗物，
    /// 将这段逻辑挂在这里可避免引入额外的隐藏 Relic / Harmony Patch。
    /// </summary>
    public override async Task BeforeCombatStart()
    {
        try
        {
            int erosion = ErosionManager.GetErosion(base.Owner);
            Godot.GD.Print($"[DullAmulet.BeforeCombatStart] 入口 erosion={erosion}");
            if (erosion <= 0)
            {
                Godot.GD.Print("[DullAmulet.BeforeCombatStart] erosion=0，跳过");
                return;
            }

            var creature = base.Owner?.Creature;
            if (creature == null)
            {
                Godot.GD.PrintErr("[DullAmulet.BeforeCombatStart] base.Owner.Creature 为 null，跳过");
                return;
            }

            // 1. 施加对应层数的 ErosionPower
            await PowerCmd.Apply<ErosionPower>(creature, erosion, creature, null);
            Godot.GD.Print($"[DullAmulet.BeforeCombatStart] 已挂 ErosionPower x{erosion}");

            // 2. 每 10 点侵蚀，往弃牌堆注入一张 Contamination
            int cardCount = erosion / 10;
            Godot.GD.Print($"[DullAmulet.BeforeCombatStart] 开始塞污染 x{cardCount}");
            for (int i = 0; i < cardCount; i++)
            {
                try
                {
                    // 这里最可能抛 NRE：Contamination autoAdd 必须为 true，否则 ModelDb 里没模板
                    var contam = creature.CombatState!.CreateCard<Contamination>(base.Owner!);
                    if (contam == null)
                    {
                        Godot.GD.PrintErr($"[DullAmulet.BeforeCombatStart] CreateCard<Contamination> 返回 null! (第{i + 1}张)");
                        continue;
                    }
                    await CardPileCmd.AddGeneratedCardToCombat(contam, PileType.Discard, addedByPlayer: true);
                    Godot.GD.Print($"[DullAmulet.BeforeCombatStart] 已向弃牌堆插入 Contamination 第{i + 1}张");
                }
                catch (Exception inner)
                {
                    Godot.GD.PrintErr($"[DullAmulet.BeforeCombatStart] 塞污染第{i + 1}张异常: {inner.GetType().Name}: {inner.Message}");
                }
            }
        }
        catch (Exception e)
        {
            MegaCrit.Sts2.Core.Logging.Log.Error($"[DullAmulet.BeforeCombatStart] 侵蚀初始化异常: {e.Message}");
            Godot.GD.PrintErr($"[DullAmulet.BeforeCombatStart] 顶层异常: {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
        }
    }
}