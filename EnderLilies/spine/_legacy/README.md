# 一代 Spine 源文件（等待转换为 Spine 4.3）

本目录存放从一代 Slay1 mod 工程 `D:\slay test\slay\src\main\resources\ExampleModResources\img\char\`
复制过来的 Spine 3.8.99 源文件。

**这个目录带有 `.gdignore`，Godot 完全不会处理它**，所以：
- 不会被 import system 扫描
- 不会生成 `.import` 文件
- 不会被打包进 `EnderLilies.pck`
- 不占游戏运行资源

目录仅作为"转换源"保留，方便你用 Spine 编辑器打开。

## 转换流程

二代 `spine-godot-extension` 要求 **Spine 4.3** 格式。每套素材需要：

1. **Spine 编辑器**打开 `.json`（或先导入 `.json` + `.atlas`）
2. 升级 project version 到 4.3
3. `File → Export` 选 **Binary (.skel)** 格式
4. 导出 `skel` + `atlas` + `png` 三件套

## 目标路径

转换完的**新版 4.3 文件**放到上层对应目录：

| 源（此目录）| 目标（上层 spine/） |
|---|---|
| `_legacy/lily_erosion/p000{N}_Lily.json` | `lily_erosion/p000{N}_Lily.{skel,atlas,png}` |
| `_legacy/flowers/{white,red}.json` | `flowers/{white,red}.{skel,atlas,png}` |
| `_legacy/guardians/blackknight.json` | `guardians/blackknight.{skel,atlas,png}` |
| `_legacy/guardians/ciel.json` | `guardians/ciel.{skel,atlas,png}` |

## 创建 tres

放好 skel/atlas/png 后，在 Godot 编辑器里每一套创建一个 `SpineSkeletonDataResource` tres：

1. FileSystem 面板右键 `.skel` → `New Resource` → `SpineSkeletonDataResource`
2. 命名按代码约定：
   - `lily_erosion/p000{N}_lily_spine_data.tres`
   - `flowers/white_spine_data.tres` / `red_spine_data.tres`
   - `guardians/blackknight_spine_data.tres` / `ciel_spine_data.tres`
3. 双击 tres → 把同目录的 `.atlas` 拖到 `atlas_res`，`.skel` 拖到 `skeleton_file_res`
4. 保存

代码会自动 Load 这些 tres；不在位的先回退到默认（tier 0 / 静态头像 / 无花），
在位即自动启用。**不需要改任何 C# 代码或 tscn 文件**。

## 转换完毕后

确认游戏里视觉正常后，此目录可以整个删除（一代源文件不再需要）。
