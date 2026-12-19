// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shell;
using System.Text.Json;
using Microsoft.Win32;

namespace Concord;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
#if CONCORD_SMOKE
        DispatcherUnhandledException+=(_,a)=>{File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"failure.txt"),a.Exception.ToString());a.Handled=true;Shutdown(2);};
#else
        DispatcherUnhandledException += (_, a) =>
        {
            MessageBox.Show(a.Exception.Message, "群星同调院", MessageBoxButton.OK, MessageBoxImage.Warning);
            a.Handled = true;
        };
#endif
        MainWindow = new Main();
        MainWindow.Show();
    }
}

public record Prefs
{
    public string Player { get; set; } = "";
    public string Library { get; set; } = "";
    public string Theme { get; set; } = "跟随系统";
    public bool Blessings { get; set; } = true;
}
public partial class Main : Window
{
    static readonly string ProductVersion = typeof(Main).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "dev";
    readonly string folder;
    readonly bool portable;
    Prefs prefs = new();
    bool day, multi, busy, readOnly;
    string source = "", export = "", message = "", query = "", selected = "", lastLocalName = "";
    int view;
    bool descending;
    int sortIndex;
    History? history;
    Scan? local;
    readonly Roster roster = new();
    readonly HashSet<string> chosen = [];
    CancellationTokenSource? cancellation;
    readonly DockPanel shell = new();
    readonly ScrollViewer body = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly StackPanel content = new();
    TextBlock? status;
    bool compact => ActualHeight < 745 || ActualWidth < 1030;
    static readonly Brush Clear = Brushes.Transparent;
    Brush bg = null!, panel = null!, line = null!, soft = null!, fg = null!, muted = null!, accent = null!, amber = null!, warm = null!, button = null!;
    static Brush ColorOf(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + hex)); b.Freeze(); return b;
    }
    static bool SystemLight() => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is not 0;
    public Main()
    {
        Title = "群星同调院   ·   Mod 联机校验";
        Width = Math.Min(1240, SystemParameters.WorkArea.Width);
        Height = Math.Min(810, SystemParameters.WorkArea.Height);
        MinWidth = Math.Min(875, Width); MinHeight = Math.Min(580, Height);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = InterfaceFont; FontSize = 15; UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        Language = System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        WindowStyle = WindowStyle.None;
        Icon = Asset("icon");
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 51,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            UseAeroCaptionButtons = false,
            CornerRadius = new CornerRadius(0)
        });
        Content = shell; body.Content = content;
        portable = !File.Exists(Path.Combine(AppContext.BaseDirectory, "installed.mode"));
        folder = portable ? Environment.GetEnvironmentVariable("CONCORD_PORTABLE_DATA") ?? Path.Combine(AppContext.BaseDirectory, "Data") :
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StellarisConcord");
        try
        {
            Directory.CreateDirectory(folder);
            if (File.Exists(SettingsPath)) prefs = JsonSerializer.Deserialize<Prefs>(File.ReadAllText(SettingsPath)) ?? new();
            history = new History(folder);
        }
        catch (Exception) { readOnly = true; }
        AllowDrop = true;
        DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        Drop += async (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) await Import(paths); };
        PreviewKeyDown += async (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.V && Keyboard.FocusedElement is not TextBox)
            { e.Handled = true; await Paste(); }
        };
        Loaded += async (_, _) =>
        {
            Theme();
#if CONCORD_SMOKE
            if (Environment.GetEnvironmentVariable("CONCORD_FIXTURE") == "1") DemoEnvironment();
            else await Refresh();
            await Smoke();
#else
            await Refresh();
#endif
        };
        Activated += (_, _) => { if (IsLoaded && prefs.Theme == "跟随系统" && SystemLight() != day) { Theme(); Draw(); } };
        SizeChanged += (_, e) => { if (IsLoaded && (e.PreviousSize.Height < 745 != ActualHeight < 745 || e.PreviousSize.Width < 1030 != ActualWidth < 1030)) Draw(); };
        StateChanged += (_, _) => { shell.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0); if (IsLoaded) Draw(); };
        Closing += (_, _) => cancellation?.Cancel();
    }
    string SettingsPath => Path.Combine(folder, "settings.json");
    string Nick => string.IsNullOrWhiteSpace(prefs.Player) ? "本机玩家" : prefs.Player;
    void SavePrefs()
    {
        try { File.WriteAllText(SettingsPath, JsonSerializer.Serialize(prefs)); readOnly = false; }
        catch { readOnly = true; Tell("无法写入设置，本次改动仅在当前会话生效"); }
    }
    void Theme()
    {
        day = prefs.Theme == "日间" || (prefs.Theme == "跟随系统" && SystemLight());
        Brush C(string light, string dark) => ColorOf(day ? light : dark);
        bg = C("F4F8FA", "0D1521"); panel = C("FFFFFF", "121E2C"); line = C("D4E1E8", "283949");
        soft = C("EAF1F6", "192738"); fg = C("182F44", "E6EEF9"); muted = C("485F72", "A4B7CC");
        accent = C("056D66", "7BE8D4"); amber = C("92470B", "FFBF75"); warm = C("FFF1D8", "2A292A"); button = C("FCFEFF", "1B2C3E");
        Background = bg; shell.Background = bg; Foreground = fg;
    }
    void Tell(string text) { message = text; if (status != null) { status.Text = text; status.ToolTip = text; } }
    static string Date(long unix) => unix <= 0 ? "未知" : DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
    static string Val(string? v, string fallback = "未声明") => string.IsNullOrWhiteSpace(v) ? fallback : v;
    static string Warnings(Snapshot s) => string.Join(" · ", new[] { s.Warning, s.Mods.Count(m => m.Warning != "") is int n && n > 0 ? $"{n} 项本机异常" : "" }.Where(x => x != ""));
    static string Coverage(Snapshot s) => s.Mods.Any(m => m.Hash != "") ? $"已核对 {s.Mods.Count(m => m.Hash != "")}/{s.Mods.Length} 项文件，复用 {s.Mods.Sum(m => m.Reused):N0} 个文件" : "快查 · 未计算内容指纹";

    readonly Dictionary<string, BitmapImage> assets = [];
    BitmapImage Asset(string file)
    {
        if (!assets.TryGetValue(file, out var image))
            assets[file] = image = new BitmapImage(new Uri("pack://application:,,,/StellarisConcord;component/Assets/" + file + ".png"));
        return image;
    }
    static StackPanel Row(params UIElement[] items)
    {
        var r = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var item in items) r.Children.Add(item);
        return r;
    }
    static void DockTo(DockPanel p, UIElement e, Dock side) { DockPanel.SetDock(e, side); p.Children.Add(e); }
    static DockPanel Sides(UIElement left, UIElement right)
    {
        DockPanel p = new(); DockTo(p, right, Dock.Right); p.Children.Add(left); return p;
    }
    TextBlock T(string text, double size = 14, Brush? color = null, bool bold = false, bool mono = false) => new()
    {
        Text = text,
        FontSize = size switch { <= 12 => 13, 13 => 14, 14 => 15, _ => size },
        Foreground = color ?? fg,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
        FontFamily = mono ? NumericFont : InterfaceFont
    };
    TextBlock Para(string text, Brush? color = null)
    {
        var t = T(text, 14, color); t.TextTrimming = TextTrimming.None; t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 6, 0, 6); return t;
    }
    Border Box(UIElement item, Brush? fill = null, double pad = 0, double radius = 0, bool outline = false) => new()
    {
        Child = item,
        Background = fill,
        Padding = new Thickness(pad),
        CornerRadius = new CornerRadius(radius),
        BorderThickness = outline ? new Thickness(1) : new Thickness(0),
        BorderBrush = line
    };
    Button B(string label, Action click, string kind = "", IconName icon = IconName.None, string? tip = null)
    {
        bool primary = kind == "primary", flat = kind is "plain" or "link" or "tab";
        var color = primary ? (day ? Brushes.White : ColorOf("0B282D")) : kind is "link" or "tab" ? accent : kind == "plain" ? muted : fg;
        var r = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        if (icon != IconName.None)
        {
            var glyph = Symbol(icon, color);
            glyph.Margin = new Thickness(0, 0, label != "" ? 8 : 0, 0); DockTo(r, glyph, Dock.Left);
        }
        if (label != "") r.Children.Add(T(label, kind == "tab" ? 15 : 14, color, primary || kind == "tab"));
        var b = new Button
        {
            Content = r,
            Height = 36,
            Padding = new Thickness(compact ? 7 : flat ? 9 : 14, 0, compact ? 7 : flat ? 9 : 14, 0),
            Background = primary ? accent : flat ? Clear : button,
            BorderBrush = flat || primary ? Clear : line,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
            ToolTip = tip
        };
        if (label != "") b.MinHeight = 32;
        b.Click += (_, _) => click(); WindowChrome.SetIsHitTestVisibleInChrome(b, true);
        System.Windows.Automation.AutomationProperties.SetName(b, tip ?? label);
        return b;
    }
    TextBox Input(string value) => new()
    {
        Text = value,
        Padding = new Thickness(10, 5, 10, 5),
        FontSize = 15,
        FontFamily = InterfaceFont,
        Background = panel,
        BorderBrush = line,
        Foreground = fg,
        CaretBrush = fg,
        MinHeight = 37,
        VerticalContentAlignment = VerticalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };
    Button Tab(string label, bool active, Action click, IconName icon = IconName.None)
    {
        var b = B(label, click, active ? "tab" : "plain", icon);
        if (active) b.BorderThickness = new Thickness(0, 0, 0, 3);
        if (active) b.BorderBrush = accent;
        b.Height = compact ? 44 : 55; b.Margin = new Thickness(0, 0, 10, 0); return b;
    }
    void Draw(bool reset = false)
    {
        var scroll = reset ? 0 : body.VerticalOffset;
        shell.Children.Clear();
        var brand = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, compact ? 12 : 44, 0) };
        brand.Children.Add(T("群星同调院", 18, fg, true));
        brand.Children.Add(T("Mod 联机校验", 11, muted));
        var logo = new Image { Source = Asset(day ? "logo-day" : "logo-night"), Width = 38, Height = 38, Cursor = Cursors.Hand, ToolTip = "关于群星同调院" };
        WindowChrome.SetIsHitTestVisibleInChrome(logo, true); logo.MouseLeftButtonUp += (_, _) => About();
        var tabs = Row(logo, brand, Tab("本机校验", !multi, () => Switch(false), IconName.Monitor), Tab("多人对比", multi, () => Switch(true), IconName.Players));
        var tools = Row(B(compact ? "" : "历史记录", ShowHistory, "plain", IconName.History, "历史记录"),
            B("", () => { prefs.Theme = day ? "夜间" : "日间"; SavePrefs(); Theme(); Draw(); }, "plain", day ? IconName.Sun : IconName.Moon, "切换昼夜"),
            B("", Settings, "plain", IconName.Settings, "设置"), B("", () => WindowState = WindowState.Minimized, "plain", IconName.Minimize, "最小化"),
            B("", () => WindowState = WindowState.Maximized == WindowState ? WindowState.Normal : WindowState.Maximized, "plain", WindowState == WindowState.Maximized ? IconName.Restore : IconName.Maximize, "最大化或还原"),
            B("", Close, "plain", IconName.Close, "关闭"));
        var top = Box(Sides(tabs, tools), day ? panel : ColorOf("0E1825"));
        top.Padding = new Thickness(compact ? 16 : 28, 0, 6, 0); top.Height = compact ? 49 : 64; top.BorderBrush = line; top.BorderThickness = new Thickness(0, 0, 0, 1);
        DockTo(shell, top, Dock.Top);
        status = T(message, 13, muted); status.ToolTip = message;
        var foot = Box(Sides(status, T((readOnly ? "无法保存设置" : Environment.GetEnvironmentVariable("CONCORD_FALLBACK") == "1" ? "便携版 · 已改存用户目录" : portable ? "便携版" : "安装版") + "   ·   v" + ProductVersion, 12, muted)), soft);
        foot.Padding = new Thickness(22, 0, 20, 0); foot.Height = 33; DockTo(shell, foot, Dock.Bottom);
        DockTo(shell, Hero(), Dock.Top);
        var margin = compact ? 18 : 36;
        var bar = Toolbar(); bar.Margin = new Thickness(margin, 0, margin, 0);
        DockTo(shell, bar, Dock.Top);
        content.Margin = new Thickness(margin, 4, margin, 18);
        shell.Children.Add(body);
        RenderBody();
        body.ScrollToVerticalOffset(scroll);
    }
    void Switch(bool compare)
    {
        if (multi == compare) return;
        multi = compare; query = ""; Draw(true);
    }
}
