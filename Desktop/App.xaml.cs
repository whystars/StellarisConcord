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

namespace SMT;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
#if SMT_SMOKE
        DispatcherUnhandledException += (_, a) =>
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "failure.txt"), a.Exception.ToString());
            a.Handled = true;
            Shutdown(2);
        };
#else
        DispatcherUnhandledException += (_, a) =>
        {
            MessageBox.Show(a.Exception.Message, "群星联机工具箱", MessageBoxButton.OK, MessageBoxImage.Warning);
            a.Handled = true;
        };
#endif
#if SMT_SMOKE
        MainWindow = new Main(new ReleaseUpdates(new System.Net.Http.HttpClient(SMT.Main.SmokeFeed)));
        MainWindow.Dispatcher.InvokeAsync(async () => await ((Main)MainWindow).Smoke());
#else
        MainWindow = new Main(new ReleaseUpdates());
        MainWindow.Show();
#endif
    }
}

public record Prefs
{
    public string Player { get; set; } = "";
    public string Library { get; set; } = "";
    public string Theme { get; set; } = "夜间";
    public bool Blessings { get; set; } = true;
    public bool FoldFingerprint { get; set; }
    public bool AutoUpdate { get; set; } = true;
    public string UpdateSource { get; set; } = "Automatic";
    public string MirrorUrl { get; set; } = "";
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
    TextBlock? status;
    bool compact => HeightNow < 710 || WidthNow < 1100;
    static readonly Brush Clear = Brushes.Transparent;
    Brush bg = null!, panel = null!, line = null!, soft = null!, fg = null!, muted = null!, accent = null!, amber = null!, warm = null!, button = null!;
    static Brush ColorOf(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + hex)); b.Freeze(); return b;
    }
    static bool SystemLight() => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is not 0;
    public Main(ReleaseUpdates updates)
    {
        updater = updates;
        Title = "SMT   ·   Stellaris Multiplayer Toolkit";
        Width = Math.Min(1270, SystemParameters.WorkArea.Width);
        Height = Math.Min(830, SystemParameters.WorkArea.Height);
        MinWidth = Math.Min(890, Width); MinHeight = Math.Min(580, Height);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = InterfaceFont; FontSize = 15; UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        Language = System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
        WindowStyle = WindowStyle.SingleBorderWindow;
        // WPF can resolve the frame nearest the OS caption and taskbar icon sizes.
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/SMT;component/Assets/smt.ico"),
            BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        root.Children.Add(shell); Content = root; content.Style = (Style)FindResource("ReportList");
#if SMT_SMOKE
        portable = true;
        folder = Path.Combine(AppContext.BaseDirectory, "SmokeData");
#else
        (portable, folder) = AppStorage.Resolve(AppContext.BaseDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetEnvironmentVariable("SMT_PORTABLE_DATA"));
#endif
        try
        {
            Directory.CreateDirectory(folder);
            if (File.Exists(SettingsPath)) prefs = JsonSerializer.Deserialize<Prefs>(File.ReadAllText(SettingsPath)) ?? new();
            history = new History(folder);
        }
        catch (Exception) { readOnly = true; }
        AllowDrop = true;
        DragOver += (_, e) => { e.Effects = inspectors.Count == 0 && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        Drop += async (_, e) => { if (inspectors.Count == 0 && e.Data.GetData(DataFormats.FileDrop) is string[] paths) await Import(paths); };
        PreviewKeyDown += async (_, e) =>
        {
            if (inspectors.Count != 0) return;
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
            {
                if (multi && view != 2 && roster.Items.Count >= 2) { view = 2; selected = ""; query = ""; Draw(true); }
                if (searchField != null) { e.Handled = true; searchField.Focus(); searchField.SelectAll(); }
                return;
            }
            if (Keyboard.Modifiers == ModifierKeys.None && e.Key == Key.F5 && !busy && !multi)
            { e.Handled = true; await Refresh(); return; }
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.D1) { e.Handled = true; Switch(false); return; }
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.D2) { e.Handled = true; Switch(true); return; }
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.V && Keyboard.FocusedElement is not TextBox)
            { e.Handled = true; await PasteAny(); }
        };
        Loaded += async (_, _) =>
        {
            Theme();
#if !SMT_SMOKE
            _ = AutoCheckAsync(Task.Delay, updateLifetime.Token);
#endif
            await Refresh();
        };
        Activated += (_, _) => ApplySystemTheme();
#if !SMT_SMOKE
        SystemEvents.UserPreferenceChanged += WindowsPreferencesChanged;
        Closed += (_,_) => SystemEvents.UserPreferenceChanged -= WindowsPreferencesChanged;
#endif
        SizeChanged += (_, e) =>
        {
            static (bool, bool, bool) Layout(Size s) => (s.Height < 710 || s.Width < 1100, s.Width < 850, s.Height < 600);
            if (IsLoaded && Layout(e.PreviousSize) != Layout(e.NewSize)) Draw();
        };
        StateChanged += (_, _) => { if (IsLoaded) Draw(); };
        ContentRendered += OnUpdateRendered;
        Closing += (_, e) =>
        {
            if (startingUpdate) { e.Cancel = true; return; }
            updateLifetime.Cancel();
            cancellation?.Cancel();
            foreach (var sheet in inspectors) sheet.Close();
        };
    }
    void WindowsPreferencesChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (!Dispatcher.HasShutdownStarted) Dispatcher.InvokeAsync(ApplySystemTheme);
    }

    void ApplySystemTheme()
    {
        if (!IsLoaded || inspectors.Count != 0 || prefs.Theme != "跟随系统" || SystemLight() == day) return;
        Theme();
        Draw();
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
        bg = C("F3F6FA", "0D1523"); panel = C("FFFFFF", "141F30"); line = C("DCE4EE", "253449");
        soft = C("EBF1F7", "19273A"); fg = C("152C45", "ECF3FE"); muted = C("50647B", "A1B4CA");
        accent = C("086E71", "6BE3D4"); amber = C("965005", "FFC381"); warm = C("FFF6E8", "2C2829");
        button = C("FFFFFF", "1D3046"); nav = C("E6EEF5", "101D2E"); active = C("C8E9EA", "163B46");
        dim = C("647990", "839AB4"); surface = C("E6F2F8", "112942"); rim = C("BDDCE7", "25536B");
        selection = C("D0E3F6", "233B55"); selectInk = C("234F7F", "C0DCFF");
        rowPick = C("E4EFFA", "20354C"); rowOver = C("F1F5FA", "1B2B3F");
        rowPickOver = C("D9E9F8", "263F59");
        var styles = Application.Current.Resources;
        styles["HoverWash"] = C("0C203F64", "12ABC9F5");
        styles["KeyInk"] = C("42679A", "A7C9F5");
        styles["InputInk"] = C("58749A", "799BC2");
        styles["CheckEdge"] = C("94ACC6", "57718C");
        styles["TickFill"] = C("416C9F", "A8CAF1");
        styles["TickInk"] = C("FFFFFF", "102337");
        styles["TextSurface"] = C("FFFFFF", "192A40");
        Background = bg; shell.Background = bg; Foreground = fg; MatchFrame();
    }
    void Tell(string text)
    {
        message = text;
        if (status != null) status.ToolTip = status.Text = text;
        if (busy && busyDetail != null) busyDetail.ToolTip = busyDetail.Text = text;
    }
    static string Date(long unix) => unix <= 0 ? "未知" : DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
    static string Val(string? v, string fallback = "未声明") => string.IsNullOrWhiteSpace(v) ? fallback : v;
    static string Warnings(Snapshot s) => string.Join(" · ", new[] { s.Warning, s.Mods.Count(m => m.Warning != "") is int n && n > 0 ? $"{n} 项本机异常" : "" }.Where(x => x != ""));
    static string Coverage(Snapshot s) => s.Mods.Any(m => m.Hash != "")
        ? $"深度校验 {s.Mods.Count(m => m.Hash != "")}/{s.Mods.Length} 个 Mod，复用 {s.Mods.Sum(m => m.Reused):N0} 个文件"
        : EnvironmentToken.KeyFor(s) != null ? "已有环境指纹，未做深度校验" : "快查 · 无环境指纹";

    readonly Dictionary<string, BitmapImage> assets = [];
    BitmapImage Asset(string file)
    {
        if (!assets.TryGetValue(file, out var image))
            assets[file] = image = new BitmapImage(new Uri("pack://application:,,,/SMT;component/Assets/" + file + ".png"));
        return image;
    }
    Image BrandMark(double size)
    {
        var mark = new Image
        {
            Source = Asset(day ? "logo-day" : "logo-night"),
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            SnapsToDevicePixels = true
        };
        RenderOptions.SetBitmapScalingMode(mark, BitmapScalingMode.Fant);
        return mark;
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
        FontSize = size switch { <= 12 => 13, 13 => 13.5, 14 => 14.5, _ => size },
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
        var color = primary ? (day ? Brushes.White : ColorOf("0B282D")) : kind switch
        {
            "link" => accent,
            "tab" => selectInk,
            "plain" => muted,
            _ => fg
        };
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
            Tag = primary ? "Primary" : null,
            Height = 37,
            Padding = new Thickness(compact ? 7 : flat ? 9 : 14, 0, compact ? 7 : flat ? 9 : 14, 0),
            Background = primary ? accent : flat ? Clear : button,
            BorderBrush = flat || primary ? Clear : line,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
            ToolTip = tip
        };
        if (label != "") b.MinHeight = 32;
        b.Click += (_, _) => click();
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
        b.Background = active ? selection : Clear;
        b.Height = 36;
        b.Padding = new Thickness(compact ? 11 : 15, 0, compact ? 11 : 15, 0);
        b.Margin = new Thickness(0, 0, 6, 0);
        return b;
    }
}
