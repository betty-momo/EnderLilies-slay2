using EnderLilies.Scripts.Cards;
using EnderLilies.Scripts.Managers;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;

namespace EnderLilies.Scripts.Patches;

/// <summary>
/// 拦截手牌持有器的鼠标按下事件，当右键点击可召唤的魂灵卡时，
/// 阻止默认的拖拽启动流程并触发 <see cref="SpiritSummonManager.TryInvokeSummonAsync"/>。
/// 对应一代 RightClickPatch.java。
///
/// 注意：NHandCardHolder 原始的 OnMousePressed 只处理左键（启动拖拽），
/// 所以即便 prefix 返回 false 把事件吞掉，也不会影响其它按键。
/// 右键在本补丁之外的全局语义是「取消拖拽」，但此时卡牌尚未进入拖拽态
/// （NMouseCardPlay 未启动），因此没有冲突。
/// </summary>
[HarmonyPatch(typeof(NHandCardHolder), "OnMousePressed")]
public static class RightClickSummonPatch
{
    [HarmonyPrefix]
    public static bool Prefix(NHandCardHolder __instance, InputEvent inputEvent)
    {
        if (inputEvent is not InputEventMouseButton mb) return true;
        if (mb.ButtonIndex != MouseButton.Right || !mb.Pressed) return true;

        var card = __instance?.CardNode?.Model;
        if (card is not LilyCard lily || !lily.CanBeSummoned) return true;

        // 命中魂灵卡：吞掉事件，走召唤流程
        SpiritSummonManager.TryInvokeSummonAsync(__instance, lily);
        return false;
    }
}
