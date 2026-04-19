using BaseLib.Config;
using EnderLilies.Scripts.Config;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace EnderLilies.Scripts;

// 这是二代识别 Mod 的标记，必须要有！
[ModInitializer("Init")]
public class Entry
{
    // 游戏加载 Mod 时，会自动执行这个 Init 函数
    public static void Init()
    {
        // 注册 Harmony（用来给游戏打补丁/改原版代码的工具），名字不能和别人的Mod重复
        var harmony = new Harmony("sts2.enderlilies.mod");
        harmony.PatchAll();
        ModConfigRegistry.Register("EnderLilies", new LilyModConfig());
        // 让游戏能读取我们写的脚本
        ScriptManagerBridge.LookupScriptsInAssembly(typeof(Entry).Assembly);
        // 奥义/侵蚀是 static 字段，同一进程内天然跨战斗保留；
        // 新 run 由 RunStartResetPatch 在 RunManager.InitializeNewRun 时清零。
        Log.Debug("终焉之莉莉 Mod 初始化成功！");
    }
}