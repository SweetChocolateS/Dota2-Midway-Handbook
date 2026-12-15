# 迷乱奇境手册

> **开发与上传声明**　本应用完全由 AI 独立开发。用户仅提出需求，未参与任何代码编写。源码提交、文件上传和版本发布也均由 AI 独立完成。

在 Windows 上离线查询 Dota 2「迷乱奇境」的英雄装备池、古董配方、纪念品和强化数值。也可以导入游戏成就截图，查看还差哪些物品、用哪些英雄能补齐。

**[下载 Windows 版 v1.0](https://github.com/SweetChocolateS/Dota2-Midway-Handbook/releases/download/v1.0/Dota2-Midway-Handbook-v1.0-Windows.zip)** · [使用说明](使用说明.txt) · [版本发布页](https://github.com/SweetChocolateS/Dota2-Midway-Handbook/releases)

解压下载的 ZIP，双击 `迷乱奇境手册.exe` 即可运行。程序使用 Windows 自带的 WPF 和 .NET Framework 4.x，无需启动 Dota 2。

![手册界面，查询水晶室女的装备池和古董配方](preview.png)

## 用手册查什么

| 想查的内容 | 操作 |
| --- | --- |
| 某个英雄能出哪些装备 | 在「英雄」页搜索中文名、拼音或简称，比如 `CM`。古董和普通成装分栏展示。 |
| 一个散件能合成什么 | 点开成装配方中的散件，查看直接合成和后续合成路线。 |
| 开局能拿哪些纪念品 | 在英雄的「纪念品池」里勾选「只看开局」。存疑的搭配会单独标注。 |
| 技能和纪念品怎么强化 | 打开「强化百科」，查看普通、罕见、稀有、传说和远古各档数值。 |
| 剩下的成就选谁做 | 在「收集进度」筛选未收集项，按能补齐的缺项数量选英雄。也可以批量勾选、反选或撤销。 |

## 导入成就截图

1. 在游戏里把鼠标移到成就进度的提示图标上，用 `Win + Shift + S` 截下完整图标区。纪念品要截全 12 列、16 行，最后一行只有 4 个图标。
2. 切回手册按 `Ctrl + V`，核对识别结果。遇到误识别，可以点对应条目更正。
3. 选择「只补勾」保留已有进度，或者用「按截图同步」更新对应类别。确认前不会修改存档。

截图在本机处理。进度保存在 `%LOCALAPPDATA%\MidwayAtlas\collection.json`，同一 Windows 用户下的多个 Steam 账号共用一份进度。程序不读取游戏进程或 Steam 账号。

## 从源码编译

在装有 .NET Framework 4.x 和 WPF 的 Windows 电脑上，进入仓库根目录，打开 Windows PowerShell 5.1。

```powershell
.\build.ps1
```

构建脚本会从 `icons.zip` 解出 616 张图标，将图标、数据和界面资源嵌入 `bin\迷乱奇境手册.exe`。构建不需要联网。用下面的命令运行内置检查，测试存档与个人进度隔离。

```powershell
& '.\bin\迷乱奇境手册.exe' --verify .\qa | Out-Null
Get-Content .\qa\verification.txt -Encoding UTF8
```

## 数据范围

v1.0 对应 Dota 2 客户端 **Build 7034**，收录 31 位英雄、182 件物品、130 条合成路线及 184 件纪念品。数据随手册版本发布，游戏更新后可能有差异。开局规则与远古数值的说明见[使用说明](使用说明.txt)。

本项目是非官方玩家工具。Dota 2 名称及游戏图像归 Valve 所有。可查阅[数据来源](data-sources.json)和[图标来源](image-sources.json)。
