using Godot;
using System;

namespace EnderLilies.Scripts.Character;

// 确保在 Godot 里把这个脚本挂在根节点 LilyCharacter 上
public partial class LilyVisuals : Node2D 
{
	public override void _Ready()
	{
		// 延迟执行，确保 Spine 节点加载完毕
		CallDeferred(nameof(SetupLilyVisuals));
	}

	private void SetupLilyVisuals()
	{
		// 1. 抓取 Spine 节点 (Node2D 类型是 Godot 内置的，不会报红)
		var spineNode = GetNodeOrNull<Node2D>("%Visuals");
		if (spineNode == null) return;

		// 2. 转向：莉莉原本面向左，翻转后面向右
		spineNode.Scale = new Vector2(-1.0f, 1.0f);

		// 3. 换装逻辑 (全部使用 Call 绕过 Spine 插件在 C# 里的引用问题)
		try 
		{
			var skeleton = spineNode.Call("get_skeleton").As<GodotObject>();
			var skeletonDataRes = spineNode.Call("get_skeleton_data_res").As<GodotObject>();
			var skeletonData = skeletonDataRes.Call("get_skeleton_data").As<GodotObject>();

			// 实例化新皮肤对象 (SpineSkin)
			var customSkin = ClassDB.Instantiate("SpineSkin").As<GodotObject>();

			// 寻找你的皮肤名 (根据你一代的逻辑)
			// 请确保名字 p0001_Lily 和 _Meat_Head_0 在你的预览列表里存在
			var baseBody = skeletonData.Call("find_skin", "p0001_Lily").As<GodotObject>();
			var headFlower = skeletonData.Call("find_skin", "_Meat_Head_0").As<GodotObject>();

			if (baseBody != null) customSkin.Call("add_skin", baseBody);
			if (headFlower != null) customSkin.Call("add_skin", headFlower);

			// 穿上拼好的皮肤
			skeleton.Call("set_skin", customSkin);
			skeleton.Call("set_slots_to_setup_pose");

			GD.Print("--- [LilyVisuals] 转身与换装完成 ---");
		}
		catch (Exception e)
		{
			GD.PrintErr("--- [LilyVisuals] 初始化失败: " + e.Message);
		}
	}
}
