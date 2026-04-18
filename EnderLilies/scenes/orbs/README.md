# Orb Spine 场景模板

本目录用于放置召唤守护者（Orb）的 Godot 场景。代码里 `BlackKnightOrb.ModSpriteScenePath` /
`CielGuardianOrb.ModSpriteScenePath` 默认指向：

- `res://EnderLilies/scenes/orbs/black_knight_orb_visuals.tscn`
- `res://EnderLilies/scenes/orbs/ciel_guardian_orb_visuals.tscn`

**当这两个 .tscn 存在时**，Orb 自动启用 Spine 动画（和莉莉主体人物一样的集成方式）；
**不存在时**，代码回落到静态 `Frame.png + 头像.png` 展示（当前状态）。

## 构建步骤（参考 lily_visuals.tscn）

### 1. 转换 Spine 数据
一代 `blackknight.atlas/json/png` 和 `ciel.atlas/json/png` 是 Spine 3.8 格式，
二代 Godot 插件需要导入为 `SpineSkeletonDataResource (.tres)`。具体转换流程
（Spine Editor 重新导出、Godot 插件导入）由你处理。

转换后放到：
```
res://EnderLilies/spine/black_knight_orb_spine_data.tres
res://EnderLilies/spine/ciel_guardian_orb_spine_data.tres
```

### 2. 创建 tscn
参考 `res://EnderLilies/scenes/lily_visuals.tscn` 的格式。两个文件各自需要一个名叫
**Visuals**（或任意能被 `HasMethod("get_animation_state")` 识别的 SpineSprite）的子节点。
示例结构：

```
[gd_scene load_steps=2 format=3]

[ext_resource type="SpineSkeletonDataResource" path="res://EnderLilies/spine/black_knight_orb_spine_data.tres" id="1_spine"]

[node name="BlackKnightOrb" type="Node2D"]

[node name="Visuals" type="SpineSprite" parent="."]
skeleton_data_res = ExtResource("1_spine")
preview_skin = "s5000_Unknown"     # 对应一代 BlackKnightOrb 的皮肤名
preview_animation = "s5000_Unknown/idle"
unique_name_in_owner = true
```

### 3. 皮肤 / 动画命名
一代代码里用到的皮肤/动画名（直接从 `BlackKnightOrb.java`、`CielOrb.java` 复制）：

- 黑骑士 idle: `s5000_Unknown/idle`
- 黑骑士奥义: `s5000_Unknown/attack_SP_Lv3`
- 席尔 idle: `e5020_Old_Sister/idle`
- 席尔奥义: `e5020_Old_Sister/attack_A`

`CustomOrbModel.DefaultSpineAnim` 默认值为 `"idle_loop"`，黑骑士/席尔应在各自子类里
覆写（已经在对应 `.cs` 文件里预留了这个虚属性）：

```csharp
public override string DefaultSpineAnim => "s5000_Unknown/idle";
```

### 4. 奥义动画（可选）
当玩家点击满槽 Orb 时，`NOrbUltimatePatch` 先调用 `orb.Trigger()` 再 `orb.Evoke(ctx)`。
若要在 Evoke 里同时切换 Spine 动画，可在 `BlackKnightOrb.Evoke` / `CielGuardianOrb.Evoke`
里通过 `Triggered` 事件 / 直接在 NOrb 层查找 SpineSprite 节点调用 `set_animation`。
具体实现可等 tscn 就位后再补。

## 验证
Spine 场景到位后，进游戏右键黑骑士 / 席尔守卫，应该能看到完整的 Spine 动画
（取代静态头像）。不需要改 C# 代码，只改这两个 tscn 路径下的资源。
