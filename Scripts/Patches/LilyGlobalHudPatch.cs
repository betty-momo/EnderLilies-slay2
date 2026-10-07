using System;
using EnderLilies.Scripts.Managers;
using EnderLilies.Scripts.Utils;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Runs;

namespace EnderLilies.Scripts.Patches;

// ============================================================================
// Lily 全局侵蚀度 HUD：只要 run 中有 Lily 玩家，就在 NGlobalUi 右上角挂一个
// 固定 Label 显示当前侵蚀度。跟随所有场景（地图/商店/事件/宝箱/火堆/战斗/走廊）。
//
// Hook 点：NGlobalUi.Initialize(RunState) —— 此时 RunState 已就绪，
//          NGlobalUi 也已 _Ready 完成，可直接 AddChild。
//
// 角色选择 / 主菜单 / 存档屏等"未进 run"的界面不会触发 NGlobalUi.Initialize，
// 因此不会显示这个 Label（符合用户需求）。
//
// 位置：右上角（距上 30px，距右 30px，右对齐）。字体 28px，橙色 + 深色描边。
//       若用户想改位置直接改 _MakeLabel 里的 Offset/Anchor 或 font_size 即可。
//
// 注：战斗 overlay (lily_combat_overlay.tscn) 里可能也有 ErosionLabel；
// 若那节点存在会同时显示两处。推荐用户把 tscn 里的 ErosionLabel 删掉，或
// 在 LilyCombatOverlayController 里把它 Visible=false。
// ============================================================================

[HarmonyPatch(typeof(NGlobalUi), nameof(NGlobalUi.Initialize))]
public static class LilyGlobalHudAttachPatch
{
    public static void Postfix(NGlobalUi __instance, RunState runState)
    {
        try
        {
            if (runState == null) return;
            if (LocalContext.GetMe(runState)?.Character is not LilyCharacter) return;
            LilyGlobalHudController.Attach(__instance);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[EnderLilies] LilyGlobalHud attach failed: {e.Message}");
        }
    }
}

public static class LilyGlobalHudController
{
    private static Label? _label;
    private static Action<int, int>? _listener;

    public static void Attach(NGlobalUi globalUi)
    {
        // 幂等：若已存在且有效，替换之
        if (_label != null && GodotObject.IsInstanceValid(_label))
        {
            Detach();
        }

        _label = MakeLabel();
        globalUi.AddChild(_label);

        _listener = (_, _) => UpdateText();
        ErosionManager.AddListener(_listener);

        // NGlobalUi 随 NRun 生命周期，退出时自动清理
        _label.TreeExiting += Detach;

        UpdateText();
        GD.Print("[EnderLilies] Global erosion HUD attached.");
    }

    private static void Detach()
    {
        if (_listener != null)
        {
            ErosionManager.RemoveListener(_listener);
            _listener = null;
        }
        _label = null;
    }

    private static Label MakeLabel()
    {
        // 右上角锚定；在第三轮用户反馈"再往左边调一些"后，从 -560/-230 再左移 100px → -660/-330。
        // 总累计左移 300px（原始 -360/-30 → -660/-330），宽度 330px 不变。
        var label = new Label
        {
            Name = "LilyGlobalErosionHud",
            AnchorLeft = 1f,
            AnchorRight = 1f,
            OffsetLeft = -660,
            OffsetTop = 10,
            OffsetRight = -330,
            OffsetBottom = 60,
            GrowHorizontal = Control.GrowDirection.Begin,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        label.AddThemeColorOverride("font_color", new Color(1f, 0.5f, 0.31f));
        label.AddThemeColorOverride("font_outline_color", new Color(0.2f, 0.1f, 0.05f));
        label.AddThemeConstantOverride("outline_size", 4);
        label.AddThemeFontSizeOverride("font_size", 28);
        label.MouseEntered += ShowErosionTip;
        label.MouseExited += HideErosionTip;
        return label;
    }

    private static void ShowErosionTip()
    {
        if (_label == null || !GodotObject.IsInstanceValid(_label)) return;
        NHoverTipSet.Remove(_label);
        NHoverTipSet.CreateAndShow(
            _label,
            LilyKeywordHoverTips.FromText("侵蚀"),
            HoverTip.GetHoverTipAlignment(_label));
    }

    private static void HideErosionTip()
    {
        if (_label == null || !GodotObject.IsInstanceValid(_label)) return;
        NHoverTipSet.Remove(_label);
    }

    private static void UpdateText()
    {
        if (_label == null || !GodotObject.IsInstanceValid(_label)) return;
        _label.Text = $"侵蚀: {ErosionManager.Erosion}/{ErosionManager.MaxErosion}";
    }
}
