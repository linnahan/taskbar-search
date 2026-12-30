# Win10SearchBox — Win10 轻量任务栏搜索框

用 C# WinForms（.NET Framework 4.8）写的 Windows 10 任务栏搜索框：把搜索框嵌入任务栏左侧，输入应用名、文件名或设置名即可搜索并打开。文件搜索走 [Everything](https://www.voidtools.com/) 的 NTFS 索引（通过 `Everything64.dll` 的 IPC SDK），不依赖 Windows 自带搜索。

当前源码版本：**1.5.8.0**（见 `src/Program.cs` 的程序集版本）。

## 功能

- 搜索框嵌入任务栏左侧，白底圆角胶囊，聚焦有蓝色描边；结果用自绘卡片弹窗显示。
- 结果按「应用 → 文件/文件夹 → 设置」分组，每组最多显示 8 条，支持上下键选择、回车/单击打开、Esc 或点击别处收起，滚轮/滚动条查看更多。
- **右键菜单（v1.5.7+）**：右键任一结果可「打开文件所在位置」（资源管理器中打开所在文件夹并选中该文件）、「打开」、「复制完整路径」；选中结果后按 `Ctrl+Enter` 也可直接打开所在文件夹。v1.5.8 修复了右键菜单在弹窗隐藏时未随之关闭的问题。
- 应用来源：开始菜单快捷方式、内置命令，以及直接搜到的可执行文件/快捷方式（`.exe/.com/.bat/.cmd/.msc/.lnk/.url/.appref-ms`）。
- 文件搜索使用 Everything 索引，最多取前 2000 条，过滤掉开发/系统/脚本类扩展名后显示前 500 条文件结果。
- 内置常用设置入口（显示、声音、网络、蓝牙、电源、Windows 更新等），直接打开 `ms-settings:`。
- 启动时自动确保 Everything 客户端和索引服务就绪；全屏应用/游戏时搜索框自动隐藏，退出全屏恢复。

## 环境要求

- Windows 10 x64（开发/验证环境为 Win10 22H2 19045）。
- .NET Framework 4.8（系统自带；编译用 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`）。
- [Everything 1.4.1.1032 x64](https://www.voidtools.com/downloads/) 及 Everything SDK（仓库只带运行时需要的 `Everything64.dll`；`vendor` 其余历史下载包未入库）。
- 单个主显示器、1920×1080、100% DPI 的布局（源码按此固定坐标嵌入任务栏）。

## 构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

输出：

- `dist\Win10SearchBox.exe`
- `dist\Everything64.dll`

把这两个文件放在同一目录即可运行 `Win10SearchBox.exe`。如需开机自启，可在 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 添加 `Win10SearchBox`，指向该 exe。

## 运行说明

- 程序默认从 `D:\Tools\Everything\everything.exe` 拉起 Everything 客户端；如果 Everything 装在其他位置，请改 `src/SearchForm.cs` 里的这个路径，或建目录链接。
- Everything 的索引服务（Windows 服务 `Everything`）需为运行状态；程序启动时会尝试拉起/恢复。
- 本程序不是 Windows 原生搜索组件，也不会自动隐藏或卸载系统自带搜索。若要整体替代系统搜索框，需要自行调整任务栏/搜索设置；不熟悉者建议先把 Windows 搜索保留原样，仅运行本程序试用。
- 首次运行会在 `%LOCALAPPDATA%\Win10SearchBox` 下保存配置/状态（如需彻底卸载，退出程序后删除该目录及程序目录即可）。

## 已知限制

- 输入英文时若搜狗输入法处于中文状态，字母先进入候选条，按回车或空格提交后才触发搜索；中文可直接输入并选词。
- 仅适配主显示器 1920×1080、100% DPI、单屏；不做多屏适配。
- 不扫 UWP 商店应用/控制面板全部旧小程序；设置仅覆盖常用系统设置项。
- 不搜索文档正文（仅文件名/路径），不支持拼音首字母、模糊纠错、正则、筛选器语法。
- 依赖 Everything 服务；服务被停且自动拉起失败时，需要手动启动 `Everything` 服务并确认 `everything.exe` 在当前用户会话运行。
- 程序源码中的任务栏坐标、Everything 路径为本机环境定制，换机器/分辨率需要相应修改。

## 仓库结构

```text
src/                                   应用源码（C# WinForms）
  Program.cs                           入口、单实例、自检
  SearchForm.cs                        任务栏搜索框与结果弹窗 UI、窗口钩子、启动逻辑
  SearchEngine.cs                      应用/设置/文件搜索、Everything 调用、过滤与排序
  EverythingApi.cs                     Everything64.dll P/Invoke 封装
  app.manifest                         asInvoker + DPI aware 清单
vendor/sdk/dll/Everything64.dll        Everything SDK 运行时库（随 exe 放置）
build.ps1                              一键编译脚本（csc + 复制 DLL）
```

本机验证截图、探针脚本、历史 exe 和日志留在工作区外，没有提交到本仓库。

## 第三方

文件搜索依赖 [voidtools Everything](https://www.voidtools.com/)；`vendor/sdk/dll/Everything64.dll` 来自官方 Everything SDK 压缩包（`Everything-SDK.zip` 内 `dll/Everything64.dll`），版权归 voidtools 所有。Everything 的许可条款以其官网/安装包为准。
