# 小龚 VisioLite

**无广告，小巧轻便的 VSDX 查看工具，带轻量编辑功能。**

只想打开一张 Visio 图，却不想安装庞大的办公软件？小龚 VisioLite 专注于看图这件事：打开即看、滚轮缩放、拖动浏览，还能顺手修改文字和图形位置。

无需安装 Microsoft Visio，无广告，无需登录，文件在本机处理。

## 功能亮点

- **轻便看图**：支持 `.vsdx` 文件、多页面切换、背景页叠加与文字查找。
- **流畅浏览**：围绕鼠标缩放、拖动平移、一键适合页面或恢复 100% 显示。
- **全屏展示**：按 F11 隐藏工具栏与编辑面板，专心展示，支持缩放、拖动和翻页。
- **轻量编辑**：修改图形文字、调整未连接图形的位置，支持撤销、重做和另存为 VSDX。
- **导出分享**：导出当前页 PNG、全部普通页面 PDF，或打印当前页。
- **日常好用**：最近打开记录、默认 VSDX 阅读器设置、内置帮助与常用快捷键。

## 快速使用

适用于 **Windows 10 / 11**，需要 **.NET Framework 4.8**。

启动 `小龚VisioLite.exe`，点击“打开文件”或将 `.vsdx` 文件拖入窗口。只需分发这一个 EXE，无需其他程序文件；目标电脑仍需安装 .NET Framework 4.8。

编译后的程序可通过 GitHub Releases 单独分发，源码仓库不包含可执行文件。

## 常用操作

| 操作 | 快捷键 |
| --- | --- |
| 查看帮助 | `F1` |
| 打开文件 / 另存为 | `Ctrl+O` / `Ctrl+S` |
| 查找 / 查找下一项 | `Ctrl+F` / `F3` |
| 放大 / 缩小 | 滚轮或 `Ctrl++` / `Ctrl+-` |
| 适合页面 / 100% 显示 | `Ctrl+0` / `Ctrl+1` |
| 平移画布 | 左键拖动或方向键 |
| 上一页 / 下一页 | `PageUp` / `PageDown` |
| 全屏展示 / 退出 | `F11` / `Esc` |
| 应用属性修改 | `Ctrl+Enter` |
| 撤销 / 重做 | `Ctrl+Z` / `Ctrl+Y` |

修改后先“应用修改”，再另存为以保留。全屏模式仅供浏览。

## 从源码构建

Visual Studio 2026 安装“使用 C++ 的桌面开发”（MSVC v145 和 Windows SDK），打开 `xiaoGongVS.slnx`，选择 **Debug / x64**，右键 `xiaoGongVS` →“设为启动项目”，然后按 F5。无需安装“.NET 桌面开发”、C++/CLI 或 .NET Framework 开发目标包。

项目为原生 C++ Windows 桌面应用：C++ 入口在当前进程内启动 .NET Framework 4 CLR，从 EXE 资源中加载原有 WPF 界面和阅读器实现，保留全部界面与功能。现有 C# 源码作为内嵌组件保留，并非全部改写为纯 C++；运行电脑仍需 .NET Framework 4.8。构建时使用 Windows 自带的 Framework 编译器，无需 NuGet。

在 Visual Studio 开发者 PowerShell 中构建：

```powershell
MSBuild xiaoGongVS.slnx /p:Configuration=Release /p:Platform=x64
.\x64\Release\小龚VisioLite.exe
```

`x64` 输出在 `x64/Debug` 或 `x64/Release`，解决方案中的 `x86` 配置映射到 C++ 的 `Win32` 平台，输出在 `Win32/Debug` 或 `Win32/Release`。只需分发 `小龚VisioLite.exe`，阅读器已嵌入其中，不会启动另一个进程或释放临时程序。Debug 版本同时嵌入阅读器符号；F5 默认使用本机调试器调试 C++ 入口。若需对内嵌 C# 源码设置断点，仍需安装相应托管调试支持。

如果 VS 仍显示更新前的 C# 工程，请关闭解决方案后重新打开 `xiaoGongVS.slnx`。当前解决方案只包含 `xiaoGongVS.vcxproj`。

也可单独编译原有托管阅读器，用于开发验证：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Reader\build.ps1
.\build\小龚VisioLite.exe
```

运行测试：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\run.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests\native-host.ps1
```

## 支持范围

支持 `.vsdx`，不支持旧版 `.vsd`。复杂主题、字体、特殊图形等可能存在显示差异；轻量编辑支持文字和部分图形位置调整，不支持新增图形、调整尺寸或编辑连线。导出的 PDF 为图片形式。

详细操作、兼容边界和代码结构见 [使用说明](docs/USAGE.md)。
