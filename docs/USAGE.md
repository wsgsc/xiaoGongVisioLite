# 小龚VisioLite

适用于 Windows 10/11 的本地 VSDX 阅读与轻量编辑程序，无需安装 Microsoft Visio，无网络服务、无 NuGet 依赖。

## 启动

打开 `xiaoGongVS.slnx`，选择 x64 / Debug 或 Release，生成并运行。
发布版本位于 `x64/Release/小龚VisioLite.exe`，调试版本位于 `x64/Debug/小龚VisioLite.exe`。
仅需分发 `小龚VisioLite.exe` 一个文件：C++ 入口和原有 WPF 阅读器已合并为单个 EXE，无需配套程序。
程序不附带示例文档。当前版本为 1.1.2，界面右上角显示版本号。

在 Visual Studio 开发者 PowerShell 中构建 C++ 单文件程序：

```powershell
MSBuild xiaoGongVS.slnx /p:Configuration=Release /p:Platform=x64
.\x64\Release\小龚VisioLite.exe
```

运行依赖 .NET Framework 4.8（Windows 10/11 通常已提供）。解决方案仅包含 C++ 桌面工程，使用 MSVC v145 和 Windows SDK；无需安装“.NET 桌面开发”、C++/CLI 或 .NET Framework 开发目标包。C++ 入口在同一进程中以内存加载方式运行保留的 C# / WPF 实现，不会释放或启动临时程序。F5 使用本机调试器调试 C++ 入口；内嵌 C# 源码断点需要另行安装托管调试支持。

## 功能与操作

- 打开、拖入 VSDX 文件，也可通过命令行传入文件路径。
- **设为默认 VSDX 阅读器**：顶部工具栏提供“设为默认.vsdx 阅读器”按钮，无需管理员权限即可向当前用户注册 `.vsdx` 文件关联（绑定当前正在运行的 EXE，不再查找其他启动程序），并自动跳转至 Windows 10/11 系统默认应用设置页完成确认；已是默认阅读器时自动显示状态标识。
- “打开文件”旁提供“最近打开文件”菜单：保存最近 10 个文件，按最近使用排序、自动去重、重启后保留；完整路径可区分同名文件，不存在的文件标灰，可清空记录。记录保存在当前用户的 `%LOCALAPPDATA%\XiaoGongVisioLite\recent-files.xml`。
- 页面列表、背景页叠加、页面尺寸及图形数量。
- 矩形、多边形、椭圆、折线、圆弧、二次/三次贝塞尔曲线、基本箭头、组合、旋转、翻转、母版与基础样式继承；支持 WPF 能解码的嵌入位图。
- 滚轮围绕鼠标缩放（5%–800%）、适合页面、100%、按住左键在任意位置拖动平移画布，页面四周预留拖动空间；中键或空格加左键也可平移。
- **全屏展示**：点击底部“全屏展示”或按 F11，隐藏工具栏、页面列表及属性面板，自动适合页面。仅供展示，滚轮缩放、左键拖动平移（Ctrl 拖动也仅平移），Home 适合页面，PageUp/PageDown 翻页；按 Esc、F11 或点击右上角“退出全屏”返回，并恢复原窗口大小与状态。
- 当前页文字查找，重复 Enter 或点击“查找”跳转下一项；组合中的文字定位到顶层组合。
- 编辑默认启用，点击图形即可修改顶层图形文字及未连接图形的位置，也可按住 Ctrl 加左键拖动未连接图形。单击图形可选择，普通左键拖动仅平移画布。
- 属性中的坐标、图形尺寸和页面尺寸默认显示为像素，按 **96 像素 = 1 英寸**换算，与窗口缩放比例无关；X/Y 是图形定位点坐标，Y 轴仍向上。内部 VSDX 数据保留原单位，输入像素时自动换算。
- 修改文字或坐标后点击“应用修改”；最多 50 次撤销/重做。更换文件和关闭时提示保存已应用的修改。
- 另存为 VSDX，保留包内其他条目；写入同目录临时文件后原子替换目标。默认保存为新文件。
- 导出当前页 PNG（最多约 3200 万像素），或打印当前页。
- **导出 PDF**：点击工具栏“导出 PDF”，选择保存位置，一次导出全部普通页面，叠加各自背景；只有背景页的文档则导出全部页面。保留页面物理尺寸与当前已应用的编辑，不包含选择框，不依赖 PDF 打印机。导出时显示进度，失败时保留原有目标文件。

PDF 使用页面图片，正常页面按 192 DPI 渲染，以 JPEG 95% 质量编码；大页面受最长边 8192 像素、每页约 2400 万像素限制，自动降低分辨率。PDF 内文字不可单独选择或搜索，显示兼容性与阅读器一致。

点击右上角“帮助 (F1)”或按 `F1`，可查看操作说明与快捷键，无需先打开文件。

常用快捷键：

| 快捷键 | 功能 |
| --- | --- |
| `Ctrl+O` | 打开文件 |
| `Ctrl+S` / `Ctrl+Shift+S` | 另存为 |
| `Ctrl+P` | 打印当前页 |
| `Ctrl+F` | 查找文字 |
| `F3` / 查找框中 `Enter` | 查找下一项 |
| `Ctrl+Z` / `Ctrl+Y` | 撤销 / 重做 |
| `Ctrl+Enter` | 应用属性修改 |
| `Ctrl++` / `Ctrl+-` | 放大 / 缩小（非文本输入时也可直接按 `+` / `-`） |
| `Ctrl+0` / `Home` | 适合页面 |
| `Ctrl+1` | 100% 显示 |
| 方向键 | 平移画布 |
| `PageUp` / `PageDown` | 上一页 / 下一页 |
| `F11` | 进入 / 退出全屏展示 |
| `Esc` | 退出全屏，或取消拖动、选择 |

文本框中的缩放键、方向键、Home、翻页和撤销由文本框自身处理。全屏下仅支持浏览操作及 F1 帮助，不能修改图形。

## 兼容边界

这是独立实现的轻量阅读与编辑器，不是完整的 Visio 渲染引擎。

- 读取 ShapeSheet 的已缓存数值，不执行完整公式、宏或自动布局。复杂母版公式、主题、混合字体、富文本、文本块特殊变换、NURBS、椭圆弧、渐变、阴影、OLE、EMF/WMF 和部分专有形状可能出现显示差异或缺失。部分不支持的曲线以线段近似，界面会显示提示。
- 修改文字会将该图形的文字替换为纯文本；已有富文本/字段格式不保留。未改动的图形、母版、关系及其他二进制资源继续保留。
- 不支持新增图形、调整尺寸、修改连线和自动重排。带连接关系的图形/组合和一维连线禁止移动，仅允许文字修改。组合按整体选择，不能单独编辑内部子图形。
- 不支持旧 `.vs`、`.vsd`、受密码保护的包。压缩项最多 20,000 个、单项最多 64 MB、解压总量最多 256 MB；XML 禁止 DTD/外部实体。
- 保存与重读已通过本地测试；尚未用安装了 Microsoft Visio 的环境验证复杂真实文档的往返兼容性。重要文件请另存副本后在 Visio 中复核。

## 代码结构

- `xiaoGongVS.vcxproj`：原生 C++ Windows 桌面工程，生成包含完整阅读器的单个 `小龚VisioLite.exe`。
- `Native/main.cpp`：初始化 STA 和 CLR，在同一进程中从资源加载原有 WPF 阅读器，无子进程和临时程序文件。
- `Native/app.rc`：应用图标、版本信息及内嵌阅读器和 Debug 符号。
- `Reader/Document.cs`：ZIP/OPC、XML、页面、母版、样式与保存。
- `Reader/RecentFiles.cs`：最近打开文件持久化记录。
- `Reader/FileAssociation.cs`：当前用户 `.vsdx` 文件关联注册、默认状态检测与系统默认应用设置跳转。
- `Reader/Renderer.cs`：WPF 矢量图形和位图渲染。
- `Reader/PdfExporter.cs`：PDF 页面图像、分页、尺寸、交叉引用表与原子保存。
- `Reader/MainWindow.cs`：界面、导航、查找、编辑、撤销、导出与打印。
- `Reader/build.ps1`：使用 Windows 自带 .NET Framework 编译器构建内嵌阅读器，不依赖 C# 项目系统或开发目标包；仍可单独运行验证托管阅读器。

## 验证

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\run.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests\native-host.ps1
```

测试覆盖 VSDX 加载、渲染、保存重读、资源保留、无效文件与 DTD 拒绝，以及真实 WPF 窗口中的页面导航、默认编辑、像素换算、撤销重做、查找、缩放、PDF 多页导出、背景叠加及失败时保护原文件。
原生宿主测试将同一套测试编译为内嵌程序，经实际 C++ 入口执行，额外检查内存加载、STA 线程、命令行传递和指向原生 EXE 的文件关联。结果记录在 `tests/artifacts/native-host-tests.log`。
测试结果、PDF 和界面/页面截图位于 `tests/artifacts/`。
`tests/fixtures/diagram.vsdx` 仅供开发测试，不随程序分发；运行 `python tests/make_fixture.py` 可重新生成。

可选的独立 PDF 解析和渲染检查（需要 PyMuPDF 和 Pillow）：

```powershell
python tests/verify_pdf.py
```

在 Visual Studio 开发者命令行中使用 MSBuild 构建 C++ 工程（需要“使用 C++ 的桌面开发”，不需要“.NET 桌面开发”）：

```powershell
MSBuild xiaoGongVS.slnx /p:Configuration=Release /p:Platform=x64
```
