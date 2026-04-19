using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;
using EnderLilies.Scripts.Character;
using EnderLilies.Scripts.Utils; 

namespace EnderLilies.Scripts.Patches;

// 【拦截器 1】：负责战斗中的动作变化
[HarmonyPatch(typeof(NCreature), "SetAnimationTrigger")]
public static class LilyAnimationPatch
{
    public static void Postfix(NCreature __instance, string trigger)
    {
        if (__instance.Entity == null || !__instance.Entity.IsPlayer) return;

        if (__instance.Entity.ModelId.ToString().Contains("LILY"))
        {
            string spineAnim = "locomotion/idle";
            bool loop = true;
            
            switch (trigger)
            {
                case "Hit": spineAnim = "EVENTS/event_pain"; loop = false; break;
                case "Attack": spineAnim = "ATTACKS/attack_SP/attack_SP_5060"; loop = false; break;
                case "Dead": spineAnim = "EVENTS/event_shock"; loop = false; break;
            }
            
            SpineHelper.PlayLilyAnim(__instance.Entity, spineAnim, loop);
        }
    }
}

// 【拦截器 2】（新加的）：负责开局立刻现身！
[HarmonyPatch(typeof(NCreature), "_Ready")]
public static class LilyReadyPatch
{
    public static void Postfix(NCreature __instance)
    {
        // 角色节点刚生成在战场上时，立刻触发
        if (__instance.Entity != null && __instance.Entity.IsPlayer)
        {
            if (__instance.Entity.ModelId.ToString().Contains("LILY"))
            {
                // 开局立刻穿上皮肤，并播放待机循环！
                SpineHelper.PlayLilyAnim(__instance.Entity, "locomotion/idle", true);

                // 挂侵蚀度 Controller：负责皮肤 tier 切换 + 花床管理
                LilyVisualsController.AttachIfNeeded(__instance);
            }
        }
    }
}