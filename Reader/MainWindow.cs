using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Xml.Linq;
using Microsoft.Win32;
[assembly: System.Reflection.AssemblyTitle("小龚VisioLite")]
[assembly: System.Reflection.AssemblyProduct("小龚VisioLite")]
[assembly: System.Reflection.AssemblyVersion("1.1.2.0")]
namespace XiaoGong
{
    internal sealed class EditRecord
    {
        public DiagramPage Page;
        public XDocument Before, After;
    }
    internal sealed class MainWindow : Window
    {
        readonly Brush blue = ColorBrush("#2563EB"), muted = ColorBrush("#64748B");
        readonly ListBox pages = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Margin = new Thickness(12, 4, 12, 16) };
        readonly TextBlock filename = new TextBlock { Text = "尚未打开文件", FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock status = new TextBlock { Text = "就绪 · 文件仅在本机处理", Foreground = ColorBrush("#64748B"), VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock pageInfo = new TextBlock { Foreground = ColorBrush("#64748B"), Margin = new Thickness(0, 8, 0, 12), TextWrapping = TextWrapping.Wrap };
        readonly TextBlock compatibility = new TextBlock { Foreground = ColorBrush("#92400E"), TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(0, 12, 0, 0) };
        readonly TextBlock selectionInfo = new TextBlock { Text = "点击图形查看属性", Foreground = ColorBrush("#64748B"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 16) };
        readonly TextBox text = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 125, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        readonly TextBox xInput = new TextBox(), yInput = new TextBox();
        readonly TextBox search = new TextBox { Width = 170, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "查找当前页面的图形文字，Enter 查找下一个" };
        readonly TextBlock zoomText = new TextBlock { Text = "100%", Width = 55, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        readonly ScrollViewer scroll = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Background = ColorBrush("#E9EEF5"), Focusable = true };
        readonly Grid stage = new Grid { Margin = new Thickness(36), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        readonly Stack<EditRecord> undo = new Stack<EditRecord>(), redo = new Stack<EditRecord>();
        readonly StackPanel inspector = new StackPanel { Margin = new Thickness(20) };
        readonly List<Button> documentButtons = new List<Button>();
        readonly DockPanel root = new DockPanel();
        readonly Grid body = new Grid(), presentation = new Grid { Visibility = Visibility.Collapsed };
        Window helpWindow;
        bool fullScreen;
        WindowStyle previousWindowStyle;
        ResizeMode previousResizeMode;
        WindowState previousWindowState;
        Rect previousBounds;
        Button apply, undoButton, redoButton, recentButton, defaultReaderButton;
        readonly RecentFiles recentFiles;
        readonly FileAssociation fileAssociation;
        readonly Func<string, string, MessageBoxButton, MessageBoxImage, MessageBoxResult> prompt;
        DiagramDocument document;
        DiagramPage page;
        DiagramRenderer renderer;
        Canvas paper;
        ShapeView selected;
        Rectangle selection;
        double zoom = 1;
        bool dirty, busy, switching, awaitingDefaultConfirmation;
        bool panning, moving;
        Point dragStart, scrollStart;
        double moveX, moveY;
        XDocument moveBefore;
        int searchIndex = -1;
        public MainWindow(bool openCommandLine = true, string historyPath = null, FileAssociation association = null, Func<string, string, MessageBoxButton, MessageBoxImage, MessageBoxResult> prompt = null)
        {
            recentFiles = new RecentFiles(historyPath ?? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XiaoGongVisioLite", "recent-files.xml"));
            fileAssociation = association ?? new FileAssociation();
            this.prompt = prompt ?? ((message, caption, buttons, icon) => MessageBox.Show(this, message, caption, buttons, icon));
            Title = "小龚VisioLite"; Width = 1380; Height = 880; MinWidth = 1060; MinHeight = 640;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = new FontFamily("Microsoft YaHei UI"); FontSize = 12; Background = Brushes.White;
            var buttonStyle = new Style(typeof(Button));
            buttonStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 7, 12, 7)));
            buttonStyle.Setters.Add(new Setter(Control.MarginProperty, new Thickness(0, 0, 6, 0)));
            buttonStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.White));
            buttonStyle.Setters.Add(new Setter(Control.BorderBrushProperty, ColorBrush("#DCE3ED")));
            buttonStyle.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            Resources.Add(typeof(Button), buttonStyle);
            var boxStyle = new Style(typeof(TextBox)); boxStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8))); boxStyle.Setters.Add(new Setter(Control.BorderBrushProperty, ColorBrush("#DCE3ED"))); Resources.Add(typeof(TextBox), boxStyle);
            var host = new Grid(); host.Children.Add(root); host.Children.Add(presentation); Content = host;
            var header = new Grid { Height = 72, Margin = new Thickness(24, 0, 24, 0) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(225) }); header.ColumnDefinitions.Add(new ColumnDefinition()); header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            brand.Children.Add(new Border { Background = blue, CornerRadius = new CornerRadius(8), Width = 36, Height = 36, Child = new TextBlock { Text = "V", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 22, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
            brand.Children.Add(new TextBlock { Text = "小龚VisioLite", Margin = new Thickness(12, 0, 0, 0), FontSize = 17, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center }); header.Children.Add(brand);
            Grid.SetColumn(filename, 1); header.Children.Add(filename);
            var badge = new TextBlock { Text = "v1.1.2  /  本地阅读与轻量编辑", Foreground = muted, VerticalAlignment = VerticalAlignment.Center }; var headerActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; headerActions.Children.Add(badge); var helpButton = MakeButton("帮助 (F1)", ShowHelp, false, false); helpButton.Margin = new Thickness(16, 0, 0, 0); headerActions.Children.Add(helpButton); Grid.SetColumn(headerActions, 2); header.Children.Add(headerActions);
            DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
            var toolbar = new DockPanel { Margin = new Thickness(18, 8, 18, 12), LastChildFill = false };
            toolbar.Children.Add(MakeButton("打开文件", ChooseFile, false, true));
            recentButton = MakeButton("最近打开文件 ▾", ShowRecentFiles, false, false); toolbar.Children.Add(recentButton);
            toolbar.Children.Add(MakeButton("另存为", delegate { SaveAs(); }, true, false));
            undoButton = MakeButton("撤销", Undo, true, false); toolbar.Children.Add(undoButton);
            redoButton = MakeButton("重做", Redo, true, false); toolbar.Children.Add(redoButton);
            toolbar.Children.Add(MakeButton("导出 PNG", ExportPng, true, false));
            var pdfButton = MakeButton("导出 PDF", ExportPdf, true, false); pdfButton.ToolTip = "导出全部普通页面为 PDF（包含背景，图片形式）"; toolbar.Children.Add(pdfButton);
            toolbar.Children.Add(MakeButton("打印", Print, true, false));
            defaultReaderButton = MakeButton("设为默认.vsdx 阅读器", SetDefaultReader, false, false); toolbar.Children.Add(defaultReaderButton);
            var findPanel = new StackPanel { Orientation = Orientation.Horizontal }; findPanel.Children.Add(search); findPanel.Children.Add(MakeButton("查找", FindNext, true, false)); DockPanel.SetDock(findPanel, Dock.Right); toolbar.Children.Add(findPanel);
            DockPanel.SetDock(toolbar, Dock.Top); root.Children.Add(toolbar);
            var bottom = new DockPanel { Height = 40, Margin = new Thickness(20, 0, 14, 0), LastChildFill = false };
            bottom.Children.Add(status);
            var zoomPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            zoomPanel.Children.Add(MakeButton("−", delegate { SetZoom(zoom / 1.2); }, true, false)); zoomPanel.Children.Add(zoomText); zoomPanel.Children.Add(MakeButton("+", delegate { SetZoom(zoom * 1.2); }, true, false));
            zoomPanel.Children.Add(MakeButton("适合页面", Fit, true, false)); zoomPanel.Children.Add(MakeButton("100%", delegate { SetZoom(1); }, true, false));
            var fullScreenButton = MakeButton("全屏展示", ToggleFullScreen, true, false); fullScreenButton.ToolTip = "F11 全屏展示（仅浏览，支持缩放和拖动）"; zoomPanel.Children.Add(fullScreenButton);
            DockPanel.SetDock(zoomPanel, Dock.Right); bottom.Children.Add(zoomPanel); DockPanel.SetDock(bottom, Dock.Bottom); root.Children.Add(bottom);
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) }); body.ColumnDefinitions.Add(new ColumnDefinition()); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) }); root.Children.Add(body);
            var left = new DockPanel { Background = ColorBrush("#F8FAFC") };
            var leftTitle = new StackPanel { Margin = new Thickness(20, 22, 20, 12) }; leftTitle.Children.Add(new TextBlock { Text = "文档页面", FontSize = 14, FontWeight = FontWeights.SemiBold }); leftTitle.Children.Add(new TextBlock { Text = "PAGES", FontSize = 10, Foreground = muted, Margin = new Thickness(0, 5, 0, 0) }); DockPanel.SetDock(leftTitle, Dock.Top); left.Children.Add(leftTitle); left.Children.Add(pages); body.Children.Add(left);
            scroll.Content = stage; Grid.SetColumn(scroll, 1); body.Children.Add(scroll);
            var right = new ScrollViewer { Content = inspector, Background = ColorBrush("#F8FAFC"), VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; Grid.SetColumn(right, 2); body.Children.Add(right);
            inspector.Children.Add(new TextBlock { Text = "图形属性", FontSize = 14, FontWeight = FontWeights.SemiBold }); inspector.Children.Add(selectionInfo);
            AddLabel("文字内容"); inspector.Children.Add(text); AddLabel("中心 X / 像素"); inspector.Children.Add(xInput); AddLabel("中心 Y / 像素"); inspector.Children.Add(yInput);
            apply = MakeButton("应用修改", ApplyEdit, true, true); apply.Margin = new Thickness(0, 16, 0, 0); inspector.Children.Add(apply);
            inspector.Children.Add(new TextBlock { Text = "编辑提示", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 26, 0, 0) });
            inspector.Children.Add(new TextBlock { Text = "左键拖动可平移画布；按住 Ctrl 拖动可移动未连接的顶层图形，也可修改文字。文字修改使用纯文本。连接图形的位置受保护，避免破坏连线。", TextWrapping = TextWrapping.Wrap, Foreground = muted, Margin = new Thickness(0, 10, 0, 0), LineHeight = 20 });
            inspector.Children.Add(pageInfo); inspector.Children.Add(compatibility);
            ShowWelcome(); UpdateDefaultReaderState(); UpdateControls();
            pages.SelectionChanged += delegate { if (!switching && pages.SelectedIndex >= 0 && document != null) ShowPage(document.Pages[pages.SelectedIndex], true); };
            search.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { FindNext(); e.Handled = true; } };
            search.TextChanged += delegate { searchIndex = -1; };
            scroll.SizeChanged += delegate { UpdatePanMargin(); };
            scroll.PreviewMouseWheel += OnWheel;
            scroll.PreviewMouseDown += OnMouseDown;
            scroll.PreviewMouseMove += OnMouseMove;
            scroll.PreviewMouseUp += OnMouseUp;
            scroll.LostMouseCapture += delegate { if (Mouse.Captured == scroll) return; if (moving) CancelMove(); panning = false; scroll.Cursor = Cursors.Arrow; };
            PreviewKeyDown += OnKey;
            AllowDrop = true;
            DragOver += delegate(object sender, DragEventArgs e) { e.Effects = !busy && !fullScreen && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            Drop += delegate(object sender, DragEventArgs e) { if (fullScreen) { e.Handled = true; return; } var files = e.Data.GetData(DataFormats.FileDrop) as string[]; if (files != null && files.Length > 0) OpenFile(files[0]); };
            Activated += delegate { UpdateDefaultReaderState(); };
            Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) { if (busy || !ConfirmLeave()) e.Cancel = true; };
            Loaded += delegate { var args = Environment.GetCommandLineArgs(); if (openCommandLine && args.Length > 1) OpenFile(args[1]); };
        }
        static SolidColorBrush ColorBrush(string value) { return (SolidColorBrush)new BrushConverter().ConvertFromString(value); }
        void AddLabel(string value) { inspector.Children.Add(new TextBlock { Text = value, Foreground = muted, Margin = new Thickness(0, 14, 0, 6) }); }
        Button MakeButton(string title, Action action, bool needsDocument, bool primary)
        {
            var button = new Button { Content = title }; if (primary) { button.Background = blue; button.Foreground = Brushes.White; button.BorderBrush = blue; }
            button.Click += delegate { try { action(); } catch (Exception ex) { Error(ex); } };
            if (needsDocument) documentButtons.Add(button); return button;
        }
        void ShowWelcome()
        {
            var content = new StackPanel { Width = 420, Margin = new Thickness(50), VerticalAlignment = VerticalAlignment.Center };
            content.Children.Add(new TextBlock { Text = "让图表，一目了然。", FontSize = 30, FontWeight = FontWeights.SemiBold, Foreground = ColorBrush("#1E293B"), Margin = new Thickness(0, 0, 0, 18) });
            content.Children.Add(new TextBlock { Text = "打开或拖入一个 .vsdx 文件，即可浏览页面、查找文字与进行轻量编辑。无需安装 Microsoft Visio。", FontSize = 14, Foreground = muted, TextWrapping = TextWrapping.Wrap, LineHeight = 25 });
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 28, 0, 0) }; buttons.Children.Add(MakeButton("打开 VSDX 文件", ChooseFile, false, true)); content.Children.Add(buttons);
            content.Children.Add(new TextBlock { Text = "滚轮缩放  ·  左键拖动画布  ·  Ctrl+拖动移动图形", Foreground = muted, Margin = new Thickness(0, 28, 0, 0) }); stage.Children.Add(content);
        }
        void SetDefaultReader()
        {
            if (busy) return;
            bool wasDefault = fileAssociation.IsDefaultReader();
            bool isDefault = fileAssociation.Register();
            UpdateDefaultReaderState();
            if (wasDefault && isDefault)
            {
                status.Text = "当前已是默认 .vsdx 阅读器 · 已刷新文件关联";
                if (prompt("小龚VisioLite 当前已是默认 .vsdx 阅读器。\n\n关联程序：" + fileAssociation.ExecutablePath + "\n\n是否打开 Windows 默认应用设置？", "默认 VSDX 阅读器", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                    fileAssociation.OpenDefaultAppsSettings();
                return;
            }
            if (isDefault)
            {
                awaitingDefaultConfirmation = false;
                status.Text = "已设为默认 .vsdx 阅读器";
                prompt("已将小龚VisioLite设为当前用户的默认 .vsdx 阅读器。", "默认 VSDX 阅读器", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            awaitingDefaultConfirmation = true;
            status.Text = "已注册 .vsdx 文件关联 · 请在系统默认应用设置中确认选择「小龚VisioLite」";
            if (prompt("已为当前用户注册 .vsdx 文件关联。\n\n受 Windows 10/11 系统安全机制保护，首次更改默认打开方式需在系统设置中确认。点击「确定」打开默认应用设置后，请将 .vsdx 设为「小龚VisioLite」。", "设为默认 VSDX 阅读器", MessageBoxButton.OKCancel, MessageBoxImage.Information) == MessageBoxResult.OK)
            {
                if (!fileAssociation.OpenDefaultAppsSettings())
                    prompt("无法自动打开系统设置，请手动前往「Windows 设置 → 应用 → 默认应用」，将 .vsdx 设为「小龚VisioLite」。", "设为默认 VSDX 阅读器", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        void UpdateDefaultReaderState()
        {
            bool isDefault = fileAssociation.IsDefaultReader();
            if (defaultReaderButton != null)
            {
                defaultReaderButton.Content = isDefault ? "默认.vsdx 阅读器 ✓" : "设为默认.vsdx 阅读器";
                defaultReaderButton.Foreground = isDefault ? ColorBrush("#15803D") : Brushes.Black;
                defaultReaderButton.BorderBrush = isDefault ? ColorBrush("#86EFAC") : ColorBrush("#DCE3ED");
                defaultReaderButton.Background = isDefault ? ColorBrush("#F0FDF4") : Brushes.White;
                defaultReaderButton.ToolTip = isDefault
                    ? "当前已是默认 .vsdx 阅读器（点击可修复关联或打开系统默认应用设置）"
                    : "将小龚VisioLite注册并设为当前用户的默认 .vsdx 阅读器";
            }
            if (awaitingDefaultConfirmation && isDefault)
            {
                awaitingDefaultConfirmation = false;
                status.Text = "已成功将小龚VisioLite设为默认 .vsdx 阅读器";
            }
        }
        void ChooseFile() { if (busy) return; var dialog = new OpenFileDialog { Filter = "Visio 图表 (*.vsdx)|*.vsdx", Title = "打开 VSDX 文件" }; if (dialog.ShowDialog(this) == true) OpenFile(dialog.FileName); }
        void ShowRecentFiles()
        {
            if (busy) return;
            var menu = new ContextMenu { PlacementTarget = recentButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, MaxHeight = 520 };
            foreach (string path in recentFiles.Paths)
            {
                string file = path;
                bool exists = File.Exists(file);
                var label = new StackPanel { MaxWidth = 560 };
                label.Children.Add(new TextBlock { Text = System.IO.Path.GetFileName(file) + (exists ? "" : "（文件不存在）"), FontWeight = FontWeights.SemiBold });
                label.Children.Add(new TextBlock { Text = file, Foreground = muted, FontSize = 11, Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
                var item = new MenuItem { Header = label, ToolTip = file, IsEnabled = exists, Tag = file };
                item.Click += delegate { OpenFile(file); }; menu.Items.Add(item);
            }
            if (menu.Items.Count == 0) menu.Items.Add(new MenuItem { Header = "暂无最近打开的文件", IsEnabled = false });
            else
            {
                menu.Items.Add(new Separator());
                var clear = new MenuItem { Header = "清空最近记录" }; clear.Click += delegate { recentFiles.Clear(); }; menu.Items.Add(clear);
            }
            recentButton.ContextMenu = menu; menu.IsOpen = true;
        }
        async void OpenFile(string path)
        {
            if (busy || !ConfirmLeave()) return;
            busy = true; status.Text = "正在读取文件…"; UpdateControls();
            try
            {
                var loaded = await Task.Run(() => DiagramDocument.Load(path));
                var first = loaded.Pages.FirstOrDefault(p => !p.Background) ?? loaded.Pages[0];
                var nextRenderer = new DiagramRenderer(loaded); var nextPaper = nextRenderer.Render(first);
                document = loaded; page = first; renderer = nextRenderer; paper = nextPaper; dirty = false; undo.Clear(); redo.Clear(); selected = null; selection = null;
                switching = true; pages.Items.Clear(); foreach (var p in document.Pages) pages.Items.Add(new ListBoxItem { Content = new TextBlock { Text = (document.Pages.IndexOf(p) + 1).ToString("00") + "   " + p.Name + (p.Background ? "  [背景]" : ""), TextWrapping = TextWrapping.Wrap }, Padding = new Thickness(5, 12, 5, 12), ToolTip = p.Name }); pages.SelectedIndex = document.Pages.IndexOf(first); switching = false;
                InstallPaper(); Fit(); UpdateTitle(); recentFiles.Add(document.FileName); status.Text = "已打开 · " + document.Pages.Count + " 个页面 · 文件仅在本机处理";
            }
            catch (Exception ex) { Error(ex); status.Text = "打开失败 · 可尝试其他 VSDX 文件"; }
            finally { busy = false; switching = false; UpdateControls(); }
        }
        void ShowPage(DiagramPage next, bool fit)
        {
            if (busy) return;
            try
            {
                var nextRenderer = new DiagramRenderer(document); var nextPaper = nextRenderer.Render(next);
                page = next; renderer = nextRenderer; paper = nextPaper; selected = null; selection = null; searchIndex = -1; InstallPaper(); if (fit) Fit(); RefreshInspector();
                switching = true; pages.SelectedIndex = document.Pages.IndexOf(page); switching = false;
                status.Text = "第 " + (document.Pages.IndexOf(page) + 1) + " / " + document.Pages.Count + " 页 · " + page.Name;
            }
            catch (Exception ex) { switching = true; pages.SelectedIndex = document.Pages.IndexOf(page); switching = false; Error(ex); }
        }
        void InstallPaper()
        {
            stage.Children.Clear(); stage.Children.Add(paper); paper.LayoutTransform = new ScaleTransform(zoom, zoom);
            pageInfo.Text = page.Name + "\n" + (page.Width * 96).ToString("0.##") + " × " + (page.Height * 96).ToString("0.##") + " 像素 · " + renderer.Shapes.Count + " 个顶层图形";
            compatibility.Text = "兼容提示：主题、富文本、专有曲线及自动布局可能与 Visio 有差异。" + (renderer.Warnings.Count > 0 ? "\n" + String.Join("；", renderer.Warnings) : "");
            UpdatePanMargin(); RefreshInspector();
        }
        void UpdatePanMargin()
        {
            if (paper == null) return;
            double horizontal = Math.Max(256, scroll.ActualWidth), vertical = Math.Max(256, scroll.ActualHeight);
            double dx = horizontal - stage.Margin.Left, dy = vertical - stage.Margin.Top;
            stage.Margin = new Thickness(horizontal, vertical, horizontal, vertical);
            scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset + dx);
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset + dy);
        }
        void CenterPage()
        {
            scroll.UpdateLayout();
            var center = paper.TranslatePoint(new Point(paper.Width / 2, paper.Height / 2), scroll);
            scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset + center.X - scroll.ViewportWidth / 2);
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset + center.Y - scroll.ViewportHeight / 2);
        }
        void SetZoom(double value)
        {
            if (paper == null) return; zoom = Math.Max(.05, Math.Min(8, value)); paper.LayoutTransform = new ScaleTransform(zoom, zoom); zoomText.Text = (zoom * 100).ToString("0") + "%";
        }
        void ToggleFullScreen()
        {
            if (busy || paper == null) return;
            CancelMove(); panning = false; scroll.ReleaseMouseCapture(); scroll.Cursor = Cursors.Arrow; Select(null);
            if (!fullScreen)
            {
                previousWindowStyle = WindowStyle; previousResizeMode = ResizeMode; previousWindowState = WindowState;
                previousBounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
                fullScreen = true;
                body.Children.Remove(scroll); Grid.SetColumn(scroll, 0); presentation.Children.Insert(0, scroll);
                root.Visibility = Visibility.Collapsed; presentation.Visibility = Visibility.Visible;
                WindowState = WindowState.Normal; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized;
            }
            else
            {
                fullScreen = false;
                presentation.Children.Remove(scroll); Grid.SetColumn(scroll, 1); body.Children.Add(scroll);
                presentation.Visibility = Visibility.Collapsed; root.Visibility = Visibility.Visible;
                WindowState = WindowState.Normal; WindowStyle = previousWindowStyle; ResizeMode = previousResizeMode;
                Left = previousBounds.Left; Top = previousBounds.Top; Width = previousBounds.Width; Height = previousBounds.Height;
                WindowState = previousWindowState;
            }
            RefreshInspector(); UpdateLayout(); Fit();
            // The previous focus target may have been hidden or detached above.
            // Keep keyboard input (including Escape/F11) on the visible canvas.
            scroll.Focus();
        }
        void Fit() { if (paper != null) { SetZoom(Math.Min(Math.Max(100, scroll.ActualWidth - 92) / paper.Width, Math.Max(100, scroll.ActualHeight - 92) / paper.Height)); CenterPage(); } }
        void OnWheel(object sender, MouseWheelEventArgs e)
        {
            if (paper == null || busy) return;
            var anchor = e.GetPosition(paper); var pointer = e.GetPosition(scroll); SetZoom(zoom * (e.Delta > 0 ? 1.15 : 1 / 1.15)); scroll.UpdateLayout();
            var after = paper.TranslatePoint(new Point(anchor.X, anchor.Y), scroll); scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset + after.X - pointer.X); scroll.ScrollToVerticalOffset(scroll.VerticalOffset + after.Y - pointer.Y); e.Handled = true;
        }
        ShapeView Hit(object source)
        {
            var node = source as DependencyObject;
            while (node != null && node != scroll)
            { var element = node as FrameworkElement; if (element != null && element.Tag is ShapeView) return (ShapeView)element.Tag; node = VisualTreeHelper.GetParent(node); }
            return null;
        }
        void Select(ShapeView shape)
        {
            if (selection != null && selected != null) selected.Visual.Children.Remove(selection);
            selected = shape; selection = null;
            if (shape != null)
            {
                selection = new Rectangle { Width = shape.Width, Height = shape.Height, Stroke = blue, StrokeThickness = .018, StrokeDashArray = new DoubleCollection { 4, 2 }, IsHitTestVisible = false };
                shape.Visual.Children.Add(selection);
            }
            RefreshInspector();
        }
        void RefreshInspector()
        {
            bool enabled = selected != null && !busy && !fullScreen;
            text.IsEnabled = enabled; xInput.IsEnabled = yInput.IsEnabled = enabled && !selected.Connected; apply.IsEnabled = enabled;
            text.Text = selected == null ? "" : selected.Text; xInput.Text = selected == null ? "" : (selected.X * 96).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture); yInput.Text = selected == null ? "" : (selected.Y * 96).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
            selectionInfo.Text = selected == null ? "点击图形查看属性" : "图形 #" + (string)selected.Element.Attribute("ID") + "\n" + (selected.Width * 96).ToString("0.##") + " × " + (selected.Height * 96).ToString("0.##") + " 像素" + (selected.Connected ? "\n含连线关系，仅支持文字修改" : "");
        }
        void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (paper == null || busy) return;
            for (var node = e.OriginalSource as DependencyObject; node != null && node != scroll; node = VisualTreeHelper.GetParent(node))
                if (node is System.Windows.Controls.Primitives.ScrollBar) return;
            if (e.ChangedButton == MouseButton.Middle || (e.ChangedButton == MouseButton.Left && Keyboard.IsKeyDown(Key.Space)))
            { BeginPan(e.GetPosition(scroll)); e.Handled = true; return; }
            if (e.ChangedButton != MouseButton.Left) return;
            if (fullScreen) { BeginPan(e.GetPosition(scroll)); e.Handled = true; return; }
            Select(Hit(e.OriginalSource));
            if (selected != null && !selected.Connected && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
            { moving = true; dragStart = e.GetPosition(paper); moveX = selected.X; moveY = selected.Y; moveBefore = new XDocument(page.Xml); scroll.CaptureMouse(); }
            else BeginPan(e.GetPosition(scroll));
            e.Handled = true;
        }
        void BeginPan(Point position)
        {
            panning = true; dragStart = position; scrollStart = new Point(scroll.HorizontalOffset, scroll.VerticalOffset);
            scroll.CaptureMouse(); scroll.Cursor = Cursors.Hand;
        }
        void UpdatePan(Point position)
        {
            scroll.ScrollToHorizontalOffset(scrollStart.X - position.X + dragStart.X);
            scroll.ScrollToVerticalOffset(scrollStart.Y - position.Y + dragStart.Y);
        }
        void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (panning) { UpdatePan(e.GetPosition(scroll)); e.Handled = true; }
            else if (moving && selected != null)
            {
                Point at = e.GetPosition(paper); var transform = ((MatrixTransform)selected.Visual.RenderTransform).Matrix;
                double dx = (at.X - dragStart.X) / 96, dy = -(at.Y - dragStart.Y) / 96;
                transform.OffsetX += moveX + dx - selected.X; transform.OffsetY += moveY + dy - selected.Y;
                selected.X = moveX + dx; selected.Y = moveY + dy; selected.Visual.RenderTransform = new MatrixTransform(transform); e.Handled = true;
            }
        }
        void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            bool wasMoving = moving; moving = false; panning = false; scroll.ReleaseMouseCapture(); scroll.Cursor = Cursors.Arrow;
            if (wasMoving && selected != null)
            {
                if (Math.Abs(selected.X - moveX) > .0001 || Math.Abs(selected.Y - moveY) > .0001)
                { string id = (string)selected.Element.Attribute("ID"); DiagramDocument.SetCell(selected.Element, "PinX", selected.X); DiagramDocument.SetCell(selected.Element, "PinY", selected.Y); Record(moveBefore); RedrawSelect(id); }
                else RefreshInspector();
            }
        }
        void CancelMove() { if (moving && moveBefore != null) { moving = false; page.Xml = moveBefore; ShowPage(page, false); } }
        void ApplyEdit()
        {
            if (selected == null || busy || fullScreen) return;
            double x = selected.X, y = selected.Y;
            if (!selected.Connected && (!Double.TryParse(xInput.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x) || !Double.TryParse(yInput.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out y) || Double.IsNaN(x) || Double.IsInfinity(x) || Double.IsNaN(y) || Double.IsInfinity(y) || Math.Abs(x) > 96000 || Math.Abs(y) > 96000)) throw new InvalidDataException("请输入 -96000 到 96000 之间的像素坐标，小数点使用 . 。");
            if (!selected.Connected) { x /= 96; y /= 96; }
            if (text.Text == selected.Text && Math.Abs(x - selected.X) < .000001 && Math.Abs(y - selected.Y) < .000001) return;
            var before = new XDocument(page.Xml); string id = (string)selected.Element.Attribute("ID");
            if (text.Text != selected.Text)
            { var value = selected.Element.Element(DiagramDocument.V + "Text"); if (value == null) selected.Element.Add(new XElement(DiagramDocument.V + "Text", text.Text)); else value.ReplaceNodes(new XText(text.Text)); }
            if (!selected.Connected && (Math.Abs(x - selected.X) > .000001 || Math.Abs(y - selected.Y) > .000001))
            { DiagramDocument.SetCell(selected.Element, "PinX", x); DiagramDocument.SetCell(selected.Element, "PinY", y); }
            Record(before); RedrawSelect(id);
        }
        void Record(XDocument before)
        {
            undo.Push(new EditRecord { Page = page, Before = before, After = new XDocument(page.Xml) });
            if (undo.Count > 50) { var latest = undo.Take(50).Reverse().ToArray(); undo.Clear(); foreach (var item in latest) undo.Push(item); }
            redo.Clear(); dirty = true; UpdateTitle(); UpdateControls(); status.Text = "修改已应用 · 请另存为以保留修改";
        }
        void RedrawSelect(string id) { ShowPage(page, false); Select(renderer.Shapes.FirstOrDefault(s => (string)s.Element.Attribute("ID") == id)); }
        void Undo() { if (undo.Count == 0 || busy) return; var record = undo.Pop(); record.Page.Xml = new XDocument(record.Before); redo.Push(record); dirty = true; ShowPage(record.Page, false); UpdateTitle(); UpdateControls(); }
        void Redo() { if (redo.Count == 0 || busy) return; var record = redo.Pop(); record.Page.Xml = new XDocument(record.After); undo.Push(record); dirty = true; ShowPage(record.Page, false); UpdateTitle(); UpdateControls(); }
        bool SaveAs()
        {
            if (document == null || busy) return false;
            var dialog = new SaveFileDialog { Filter = "Visio 图表 (*.vsdx)|*.vsdx", FileName = System.IO.Path.GetFileNameWithoutExtension(document.FileName) + "-编辑.vsdx", AddExtension = true, DefaultExt = ".vsdx", Title = "另存为 VSDX" };
            if (dialog.ShowDialog(this) != true) return false;
            try { document.Save(dialog.FileName); recentFiles.Add(document.FileName); dirty = false; UpdateTitle(); status.Text = "已保存 · " + dialog.FileName; return true; } catch (Exception ex) { Error(ex); return false; }
        }
        bool ConfirmLeave()
        {
            if (!dirty) return true;
            var answer = MessageBox.Show(this, "当前文档有未保存的修改。是否先另存为？", "保存修改", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            return answer == MessageBoxResult.No || (answer == MessageBoxResult.Yes && SaveAs());
        }
        void FindNext()
        {
            if (renderer == null || String.IsNullOrWhiteSpace(search.Text)) return;
            var matches = renderer.Shapes.Where(s => s.Element.DescendantsAndSelf(DiagramDocument.V + "Text").Any(t => t.Value.IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0) || s.Text.IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (matches.Count == 0) { status.Text = "当前页未找到「" + search.Text + "」"; return; }
            searchIndex = (searchIndex + 1) % matches.Count; Select(matches[searchIndex]);
            var location = selected.Visual.TranslatePoint(new Point(selected.Width / 2, selected.Height / 2), scroll);
            scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset + location.X - scroll.ViewportWidth / 2); scroll.ScrollToVerticalOffset(scroll.VerticalOffset + location.Y - scroll.ViewportHeight / 2);
            status.Text = "查找结果 " + (searchIndex + 1) + " / " + matches.Count;
        }
        void ExportPng()
        {
            if (paper == null) return;
            var dialog = new SaveFileDialog { Filter = "PNG 图片 (*.png)|*.png", FileName = page.Name + ".png" }; if (dialog.ShowDialog(this) != true) return;
            var visual = new DiagramRenderer(document).Render(page); double scale = Math.Min(2, Math.Min(8192 / visual.Width, 8192 / visual.Height));
            int width = Math.Max(1, (int)Math.Ceiling(visual.Width * scale)), height = Math.Max(1, (int)Math.Ceiling(visual.Height * scale));
            if ((long)width * height > 32000000) scale *= Math.Sqrt(32000000.0 / ((long)width * height));
            width = Math.Max(1, (int)Math.Ceiling(visual.Width * scale)); height = Math.Max(1, (int)Math.Ceiling(visual.Height * scale));
            visual.Measure(new Size(visual.Width, visual.Height)); visual.Arrange(new Rect(0, 0, visual.Width, visual.Height));
            var drawing = new DrawingVisual(); using (var context = drawing.RenderOpen()) { context.PushTransform(new ScaleTransform(scale, scale)); context.DrawRectangle(new VisualBrush(visual), null, new Rect(0, 0, visual.Width, visual.Height)); }
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32); bitmap.Render(drawing); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap)); using (var output = File.Create(dialog.FileName)) encoder.Save(output); status.Text = "已导出 PNG · " + dialog.FileName;
        }
        async void ExportPdf()
        {
            if (document == null || busy) return;
            var dialog = new SaveFileDialog { Filter = "PDF 文档 (*.pdf)|*.pdf", FileName = System.IO.Path.GetFileNameWithoutExtension(document.FileName) + ".pdf", DefaultExt = ".pdf", AddExtension = true, Title = "导出 PDF（全部普通页面，包含背景）" };
            if (dialog.ShowDialog(this) != true) return;
            busy = true; UpdateControls();
            try
            {
                await PdfExporter.ExportAsync(document, dialog.FileName, (current, total) => status.Text = "正在导出 PDF · " + current + " / " + total + " 页…");
                status.Text = "已导出 PDF · " + dialog.FileName;
            }
            catch (Exception ex) { status.Text = "PDF 导出失败"; Error(ex); }
            finally { busy = false; UpdateControls(); }
        }
        void Print()
        {
            if (page == null) return; var dialog = new PrintDialog(); if (dialog.ShowDialog() != true) return;
            var visual = new DiagramRenderer(document).Render(page); var host = new Viewbox { Width = dialog.PrintableAreaWidth, Height = dialog.PrintableAreaHeight, Child = visual, Stretch = Stretch.Uniform }; host.Measure(new Size(host.Width, host.Height)); host.Arrange(new Rect(0, 0, host.Width, host.Height)); dialog.PrintVisual(host, page.Name);
        }
        void ShowHelp()
        {
            if (helpWindow != null) { helpWindow.Activate(); return; }
            var dialog = new Window { Title = "帮助 · 操作与快捷键", Owner = this, Width = 600, Height = 640, MinWidth = 480, MinHeight = 360, WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = FontFamily, FontSize = 13, Background = Brushes.White };
            helpWindow = dialog;
            var layout = new DockPanel { Margin = new Thickness(24) }; dialog.Content = layout;
            var close = new Button { Content = "关闭", Padding = new Thickness(22, 7, 22, 7), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            close.Click += delegate { dialog.Close(); }; DockPanel.SetDock(close, Dock.Bottom); layout.Children.Add(close);
            var content = new StackPanel();
            content.Children.Add(new TextBlock { Text = "常用操作与快捷键", FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 16) });
            string[,] shortcuts = {
                { "F1", "打开帮助" },
                { "Ctrl+O", "打开 VSDX 文件（也可将文件拖入窗口）" },
                { "Ctrl+S / Ctrl+Shift+S", "另存为 VSDX" },
                { "Ctrl+P", "打印当前页" },
                { "Ctrl+F", "查找当前页文字" },
                { "Enter（查找框内）/ F3", "查找下一项" },
                { "Ctrl+Z / Ctrl+Y", "撤销 / 重做（文本框中由文本框处理）" },
                { "Ctrl+Enter", "应用属性面板中的文字、坐标修改" },
                { "Ctrl++ / Ctrl+-", "放大 / 缩小（非文本输入时也可直接按 + / -）" },
                { "Ctrl+0 / Home", "适合页面（Home 在文本框中用于移动光标）" },
                { "Ctrl+1", "恢复 100% 缩放" },
                { "方向键", "平移画布（文本框中用于移动光标）" },
                { "PageUp / PageDown", "上一页 / 下一页" },
                { "F11", "进入 / 退出全屏展示" },
                { "Esc", "退出全屏；普通模式下取消拖动或选择" },
                { "滚轮 / 左键拖动", "围绕鼠标缩放 / 平移画布" },
                { "中键 / 空格+左键", "平移画布" },
                { "Ctrl+左键拖动图形", "移动未连接的顶层图形（全屏下仅平移画布）" }
            };
            var table = new Grid(); table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(205) }); table.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < shortcuts.GetLength(0); i++)
            {
                table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (int j = 0; j < 2; j++)
                {
                    var label = new TextBlock { Text = shortcuts[i, j], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 12, 6), Foreground = j == 0 ? blue : Brushes.Black };
                    Grid.SetRow(label, i); Grid.SetColumn(label, j); table.Children.Add(label);
                }
            }
            content.Children.Add(table);
            content.Children.Add(new TextBlock { Text = "全屏展示仅供浏览，隐藏编辑面板；支持缩放、拖动及翻页。退出后可继续编辑。修改需点击“应用修改”或按 Ctrl+Enter，再另存为以保留。", TextWrapping = TextWrapping.Wrap, Foreground = muted, Margin = new Thickness(0, 18, 0, 0), LineHeight = 22 });
            layout.Children.Add(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            dialog.PreviewKeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { dialog.Close(); e.Handled = true; } };
            dialog.Closed += delegate { helpWindow = null; }; dialog.Show();
        }
        bool HandleViewKey(Key key, ModifierKeys modifiers)
        {
            bool control = (modifiers & ModifierKeys.Control) != 0;
            if ((modifiers & (ModifierKeys.Alt | ModifierKeys.Windows)) != 0 || paper == null) return false;
            if (key == Key.Add || key == Key.OemPlus) SetZoom(zoom * 1.2);
            else if (key == Key.Subtract || key == Key.OemMinus) SetZoom(zoom / 1.2);
            else if (control && (key == Key.D0 || key == Key.NumPad0)) Fit();
            else if (control && (key == Key.D1 || key == Key.NumPad1)) { SetZoom(1); CenterPage(); }
            else if (modifiers == ModifierKeys.None && key == Key.Home) Fit();
            else if (modifiers == ModifierKeys.None && key == Key.PageDown) pages.SelectedIndex = Math.Min(document.Pages.Count - 1, pages.SelectedIndex + 1);
            else if (modifiers == ModifierKeys.None && key == Key.PageUp) pages.SelectedIndex = Math.Max(0, pages.SelectedIndex - 1);
            else if (modifiers == ModifierKeys.None && key == Key.Left) scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - 80);
            else if (modifiers == ModifierKeys.None && key == Key.Right) scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset + 80);
            else if (modifiers == ModifierKeys.None && key == Key.Up) scroll.ScrollToVerticalOffset(scroll.VerticalOffset - 80);
            else if (modifiers == ModifierKeys.None && key == Key.Down) scroll.ScrollToVerticalOffset(scroll.VerticalOffset + 80);
            else return false;
            return true;
        }
        void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F1) { ShowHelp(); e.Handled = true; return; }
            if (busy) return; bool control = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            try
            {
                if (e.Key == Key.F11 || (fullScreen && e.Key == Key.Escape)) ToggleFullScreen();
                else if (fullScreen) { e.Handled = HandleViewKey(e.Key, Keyboard.Modifiers); return; }
                else if (control && e.Key == Key.O) ChooseFile();
                else if (control && e.Key == Key.S) SaveAs();
                else if (control && e.Key == Key.P) Print();
                else if (control && e.Key == Key.F) { search.Focus(); search.SelectAll(); }
                else if (control && e.Key == Key.Enter) ApplyEdit();
                else if (e.Key == Key.F3) FindNext();
                else if (Keyboard.FocusedElement is TextBox) return;
                else if (control && e.Key == Key.Z) Undo();
                else if (control && e.Key == Key.Y) Redo();
                else if (e.Key == Key.Escape) { CancelMove(); scroll.ReleaseMouseCapture(); Select(null); }
                else { e.Handled = HandleViewKey(e.Key, Keyboard.Modifiers); return; }
                e.Handled = true;
            }
            catch (Exception ex) { Error(ex); }
        }
        void UpdateTitle() { filename.Text = (dirty ? "●  " : "") + System.IO.Path.GetFileName(document.FileName); Title = (dirty ? "* " : "") + System.IO.Path.GetFileName(document.FileName) + " — 小龚VisioLite"; }
        void UpdateControls() { foreach (var button in documentButtons) button.IsEnabled = document != null && !busy; undoButton.IsEnabled = undo.Count > 0 && !busy; redoButton.IsEnabled = redo.Count > 0 && !busy; pages.IsEnabled = recentButton.IsEnabled = defaultReaderButton.IsEnabled = !busy; RefreshInspector(); }
        void Error(Exception ex) { MessageBox.Show(this, ex.Message, "小龚VisioLite · 操作未完成", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    internal static class ReaderApp
    {
        [STAThread]
        public static int Main()
        {
            var application = new Application();
            application.DispatcherUnhandledException += delegate(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e) { MessageBox.Show(e.Exception.Message, "小龚VisioLite · 操作未完成", MessageBoxButton.OK, MessageBoxImage.Warning); e.Handled = true; };
            application.Run(new MainWindow()); return 0;
        }
    }
}



