using System.Threading.Tasks;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Nodes;
using EnderLilies.Scripts.Orbs;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Orbs;

namespace EnderLilies.Scripts.Patches;

/// <summary>
/// 给每个 CustomOrb 的 NOrb 节点附加奥义槽显示，并订阅 Released 信号：
/// 奥义槽满时点击 Orb → 调用该 Orb 的 <c>Evoke</c> → 消耗奥义槽（对应一代 triggerUltimate）。
/// </summary>
[HarmonyPatch(typeof(NOrb), "_Ready")]
public static class NOrbUltimateInjectPatch
{
    public static void Postfix(NOrb __instance)
    {
        if (__instance?.Model is not CustomOrbModel) return;

        // 挂上奥义槽贴图
        TryAttachGaugeOverlay(__instance);

        // 订阅点击事件
        __instance.Connect(
            NOrb.SignalName.Released,
            Callable.From<GodotObject>(_ => OnOrbReleased(__instance)));
    }

    private static void TryAttachGaugeOverlay(NOrb orbNode)
    {
        // 放一层在 %VisualContainer 下，垫在 Orb 视觉后面
        var visual = orbNode.GetNodeOrNull("%VisualContainer");
        var host = visual ?? (Node)orbNode;

        var overlay = new NUltimateGaugeOverlay
        {
            Name = "EnderLiliesUltimateGauge",
            Size = new Vector2(96, 96),
            Position = new Vector2(-48, -48),
        };
        host.AddChild(overlay);
    }

    private static void OnOrbReleased(NOrb orbNode)
    {
        if (orbNode?.Model is not CustomOrbModel orb) return;
        if (!UltimateManager.IsFull)
        {
            // 未满：flash 一下提示，类似一代
            orb.Trigger();
            return;
        }

        var player = orb.Owner;
        if (player == null) return;
        if (!CombatManager.Instance.IsInProgress || !CombatManager.Instance.IsPlayPhase) return;

        UltimateManager.ConsumeGauge();
        TaskHelper.RunSafely(TriggerUltimateAsync(orb, player));
    }

    private static async Task TriggerUltimateAsync(CustomOrbModel orb, MegaCrit.Sts2.Core.Entities.Players.Player player)
    {
        try
        {
            var ctx = new HookPlayerChoiceContext(
                player, LocalContext.NetId.Value, GameActionType.CombatPlayPhaseOnly);
            orb.Trigger();
            await orb.Evoke(ctx);
        }
        catch (System.Exception e)
        {
            Log.Error($"[EnderLilies] Ultimate evoke failed: {e.Message}");
        }
    }
}
