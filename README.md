# Win10SearchBox · Win10 轻量任务栏搜索框

![Win10SearchBox](docs/images/banner.png)

**把轻量搜索框放回任务栏：应用、文件与系统设置，一框直达。**

[English](README.en.md) · 当前版本 v1.5.9 · C# WinForms · .NET Framework 4.8 · Windows 10 x64 · MIT

> Win10SearchBox 是一个用 C# WinForms 编写的 Windows 10 任务栏搜索框。文件搜索基于 [Everything](https://www.voidtools.com/) 的 NTFS 索引（通过 Everything64.dll 的 IPC SDK），不依赖 Windows 自带搜索。

## 界面预览

![Win10SearchBox 界面示意](docs/images/overview.png)

> 图片为**界面示意图 · 演示数据 / UI mockup**；实际结果来自你电脑上的开始菜单、Everything 索引与内置设置项。

## 功能亮点

- **嵌入任务栏左侧的搜索框**：白底圆角胶囊外观，聚焦时显示蓝色描边；结果用自绘卡片弹窗展示。
- **分组结果**：按「应用 → 文件/文件夹 → 设置」分组，每组最多显示 8 条；支持上下键选择、回车/单击打开、`Esc` 或点击别处收起，滚轮/滚动条查看更多。
- **完整的右键操作（v1.5.7+）**：右键任一结果可「打开文件所在位置」（在资源管理器中打开所在文件夹并选中该文件）、「打开」、「复制完整路径」；选中结果后按 `Ctrl+Enter` 也可直接打开所在文件夹。
- **右键菜单稳定性修复（v1.5.8 / v1.5.9）**：
  - v1.5.8 修复了右键菜单在结果弹窗隐藏时没有随之关闭的问题；
  - **v1.5.9 修复了右键菜单弹出约 0.3 秒后被打断或消失的问题**：菜单打开期间，结果弹窗的周期定位与置顶逻辑不再重入并抢回搜索框焦点；从菜单打开文件夹或复制路径后，也不会把焦点从当前前台应用抢回来。
- **应用搜索**：覆盖开始菜单快捷方式、内置命令，以及可直接搜索到的可执行文件/快捷方式（`.exe/.com/.bat/.cmd/.msc/.lnk/.url/.appref-ms`）。
- **文件搜索**：调用 Everything 索引，最多取前 2000 条，过滤掉开发/系统/脚本类扩展名后显示前 500 条文件结果。
- **常用设置入口**：内置显示、声音、网络、蓝牙、电源、Windows 更新等常用入口，直接打开对应的 `ms-settings:` 页面。
- **自动就绪与全屏避让**：启动时自动确保 Everything 客户端和索引服务就绪；检测到全屏应用或游戏时自动隐藏搜索框，退出全屏后恢复。

## 版本记录（近期）

| 版本 | 改动 |
|---|---|
| **v1.5.9** | 修复右键菜单弹出约 0.3 秒后被打断/消失；菜单打开期间不抢焦点；从菜单定位文件或复制路径后不把焦点从前台应用抢回；新增可选诊断日志 `trace.on` |
| v1.5.8 | 结果弹窗隐藏时同步关闭右键菜单 |
| v1.5.7 | 结果右键菜单：打开文件所在位置、打开、复制完整路径；`Ctrl+Enter` 打开所在文件夹 |

当前源码程序集版本为 **1.5.9.0**（见 `src\Program.cs`）。

## 工作原理

```text
用户输入
  ├─ 应用/命令：开始菜单快捷方式、内置命令、可执行文件与快捷方式
  ├─ 文件/文件夹：Everything64.dll（IPC SDK）→ Everything NTFS 索引 → 过滤/截取
  └─ 设置：内置常用 ms-settings: 入口
        ↓
  分组排序 → 结果卡片（每组最多 8 条）→ 回车 / 单击 / 右键操作
```

- **界面层**（`SearchForm.cs`）：将搜索框嵌入任务栏左侧，管理焦点、窗口钩子、结果弹窗、右键菜单、全屏检测与 Everything 启动逻辑。
- **搜索层**（`SearchEngine.cs`）：汇总应用、设置与文件结果，负责过滤、排序与分组。
- **Everything 接口**（`EverythingApi.cs`）：对 `Everything64.dll` 的 P/Invoke 封装，发送查询并接收结果。
- **单实例**：`Program.cs` 使用命名互斥量保证同一时间只运行一个 Win10SearchBox 实例。

### 诊断日志（开发者选项）

从 v1.5.9 起，源码中包含一个轻量的 `TraceLog` 设施：只有当程序目录下存在名为 `trace.on` 的文件时才会启用，启用后会把菜单/焦点/弹窗相关的事件写入程序目录下的 `trace.log`。默认没有 `trace.on`，不会创建日志文件，对普通使用没有影响。排查右键菜单或焦点问题时可以手动放置该文件，排查后删除即可。

## 环境要求

- Windows 10 x64（开发与验证环境为 Windows 10 22H2 / 19045）。
- .NET Framework 4.8（系统自带；编译使用 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`）。
- [Everything 1.4.1.1032 x64](https://www.voidtools.com/downloads/) 客户端与 Everything SDK。仓库只带运行时需要的 `vendor\sdk\dll\Everything64.dll`，不包含 Everything 主程序与安装包。
- Everything 的索引服务（Windows 服务 `Everything`）需为运行状态；Win10SearchBox 启动时会尝试拉起或恢复它。
- 当前布局按主显示器 1920×1080、100% DPI、单屏设计（源码使用固定坐标嵌入任务栏）。

## 构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

构建脚本会调用 .NET Framework 4.8 的 `csc.exe`（x64、winexe、优化）编译 `src` 下的源文件，并将 `vendor\sdk\dll\Everything64.dll` 复制到输出目录。默认输出：

```text
dist\Win10SearchBox.exe
dist\Everything64.dll
```

把这两个文件放在同一目录即可运行 `Win10SearchBox.exe`。可选参数 `-OutputDir` 用于指定其它输出目录。脚本结束时会打印 exe 大小与 SHA256。

### 可选：开机自启

Win10SearchBox 本身不写自启项；如需要，可在 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 添加一个名为 `Win10SearchBox` 的字符串值，数据为你的 exe 完整路径，例如：

```powershell
New-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name Win10SearchBox `
  -Value '"C:\path\to\Win10SearchBox.exe"' -PropertyType String -Force
```

（请把示例路径替换为你的实际路径。）

## 运行与配置

- **Everything 路径**：源码中写有 Everything 客户端的默认启动路径。如果你的安装位置不同，请修改 `src\SearchForm.cs` 中启动 Everything 的路径常量与回退路径，再重新编译。Everything 必须先安装，仓库里的 `Everything64.dll` 只是 SDK 运行时库，不是 Everything 客户端。
- **系统搜索保留原样**：Win10SearchBox 不是 Windows 原生搜索组件，也不会自动隐藏或卸载系统自带搜索。若要整体替代系统搜索框，请自行调整任务栏/搜索设置；不熟悉的话建议保留 Windows 搜索原样，仅运行本程序试用。
- **本地数据**：首次运行会在 `%LOCALAPPDATA%\Win10SearchBox` 下保存配置/缓存；如需彻底卸载，退出程序后删除该目录与程序目录即可。
- **展开搜索**：把鼠标移到任务栏搜索框并点击，直接输入应用名、文件名或设置关键词；方向键选择结果，回车打开，`Esc` 关闭；右键结果使用上下文菜单。

## 仓库结构

```text
src/
  Program.cs              入口、单实例互斥量、程序集版本
  SearchForm.cs           任务栏搜索框与结果弹窗 UI、窗口钩子、焦点与诊断、Everything 启动
  SearchEngine.cs         应用/设置/文件搜索、结果过滤、排序与分组
  EverythingApi.cs        Everything64.dll 的 P/Invoke 封装
  app.manifest            asInvoker + DPI aware 清单
vendor/
  sdk/dll/Everything64.dll  Everything SDK 运行时库（随 exe 放置）
build.ps1                 一键编译脚本（csc + 复制 DLL + 校验信息）
docs/images/              README 示意图
LICENSE                   MIT License
```

验证截图、探针脚本、历史 exe 和日志属于本地开发产物，不提交到仓库。

## 已知限制

- 输入英文时若搜狗输入法处于中文状态，字母会先进入候选条，按回车或空格提交后才触发搜索；中文可以直接输入并选词。
- 仅适配主显示器 1920×1080、100% DPI、单屏；不做多屏适配。
- 不扫描 UWP 商店应用与全部旧控制面板小程序；设置仅覆盖常用系统设置项。
- 不搜索文档正文（只按文件名/路径），不支持拼音首字母、模糊纠错、正则或筛选器语法。
- 依赖 Everything 服务；若服务被停且自动拉起失败，需要手动启动 `Everything` 服务并确认客户端在当前用户会话中运行。
- 源码中的任务栏坐标与 Everything 路径按开发环境定制；换机器或分辨率需要相应修改后重新编译。
- 未提供安装包、数字签名与自动更新。

## 许可与第三方

- 本项目代码采用 [MIT License](LICENSE)，Copyright (c) 2026 linnahan。
- 文件搜索依赖 [voidtools Everything](https://www.voidtools.com/)；`vendor\sdk\dll\Everything64.dll` 来自官方 Everything SDK（`Everything-SDK.zip` 内的 `dll/Everything64.dll`），版权归 voidtools 所有，其使用条款以官网与安装包为准，不在本项目 MIT 许可范围内。
