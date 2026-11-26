# Probably Stolen 模组合集

包含 **Probably Stolen** 的实用扩展模组：

- **Batch Labeler（批量标签机）**：用普通标签机批量修改属性标签，或用蓝色标签机批量改名。
- **Instant Appraisal（一键鉴定真实品质）**：悬浮查看真实品质/真假词条/鉴定行真值，并支持一键揭示与自动填入鉴定价格。
- **Paged Warehouse（翻页主仓库扩容）**：开局即享 **6 页 × (24 × 10) = 1440 格** 翻页主仓库（保持原版宽度不遮挡垃圾箱），含原生像素风页面切换栏、快捷键、自动跨页入库及存档持久化。

兼容性检查使用 Steam 版 `100-Rev13`（构建 `26525552`）。

## 下载与安装

1. 前往 [Releases](https://github.com/moompie666-bot/probably-stolen-batch-labeler/releases) 下载最新压缩包（或直接从 [BatchLabeler-v1.0.0.zip](https://github.com/moompie666-bot/probably-stolen-batch-labeler/releases/download/v1.0.0/BatchLabeler-v1.0.0.zip) 获取 v1.0.0）。
2. 退出游戏，把模组文件夹复制到游戏安装目录下的 `Mods\`（例如 `D:\SteamLibrary\steamapps\common\Probably Stolen\Mods\`）。
3. 打开游戏主菜单的 **改装件 / Mods**，勾选启用需要的模组，然后重启游戏。
   - **重要提示**：若此前安装过 15 行的 `Main Warehouse Expansion`，请与 **Paged Warehouse** 互斥使用（在 **改装件** 中禁用旧版 15 行扩容）；**Paged Warehouse** 会自动把旧存档溢出（第 10 行及以下）的物品迁移到第 2–5 页。

## 模组功能说明

### 1. 批量标签机 / Batch Labeler

在物品栏右键标签机，选 **使用**，再点一件样品。选好属性标签或输入名称后，点 **批量应用到同款**，核对预览再确认。蓝色标签机留空可以清除名称。

批量范围是同一库存格区内归你所有、物品 ID 相同的物品。物品栏、展示柜和其他容器各算一个格区。普通标签机优先同步本次改动的字段。直接点击批量按钮会预览样品当前的可编辑标签。取消批量操作会保留样品已发生的单件编辑。

### 2. 一键鉴定真实品质 / Instant Appraisal

- **悬浮透视真实品质**（默认开启，按 `F8` 切换）：在物品悬浮提示框底部直接显示所有特征词条的真实品质（含真假对比、隐藏词条、金锭纯度、耐久度、年份酒以及鉴定行物品 `APPRAISAL_ITEM` 的真实基准价值）。
- **一键鉴定**（按 `F7` 或点击 HUD / 谈判界面 / 鉴定台上的 **一键鉴定** 按钮）：
  - 揭示场上所有物品的隐藏词条；
  - 对非玩家自有物品（顾客/待交易物品）直接暴露伪造词条与真实品质（保留玩家自己贴在自有物品上的虚假标签）；
  - 若打开了鉴定台（`InspectionUIManager`），自动把鉴定行真实价值填入估值输入框。

### 3. 翻页主仓库扩容 / Paged Warehouse

- **开局满容翻页**：开局直接拥有 `6` 页主仓库（每页保持原版宽度 `24 × 10` = `240` 格，共 `1440` 格），既大幅扩容又不会挤占或遮挡主仓库左侧的垃圾箱，且小仓库/苦行开局均可正常切换页面。
- **操作方式**：点击主仓库顶部居中的 `1`–`6` 页码及 `<` / `>` 按钮，或使用快捷键 `PageUp` / `PageDown` / `[` / `]` 翻页（不与输入框冲突）。
- **智能入库与检索**：收购、收货或任务入库当前页放不下时，会自动尝试放入其他有空位的仓库页；全仓库检索、盘点与谈判/展示均可覆盖全部页面。
- **存档与兼容**：保存游戏时将所有页面的物品及特征完整写入存档，读档时精准还原到原所在页和坐标；兼容清理 `EmporiumEntry` 的视觉位置，并自动将旧版 28 列或 15 行主仓库存档的溢出物品迁移到第 2–6 页。

## 构建

编译引用来自本机游戏安装，输出到 `dist/<ModName>`：

- 构建全部 3 个模组（需要 Roslyn 的 .NET Framework 版 `csc.exe`，例如 NuGet `Microsoft.Net.Compilers.Toolset` 中的 `tasks/net472/csc.exe`，因为 `BatchLabeler.cs` 使用了 C# 7 语法）：

```powershell
.\build.ps1 -GameDirectory 'D:\SteamLibrary\steamapps\common\Probably Stolen' -Compiler 'C:\path\to\Roslyn\csc.exe'
```

- 仅构建 `InstantAppraisal` 与 `PagedWarehouse`（兼容 Windows 自带的 `.NET Framework 4.x` `csc.exe`）：

```powershell
.\build.ps1 -GameDirectory 'D:\SteamLibrary\steamapps\common\Probably Stolen' -Compiler 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' -Mods InstantAppraisal,PagedWarehouse
```
