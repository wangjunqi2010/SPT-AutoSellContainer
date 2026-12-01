# AutoSellContainer

[中文](README.md) | [English](README_EN.md)

一个适用于《逃离塔科夫》单机版 **SPT 4.1.6**（EFT `0.16.9.40743` / BepInEx `5.4.23.5`）的轻量级 BepInEx 客户端 Mod。支持在商人界面一键把背包/弹挂内的全部物品批量摆上交易桌，并提供快捷卸弹匣热键。

## 功能特性

### 1. 批量上架容器内物品（默认热键：`Alt + S`）
- **使用方式**：打开任意商人的交易界面（`TraderScreen`），将鼠标悬停在背包、弹挂或其他带格子的容器上，按下 `Alt + S`。
- **递归收集**：自动递归遍历容器及嵌套子容器内的所有最底层物品（叶子物品），跳过仍装有物品的子容器，且**不会误卖外层容器本身**。
- **自动过滤与分批装填**：自动校验当前商人是否收购该物品（跳过拒收物品），每帧装填 25 件，避免卡顿。
- **交易桌满时自动暂停**：若交易桌放不下（连续 5 次装填失败），会自动停止并弹出提示，玩家点击 `DEAL` 成交后，再按一次 `Alt + S` 即可继续装填剩余物品。
- **安全成交**：本 Mod 只负责把物品摆上交易桌，**不会自动点击成交**，请核对价格后手动点击 `DEAL`。

### 2. 快捷卸弹匣（默认热键：`Alt + X`）
- **使用方式**：将鼠标悬停在任意弹匣上，按下 `Alt + X`，即可直接触发游戏原生的卸弹操作，将弹匣内子弹全部卸出。
- **适用范围**：局内（战局中）与局外（仓库界面）均可用。

### 3. 运行时反射设计 & 诊断日志
- 核心逻辑全部集中在 `AutoSellContainer_Combined.cs`，对 EFT 游戏内部 API 采用运行时反射调用（`HarmonyLib.AccessTools`），降低版本微调带来的编译耦合。
- 启动时默认将关键游戏 API 签名输出到 `BepInEx\LogOutput.log`（可在配置中关闭），方便排查兼容性问题。

---

## 兼容性

- **已验证版本**：SPT `4.1.6`（EFT `0.16.9.40743`，BepInEx `5.4.23.5`）—— 批量上架与快捷卸弹匣两项功能均已实测可用。
- **其他版本**：其他 SPT 4.x 版本请自行测试；不兼容 SPT 3.x（SPT 4.x 已移除旧版 `Aki.Reflection.dll` 并改用 `spt-reflection.dll`）。

---

## 玩家安装指南

本 Mod 为纯客户端插件（BepInEx Plugin），无需服务端组件。

1. 从本仓库的 **Releases** 页面下载 `AutoSellContainer.dll`（或按下方“从源码构建”自行编译得到 `bin\AutoSellContainer.dll`）。
2. 将 `AutoSellContainer.dll` 复制到你的 SPT 游戏目录下的 BepInEx 插件文件夹中：
   ```text
   <SPT安装目录>\BepInEx\plugins\AutoSellContainer.dll
   ```
   （也可以放在子文件夹 `<SPT安装目录>\BepInEx\plugins\AutoSellContainer\AutoSellContainer.dll` 中。）
3. 启动游戏。若安装成功，可在 `<SPT安装目录>\BepInEx\LogOutput.log` 中看到类似日志：
   ```text
   [Info   :AutoSellContainer] [AutoSell] v3.1.0 loaded. Sell=S + LeftAlt | Unload=X + LeftAlt
   ```

---

## 配置项

首次运行游戏后，BepInEx 会自动生成配置文件：
```text
<SPT安装目录>\BepInEx\config\com.custom.autosellcontainer.cfg
```
你也可以在游戏内按 **`F12`** 打开 BepInEx Configuration Manager 直接修改：

| 分组 | 配置项 | 默认值 | 说明 |
| :--- | :--- | :--- | :--- |
| `Hotkeys` | `Sell` | `S + LeftAlt` | 批量上架热键（商人界面悬停容器触发） |
| `Hotkeys` | `Unload` | `X + LeftAlt` | 快捷卸弹匣热键（悬停弹匣触发） |
| `Diagnostics` | `DumpApiOnStartup` | `true` | 启动时是否将用到的游戏 API 成员清单写入 `LogOutput.log`（日常使用可设为 `false` 减少日志量） |

---

## 从源码构建

### 前置要求
- 已安装 [.NET SDK](https://dotnet.microsoft.com/download)（支持构建 `net472`，项目已引用 `Microsoft.NETFramework.ReferenceAssemblies`，在 Windows / Linux / WSL 环境下均可编译）。
- 本地已安装 SPT 4.1.6（编译时需要引用游戏目录中的 `Assembly-CSharp.dll`、`Comfort.dll`、`UnityEngine*.dll`、`BepInEx.dll`、`0Harmony.dll` 与 `spt-reflection.dll`）。

### 构建步骤

在项目根目录运行以下命令，通过 `-p:EftDir` 指定你的本地 SPT 游戏根目录：

**Windows (PowerShell / CMD):**
```powershell
dotnet build -c Release -p:EftDir="C:\Games\SPT"
```

**Linux / WSL:**
```bash
dotnet build -c Release -p:EftDir="/mnt/e/GAME/EFT"
```

### 构建产物位置

构建完成后，生成的 Mod 文件位于：
```text
bin\AutoSellContainer.dll
```
（同目录下还会生成用于调试的 `bin\AutoSellContainer.pdb`，普通玩家只需复制 `AutoSellContainer.dll` 到 `<SPT安装目录>\BepInEx\plugins\` 即可。）

---

## 项目结构

```text
AutoSellContainer/
├── AutoSellContainer.csproj       # 插件项目文件（目标框架 net472，仅编译核心整合文件）
├── AutoSellContainer_Combined.cs  # 插件完整源码（v3.1.0）
├── _tools/
│   └── ApiDump/                   # 离线 API 导出工具（基于 Mono.Cecil，用于后续版本适配排查）
├── .gitignore
├── LICENSE                        # MIT 开源协议
├── README.md                      # 中文说明文档
└── README_EN.md                   # English README
```

---

## 问题排查

如果在新版本或特定环境下某项功能未生效：
1. 确认配置文件中 `Diagnostics.DumpApiOnStartup = true`。
2. 重启游戏并复现一次操作。
3. 将 `<SPT安装目录>\BepInEx\LogOutput.log` 附在 Issue 中提交反馈。

---

## 开源协议

本项目基于 [MIT License](LICENSE) 开源。
