# 商店 / 火堆场景说明

`LilyCharacter` 在 `CustomMerchantAnimPath` / `CustomRestSiteAnimPath` 里指向：

```
res://EnderLilies/scenes/lily_merchant.tscn
res://EnderLilies/scenes/lily_rest_site.tscn
```

这两个 tscn **必须由 Godot 编辑器创建**——因为它们需要把根节点的 *type* 设为游戏内建的 C#
类 `NMerchantCharacter` / `NRestSiteCharacter`，Cascade 直接生成的文本文件会缺少 Godot
编辑器自动注入的元数据，首次加载可能报错。

## lily_merchant.tscn（商店用）

### Godot 编辑器操作
1. 新建场景（Scene → New Scene）
2. 根节点 → Other Node → 搜索 `NMerchantCharacter`，创建
3. 重命名根节点为 `LilyMerchant`
4. 添加子节点：Other Node → 搜索 `SpineSprite`，创建（名字随意，放在根下作为第一个子节点即可）
5. 在 Inspector 里把 `SpineSprite.skeleton_data_res` 指向 `res://EnderLilies/spine/lily_spine_data.tres`
6. 预览动画设成 `locomotion/idle`（保证编辑器里能看到）
7. 保存为 `res://EnderLilies/scenes/lily_merchant.tscn`

### 运行时行为
`NMerchantCharacter._Ready()` 会调用 `PlayAnimation("relaxed_loop", loop: true)`：

- **如果你的 Spine 数据里有 `relaxed_loop` 动画**：自动播放
- **如果没有**：会 fallback 失败、保持静止。若希望有动画，需要在 Spine 编辑器里新增一条
  叫 `relaxed_loop` 的 idle 动画（或者 Harmony patch `NMerchantCharacter._Ready` 替换动画名——
  如需要我再写）

## lily_rest_site.tscn（火堆用）

### 必需的子节点结构
`NRestSiteCharacter._Ready()` 会通过以下 `GetNode` 访问节点，缺一不可：

```
LilyRestSite (NRestSiteCharacter)
├── ControlRoot (Control)
├── %Hitbox (Control, Unique Name = on)
├── %SelectionReticle (NSelectionReticle, Unique Name = on)
├── %ThoughtBubbleLeft (Control, Unique Name = on)
├── %ThoughtBubbleRight (Control, Unique Name = on)
└── [SpineSprite 节点若干]  — 被 GetChildSpineNodes() 遍历并播放 overgrowth_loop / hive_loop / glory_loop
```

### 最简搭建步骤
1. 参考 STS2 内置的任一角色火堆场景（例如 `res://scenes/rest_site/characters/ironclad_rest_site.tscn`），
   在 Godot 编辑器里打开 → Scene → Save Scene As... 另存为 `res://EnderLilies/scenes/lily_rest_site.tscn`
2. 把其中的 SpineSprite 的 `skeleton_data_res` 换成 `res://EnderLilies/spine/lily_spine_data.tres`
3. 若 Lily 的 Spine 没有 `overgrowth_loop` / `hive_loop` / `glory_loop` 动画：
   - 推荐做法：在 Spine 编辑器里把 `locomotion/idle` 另存 3 份，分别重命名为上述三个名字
   - 不想改 Spine：用 Harmony patch 覆盖 `NRestSiteCharacter._Ready` 的 `animationName` 逻辑（我可以写）

## Fallback 方案（最小改动）

**如果你暂时不想建这两个场景**，直接回退到 `lily_visuals.tscn`：

把 `LilyCharacter.cs` 的两行改成
```csharp
public override string CustomMerchantAnimPath => "res://EnderLilies/scenes/lily_visuals.tscn";
public override string CustomRestSiteAnimPath => "res://EnderLilies/scenes/lily_visuals.tscn";
```

**但 `lily_visuals.tscn` 的根节点是 `Node2D`，不是 `NMerchantCharacter` / `NRestSiteCharacter`**。
`PreloadManager.Cache.GetScene(...).Instantiate<NMerchantCharacter>(...)` 的强制类型转换会失败 →
控制台报错、fallback 到铁甲（当前现象）。

所以**必须建这两个 tscn，根节点类型必须对**。
