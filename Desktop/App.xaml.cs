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
    public string Theme { get; set; } = "跟随系统";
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
    Brush positive = null!, bg = null!, panel = null!, line = null!, soft = null!, fg = null!, muted = null!, accent = null!, amber = null!, warm = null!, button = null!;
    static Brush ColorOf(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + hex)); b.Freeze(); return b;
    }
    const string Personalize = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    static bool SystemLight() => Registry.GetValue(Personalize, "AppsUseLightTheme", 1) is not 0;
    static bool TaskbarLight() => Registry.GetValue(Personalize, "SystemUsesLightTheme", 1) is not 0;

    // Both tiles have their own opaque background. Optimize the shared
    // caption/taskbar icon for the taskbar, independent of the app palette.
    readonly Dictionary<string, BitmapFrame> windowIcons = [];
    void SetWindowMark(bool lightTaskbar)
    {
        var name = lightTaskbar ? "smt" : "smt-night";
        if (!windowIcons.TryGetValue(name, out var icon))
            windowIcons[name] = icon = BitmapFrame.Create(
                new Uri($"pack://application:,,,/SMT;component/Assets/{name}.ico"),
                BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        if (Icon != icon) Icon = icon;
    }

    static ModifierKeys ModifiersFor(KeyEventArgs e)
    {
#if SMT_SMOKE
        // Synthetic events must not inherit keys held in the foreground app.
        if (e.InputSource is InputSource input) return input.Modifiers;
#endif
        return e.KeyboardDevice.Modifiers;
    }

    public Main(ReleaseUpdates updates)
    {
        updater = updates;
        Title = "SMT   ·   群星联机工具箱";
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
        SetWindowMark(TaskbarLight());
        ConfigureInput();
        AllowDrop = true;
        DragOver += (_, e) => { e.Effects = inspectors.Count == 0 && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        Drop += async (_, e) => { if (inspectors.Count == 0 && e.Data.GetData(DataFormats.FileDrop) is string[] paths) await Import(paths); };
        PreviewKeyDown += async (_, e) =>
        {
            if (inspectors.Count != 0) return;
            var modifiers = ModifiersFor(e);
            if (modifiers == ModifierKeys.Control && e.Key == Key.F)
            {
                if (multi && view != 2 && roster.Items.Count >= 2) { view = 2; selected = ""; query = ""; Draw(true); }
                if (searchField != null) { e.Handled = true; searchField.Focus(); searchField.SelectAll(); }
                return;
            }
            if (modifiers == ModifierKeys.None && e.Key == Key.F5 && !busy && !multi)
            { e.Handled = true; await Refresh(); return; }
            if (modifiers == ModifierKeys.Control && e.Key == Key.D1) { e.Handled = true; Switch(false); return; }
            if (modifiers == ModifierKeys.Control && e.Key == Key.D2) { e.Handled = true; Switch(true); return; }
            if (modifiers == ModifierKeys.Control && e.Key == Key.V && Keyboard.FocusedElement is not TextBox)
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
            static (bool, bool, bool, bool, bool) Layout(Size s) => (s.Height < 710 || s.Width < 1100, s.Width < 850, s.Height < 600, s.Height < 640, s.Height < 740);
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
        if (!IsLoaded) return;
        if (inspectors.Count == 0 && WantsDay() != day) RefreshTheme();
        else SetWindowMark(TaskbarLight());
    }

    string SettingsPath => Path.Combine(folder, "settings.json");
    string Nick => string.IsNullOrWhiteSpace(prefs.Player) ? "本机玩家" : prefs.Player;
    void SavePrefs()
    {
        try { File.WriteAllText(SettingsPath, JsonSerializer.Serialize(prefs)); readOnly = false; }
        catch { readOnly = true; Tell("无法写入设置，本次改动仅在当前会话生效"); }
    }
    bool WantsDay() => prefs.Theme == "日间" || (prefs.Theme == "跟随系统" && SystemLight());
    void Theme()
    {
        day = WantsDay();
        SetWindowMark(TaskbarLight());
        Brush C(string light, string dark) => ColorOf(day ? light : dark);
        bg = C("FAF8F6", "161622"); panel = C("FFFFFF", "20202F"); line = C("E5E0DE", "353445");
        soft = C("F4F1EF", "2A293B"); fg = C("282438", "FAF5F3"); muted = C("635F70", "BCB8CD");
        positive = C("10736A", "70D6C2");
        accent = C("AB431C", "FFB681"); amber = C("8C4B08", "FFD480"); warm = C("FFF5E6", "382D2C");
        button = C("FFFFFF", "323147"); nav = C("F2EEEC", "1C1C2B"); active = C("FFE4CE", "483035");
        dim = C("756F81", "A49EB8"); surface = C("FFF0DB", "302440"); rim = C("ECD4BA", "59405B");
        selection = C("FFE0C7", "493039"); selectInk = C("8B3411", "FFC39B");
        rowPick = C("FFF2E7", "382C38"); rowOver = C("F7F5FA", "2B2A3F");
        rowPickOver = C("FFE6D3", "48333B");
        var styles = Application.Current.Resources;
        styles["HoverWash"] = C("142D174F", "18E8E3FF");
        styles["KeyInk"] = C("924420", "FFBC8B");
        styles["InputInk"] = C("A15E40", "DDAB8F");
        styles["CheckEdge"] = C("ACA6B6", "77748E");
        styles["TickFill"] = accent;
        styles["TickInk"] = C("FFFFFF", "332030");
        styles["TextSurface"] = panel;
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
        var color = primary ? (day ? Brushes.White : ColorOf("332030")) : kind switch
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
