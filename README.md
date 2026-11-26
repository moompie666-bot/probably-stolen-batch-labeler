# Probably Stolen 批量标签机

用普通标签机批量修改属性标签，或用蓝色标签机批量改名。兼容性检查使用 Steam 版 `100-Rev13`（构建 `26525552`）。

## 下载与安装

1. 下载 [BatchLabeler-v1.0.0.zip](https://github.com/moompie666-bot/probably-stolen-batch-labeler/releases/download/v1.0.0/BatchLabeler-v1.0.0.zip)。
2. 退出游戏，把 ZIP 内的 `Mods` 文件夹合并到 Probably Stolen 安装目录。
3. 打开游戏主菜单的 **改装件**，激活 **批量标签机 / Batch Labeler**，然后重启游戏。

## 使用

在物品栏右键标签机，选 **使用**，再点一件样品。选好属性标签或输入名称后，点 **批量应用到同款**，核对预览再确认。蓝色标签机留空可以清除名称。

批量范围是同一库存格区内归你所有、物品 ID 相同的物品。物品栏、展示柜和其他容器各算一个格区。普通标签机优先同步本次改动的字段。直接点击批量按钮会预览样品当前的可编辑标签。取消批量操作会保留样品已发生的单件编辑。

## 构建

用 Roslyn 的 .NET Framework 版 `csc.exe`，例如 NuGet `Microsoft.Net.Compilers.Toolset` 中的 `tasks/net472/csc.exe`。编译引用来自本机游戏安装，输出到 `dist/BatchLabeler`。

```powershell
.\build.ps1 -GameDirectory 'D:\steam\steamapps\common\Probably Stolen' -Compiler 'C:\path\to\Roslyn\csc.exe'
```
