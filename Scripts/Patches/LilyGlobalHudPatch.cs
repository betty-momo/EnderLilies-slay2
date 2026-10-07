using System;
using EnderLilies.Scripts.Config;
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
// 图标 + 数值控件。跟随所有场景（地图/商店/事件/宝箱/火堆/战斗/走廊）。
//
// Hook 点：NGlobalUi.Initialize(RunState) —— 此时 RunState 已就绪，
//          NGlobalUi 也已 _Ready 完成，可直接 AddChild。
//
// 角色选择 / 主菜单 / 存档屏等"未进 run"的界面不会触发 NGlobalUi.Initialize，
// 因此不会显示这个 Label（符合用户需求）。
//
// 图标使用 TextureProgressBar 从下往上显示侵蚀填充，数值单独显示在右侧。
// 悬停整组显示“侵蚀”关键词提示；不再把“侵蚀:”写进界面文字。
//
// 战斗内外始终使用这一套 HUD。战斗 overlay 位于原生顶栏背景下方，
// 不能接管顶栏区域的侵蚀显示。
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
    private static Control? _root;
    private static TextureProgressBar? _icon;
    private static Label? _value;
    private static Action<int, int>? _listener;

    public static void Attach(NGlobalUi globalUi)
    {
        // NGlobalUi.Initialize 可能在读档/重建 UI 时再次触发。复用当前节点，
        // 避免旧节点的 TreeExiting 信号误清理新节点的静态引用。
        if (_root != null && GodotObject.IsInstanceValid(_root))
        {
            if (ReferenceEquals(_root.GetParent(), globalUi))
            {
                UpdateText();
                return;
            }

            var oldRoot = _root;
            Detach(oldRoot);
            if (GodotObject.IsInstanceValid(oldRoot))
            {
                oldRoot.GetParent()?.RemoveChild(oldRoot);
                oldRoot.QueueFree();
            }
        }

        _root = MakeHud();
        globalUi.AddChild(_root);

        _listener = (_, _) => UpdateText();
        ErosionManager.AddListener(_listener);

        // NGlobalUi 随 NRun 生命周期，退出时自动清理
        var attachedRoot = _root;
        _root.TreeExiting += () => OnRootTreeExiting(attachedRoot);

        UpdateText();
        GD.Print("[EnderLilies] Global erosion HUD attached.");
    }

    private static void OnRootTreeExiting(Control root)
    {
        // 旧 NGlobalUi 的节点退出时，不能清掉已经挂到新 NGlobalUi 的 HUD。
        if (!ReferenceEquals(_root, root)) return;
        Detach(root);
    }

    private static void Detach(Control? root = null)
    {
        if (root != null && !ReferenceEquals(_root, root)) return;
        if (_listener != null)
        {
            ErosionManager.RemoveListener(_listener);
            _listener = null;
        }
        _root = null;
        _icon = null;
        _value = null;
    }

    private static Control MakeHud()
    {
        // 右上角锚定，图标放在原侵蚀文字的位置，数值接在图标右侧。
        var root = new Control
        {
            Name = "LilyGlobalErosionHud",
            AnchorLeft = 1f,
            AnchorRight = 1f,
            OffsetLeft = -580,
            OffsetTop = 4,
            OffsetRight = -350,
            OffsetBottom = 60,
            GrowHorizontal = Control.GrowDirection.Begin,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };

        _icon = new TextureProgressBar
        {
            Name = "Icon",
            Position = new Vector2(0f, 4f),
            Size = new Vector2(48f, 48f),
            MinValue = 0f,
            MaxValue = ErosionManager.MaxErosion,
            FillMode = (int)TextureProgressBar.FillModeEnum.BottomToTop,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            TextureUnder = GD.Load<Texture2D>(LilyAssetPaths.ErosionHudIconPath),
            TextureProgress = GD.Load<Texture2D>(LilyAssetPaths.ErosionHudIconPath),
            TintUnder = new Color(0.82f, 0.86f, 0.9f, 0.58f),
            TintProgress = new Color(0.92f, 0.3f, 0.24f, 0.98f),
        };
        root.AddChild(_icon);

        _value = new Label
        {
            Name = "Value",
            Position = new Vector2(68f, 10f),
            Size = new Vector2(150f, 50f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _value.AddThemeColorOverride("font_color", new Color(1f, 0.26f, 0.2f));
        _value.AddThemeColorOverride("font_outline_color", new Color(0.16f, 0.12f, 0.1f));
        _value.AddThemeConstantOverride("outline_size", 4);
        _value.AddThemeFontSizeOverride("font_size", 28);
        root.AddChild(_value);

        root.MouseEntered += ShowErosionTip;
        root.MouseExited += HideErosionTip;
        return root;
    }

    private static void ShowErosionTip()
    {
        if (_root == null || !GodotObject.IsInstanceValid(_root)) return;
        NHoverTipSet.Remove(_root);
        NHoverTipSet.CreateAndShow(
            _root,
            LilyKeywordHoverTips.FromText("侵蚀"),
            HoverTip.GetHoverTipAlignment(_root));
    }

    private static void HideErosionTip()
    {
        if (_root == null || !GodotObject.IsInstanceValid(_root)) return;
        NHoverTipSet.Remove(_root);
    }

    private static void UpdateText()
    {
        if (_root == null || !GodotObject.IsInstanceValid(_root)) return;

        int erosion = ErosionManager.Erosion;
        if (_icon != null && GodotObject.IsInstanceValid(_icon))
        {
            _icon.Value = erosion;
            float ratio = Mathf.Clamp((float)erosion / ErosionManager.MaxErosion, 0f, 1f);
            _icon.TintProgress = Colors.White.Lerp(new Color(0.95f, 0.16f, 0.12f), ratio);
        }
        if (_value != null && GodotObject.IsInstanceValid(_value))
        {
            _value.Text = $"{erosion}/{ErosionManager.MaxErosion}";
        }
    }
}
