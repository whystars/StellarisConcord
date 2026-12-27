// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

namespace Concord;

public partial class Main
{
    MessageBoxResult Confirm(string title, string message, string accept, string? alternative = null, Window? owner = null)
    {
        var result = MessageBoxResult.Cancel;
        Dialog(title, (w, p) =>
        {
            p.Children.Add(T(title, 18, fg, true));
            p.Children.Add(Para(message));
            var controls = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            void Choose(MessageBoxResult choice) { result = choice; w.Close(); }
            controls.Children.Add(B(accept, () => Choose(MessageBoxResult.Yes), "primary"));
            if (alternative != null) controls.Children.Add(B(alternative, () => Choose(MessageBoxResult.No)));
            controls.Children.Add(B("取消", w.Close, "plain"));
            p.Children.Add(controls);
        }, 560, owner);
        return result;
    }

    void Dialog(string title, Action<Window, StackPanel> build, double width = 560, Window? owner = null)
    {
        var w = new Window
        {
            Title = title,
            Owner = owner ?? this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = bg,
            Foreground = fg,
            FontFamily = FontFamily,
            FontSize = 15,
            SizeToContent = SizeToContent.Height,
            MaxHeight = Math.Min(720, SystemParameters.WorkArea.Height - 24),
            Width = Math.Min(width, SystemParameters.WorkArea.Width - 20),
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false
        };
        var stack = new StackPanel { Margin = new Thickness(23, 15, 23, 22) };
        w.Content = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        w.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); };
        build(w, stack); w.ShowDialog();
    }
    string? Ask(string label, string current)
    {
        string? result = null;
        Dialog(label, (w, p) =>
        {
            p.Children.Add(Para("昵称会显示在校验结果中。请使用队友熟悉的名字。"));
            var input = Input(current); input.MaxLength = 24; input.Margin = new Thickness(0, 10, 0, 14);
            p.Children.Add(input);
            var ok = B("确定", () => { if (!string.IsNullOrWhiteSpace(input.Text)) { result = input.Text.Trim(); w.Close(); } }, "primary");
            ok.IsDefault = true; p.Children.Add(Row(ok, B("取消", w.Close)));
            w.ContentRendered += (_, _) => { input.Focus(); input.SelectAll(); };
        }, 430);
        return result;
    }
    void EditName()
    {
        if (busy) return;
        var name = Ask("玩家昵称", prefs.Player);
        if (name == null || name == prefs.Player) return;
        var old = roster.Items.FirstOrDefault(s => s.Player == lastLocalName);
        if (old != null) { roster.Remove(old); lastLocalName = ""; }
        prefs.Player = name; SavePrefs();
        if (local != null) local = local with { Data = local.Data with { Player = name } };
        Draw();
    }
    bool EnsureName() { if (prefs.Player == "") EditName(); return prefs.Player != ""; }
    void Settings()
    {
        string? theme = null, library = null; bool fun = prefs.Blessings, checkUpdates = false;
        var updateSource = prefs.UpdateSource == "Mirror" ? UpdateSourceChoice.CustomMirror :
            Enum.TryParse<UpdateSourceChoice>(prefs.UpdateSource, out var savedSource) && Enum.IsDefined(savedSource)
                ? savedSource : UpdateSourceChoice.Automatic;
        string mirrorUrl = prefs.MirrorUrl;
        Dialog("同调院设置", (w, p) =>
        {
            p.Children.Add(Para("外观", accent));
            var themes = Row();
            foreach (string mode in new[] { "跟随系统", "日间", "夜间" })
            {
                var b = new RadioButton { Content = mode, GroupName = "theme", Foreground = fg, Margin = new Thickness(0, 9, 24, 10), IsChecked = prefs.Theme == mode };
                b.Checked += (_, _) => theme = mode; themes.Children.Add(b);
            }
            p.Children.Add(themes);
            var bless = new CheckBox { Content = "显示同调院彩蛋", Foreground = fg, IsChecked = fun, Margin = new Thickness(0, 5, 0, 14) };
            p.Children.Add(bless);
            p.Children.Add(Para("Steam 游戏库   ·   选择包含 steamapps 的目录", accent));
            var path = Input(prefs.Library); path.IsReadOnly = true; path.IsEnabled = !busy;
            p.Children.Add(path);
            var controls = Row(B("选择目录", () =>
            {
                var dir = new OpenFolderDialog { Title = "选择 Steam 游戏库或 steamapps 目录" };
                if (dir.ShowDialog(w) == true) path.Text = dir.FolderName;
            }), B("恢复自动识别", () => path.Text = "", "plain"));
            controls.Margin = new Thickness(0, 9, 0, 12); controls.IsEnabled = !busy; p.Children.Add(controls);
            p.Children.Add(Para("应用更新", accent));
            var updateModes = new ComboBox { MinWidth = 235, Height = 36, Margin = new Thickness(0, 0, 0, 8), Background = panel, Foreground = fg };
            foreach (var mode in Enum.GetValues<UpdateSourceChoice>())
                updateModes.Items.Add(new ComboBoxItem { Content = mode switch
                {
                    UpdateSourceChoice.Automatic => "自动选择（推荐）",
                    UpdateSourceChoice.GitHub => "只用 GitHub",
                    UpdateSourceChoice.GhProxy => "只用 gh-proxy.com",
                    UpdateSourceChoice.GhProxyNet => "只用 ghproxy.net",
                    _ => "自定义镜像"
                }, Tag = mode });
            updateModes.SelectedIndex = (int)updateSource;
            p.Children.Add(updateModes);
            var mirror = Input(mirrorUrl); mirror.MaxLength = 512; mirror.ToolTip = "自定义镜像根地址，必须使用 HTTPS";
            mirror.Visibility = updateSource == UpdateSourceChoice.CustomMirror ? Visibility.Visible : Visibility.Collapsed;
            var mirrorHint = Para("自定义镜像需提供 latest/update.json、latest/update.sig 和版本目录中的发布文件。", muted);
            mirrorHint.Visibility = mirror.Visibility;
            updateModes.SelectionChanged += (_, _) =>
            {
                if (updateModes.SelectedItem is ComboBoxItem item && item.Tag is UpdateSourceChoice mode)
                {
                    updateSource = mode;
                    mirror.Visibility = mirrorHint.Visibility = mode == UpdateSourceChoice.CustomMirror ? Visibility.Visible : Visibility.Collapsed;
                }
            };
            p.Children.Add(mirror);
            p.Children.Add(mirrorHint);
            p.Children.Add(Para("自动模式会并行检查 GitHub 和两条国内线路。清单签名通过后才会提示更新，下载包还会校验 SHA-256。", muted));
            p.Children.Add(B("检查更新", () => { library = path.Text; fun = bless.IsChecked == true; mirrorUrl = mirror.Text.Trim(); checkUpdates = true; w.Close(); }, "plain", IconName.Download));
            p.Children.Add(Para((portable ? "便携数据" : "用户数据") + "　" + folder, muted));
            if (readOnly) p.Children.Add(Para("目录不可写。请把便携版移动到可写文件夹。", amber));
            var ok = B("保存设置", () => { library = path.Text; fun = bless.IsChecked == true; mirrorUrl = mirror.Text.Trim(); w.Close(); }, "primary");
            p.Children.Add(Row(ok, B("关于同调院", () => { w.Close(); About(); }, "link")));
        });
        if (library == null) return;
        bool rescan = prefs.Library != library;
        prefs.Library = library; prefs.Theme = theme ?? prefs.Theme; prefs.Blessings = fun;
        prefs.UpdateSource = updateSource.ToString(); prefs.MirrorUrl = mirrorUrl;
        SavePrefs(); Theme(); Draw(); if (rescan) _ = Refresh();
        if (checkUpdates) _ = CheckForUpdatesAsync(true);
    }
    void About()
    {
        Dialog("关于群星同调院", (w, p) =>
        {
            var crest = new Image { Source = Asset(day ? "logo-day" : "logo-night"), Width = 80, Height = 80, ToolTip = "查看院务通告" };
            var quote = Para("愿万千机魂，共应一声。", accent);
            Click(crest, () => quote.Text = "帝皇的光芒能穿透亚空间，暂时还照不进 Steam 的下载队列。");
            p.Children.Add(crest); p.Children.Add(T("群星同调院   ·   Stellaris Concord", 19, fg, true));
            p.Children.Add(quote); p.Children.Add(Para($"v{ProductVersion}    ·    GPL-3.0-only\n独立制作的群星 Mod 联机校验工具。判断基于本地记录，能否联机请以游戏内结果为准。", muted));
            p.Children.Add(B("查看开源许可", () =>
            {
                using var reader = new StreamReader(typeof(Main).Assembly.GetManifestResourceStream("GPL.txt")!);
                using var third = new StreamReader(typeof(Main).Assembly.GetManifestResourceStream("ThirdParty.txt")!);
                using var font = new StreamReader(typeof(Main).Assembly.GetManifestResourceStream("FontNotice.txt")!);
                using var ofl = new StreamReader(typeof(Main).Assembly.GetManifestResourceStream("FontLicense.txt")!);
                Dialog("GPL-3.0-only 与第三方声明", (sub, box) =>
                {
                    foreach (var document in new[] { font, ofl, reader, third })
                        box.Children.Add(Para(document.ReadToEnd()));
                }, 720);
            }));
        });
    }
    void Details(Mod m)
    {
        Dialog(m.Name, (w, p) =>
        {
            p.Children.Add(Para(m.Name, accent));
            p.Children.Add(Para($"创意工坊 ID　{m.Id}\nMod 版本　{Val(m.Version)}\n声明支持　{Val(m.Supports)}\n更新时间　{Date(m.Updated)}\n安装批次　{Val(m.Batch, "未知")}"));
            if (m.Warning != "") p.Children.Add(Para(m.Warning, amber));
            if (m.Hash != "") p.Children.Add(Para($"文件指纹　{m.Algorithm}　·　{m.Files:N0} 文件　·　复用 {m.Reused:N0}\n{m.Hash}", muted));
            else p.Children.Add(Para("尚未计算文件指纹", muted));
            var bar = Row();
            if (!m.Local) bar.Children.Add(B("打开创意工坊", () => OpenWorkshop(m.Id), "link", IconName.External));
            if (!multi && !busy) bar.Children.Add(B("仅校验此项", () => { w.Close(); _ = Deep([m.Id], false); }));
            p.Children.Add(bar);
        });
    }
    async void Online()
    {
        if (local == null || busy) return;
        var input = local.Data;
        if (Confirm("可选联网检查", "本次向 Steam 发送已启用的创意工坊 ID。不会发送昵称、路径或日志。公开更新时间仅作参考。", "查询更新") != MessageBoxResult.Yes) return;
        busy = true;
        using var cts = new CancellationTokenSource();
        cancellation = cts; Tell("正在查询 Steam 公开更新时间…"); Draw();
        Dictionary<string, long> dates;
        try { dates = await WorkshopUpdate.Query(input, cts.Token); }
        catch (Exception) { Tell(cts.IsCancellationRequested ? "已取消查询" : "未能核实公开信息，离线结论保持不变。"); return; }
        finally { busy = false; cancellation = null; Draw(); }
        Tell($"已收到 {dates.Count} 项公开记录，离线结论保持不变。");
        Dialog("创意工坊更新 · 仅供参考", (w, p) =>
        {
            p.Children.Add(Para($"来源    Steam Workshop    ·    查询于 {DateTime.Now:g}。公开时间较晚不代表一定缺少更新。", muted));
            foreach (var m in input.Mods.Where(m => !m.Local).OrderByDescending(m => m.Updated > 0 && dates.GetValueOrDefault(m.Id) > m.Updated))
            {
                var t = dates.GetValueOrDefault(m.Id);
                bool newer = m.Updated > 0 && t > m.Updated;
                string label = newer ? "可能有更新" : m.Updated == 0 || t == 0 ? "无法确认" : "未发现更新线索";
                var text = Para($"{m.Name}    ·    {label}\n本地 {Date(m.Updated)}    公开 {Date(t)}", newer ? amber : fg);
                AddLine(p, Sides(text, B("创意工坊", () => OpenWorkshop(m.Id), "link")));
            }
        }, 760);
    }
    async void Recent()
    {
        if (local == null) return;
        var scan = local;
        try
        {
            var since = DateTime.Now.AddDays(-7);
            DateTime? success = history?.List().FirstOrDefault(h => h.Pinned)?.Data.Time.LocalDateTime;
            var records = await Task.Run(() => History.Recent(scan, since));
            Dialog("创意工坊更新记录", (w, p) =>
            {
                p.Children.Add(Para("仅列出当前启用项在 Steam 日志中的事件。发现更新的时间不代表实际安装完成时间。", muted));
                var summary = Para("", accent);
                var events = Para("");
                void Display(DateTime time, string[] changes)
                {
                    summary.Text = $"{time:g} 至今   ·   {changes.Length} 条日志事件";
                    events.Text = changes.Length == 0 ? "没有可用记录。日志有可能已被轮换。" : string.Join("\n\n", changes);
                }
                var controls = Row();
                void Choice(string label, DateTime from) => controls.Children.Add(B(label, async () =>
                {
                    controls.IsEnabled = false;
                    try { Display(from, await Task.Run(() => History.Recent(scan, from))); }
                    catch { summary.Text = "日志读取失败"; events.Text = ""; }
                    finally { controls.IsEnabled = true; }
                }));
                Choice("过去 24 小时", DateTime.Now.AddHours(-24)); Choice("近 7 天", since);
                Choice("近 30 天", DateTime.Now.AddDays(-30));
                if (success != null) Choice("上次成功联机以来", success.Value);
                p.Children.Add(controls); p.Children.Add(summary); p.Children.Add(events);
                Display(since, records);
            }, 740);
        }
        catch (Exception e) { Tell("日志不可用 · " + e.Message); }
    }
    void ShowHistory()
    {
        if (history == null) { Tell("本机历史目录不可用"); return; }
        try
        {
            Snapshot? previous = null;
            Dialog("校验历史", (w, p) =>
            {
                p.Children.Add(Para("选择一条记录与本机当前环境对比。历史单独显示，不参与多人票数。", muted));
                var rows = new StackPanel();
                void Reload()
                {
                    rows.Children.Clear();
                    foreach (var entry in history.List())
                    {
                        var s = entry.Data;
                        var title = Para($"{(entry.Pinned ? "★  " : "")}{s.Time.LocalDateTime:yyyy-MM-dd HH:mm:ss}    {s.Playset}    ·    {s.Mods.Length} 个 Mod    ·    {s.Mods.Count(m => m.Hash != "")} 份指纹");
                        var actions = Row(B("与本机对比", () => { previous = s; w.Close(); }, "link"),
                            B(entry.Pinned ? "取消标记" : "标记联机成功", () =>
                            {
                                history.SetPinned(entry.Id, !entry.Pinned); Reload();
                                if (!entry.Pinned && prefs.Blessings) Tell("已固定记录。奉帝皇之名，本院证明，上次确实能进。");
                            }, "plain"));
                        AddLine(rows, Sides(title, actions));
                    }
                    if (rows.Children.Count == 0) rows.Children.Add(Para("还没有保存过本机检查结果。"));
                }
                Reload(); p.Children.Add(rows);
                p.Children.Add(B("清理未标记的历史", () =>
                {
                    if (Confirm("清理历史", "永久删除所有未标记的校验历史？", "删除未标记的历史", owner: w) == MessageBoxResult.Yes)
                    { history.ClearUnpinned(); Reload(); }
                }, "plain"));
            }, 810);
            if (previous != null)
            {
                if (local == null) { Tell("请先完成本机快查"); return; }
                var changes = Comparison.Run([previous with { Player = "历史" }, local.Data with { Player = "当前" }]);
                Dialog("历史变化", (w, p) =>
                {
                    p.Children.Add(Para($"从 {previous.Time.LocalDateTime:g} 到 {local.Data.Time.LocalDateTime:g}", accent));
                    if (changes.Count == 0) p.Children.Add(Para("可比项目没有变化。"));
                    foreach (var change in changes)
                    {
                        var a = previous.Mods.FirstOrDefault(m => m.Id == change.Id);
                        var b = local.Data.Mods.FirstOrDefault(m => m.Id == change.Id);
                        string Show(Mod? m) => m == null ? "未启用" : $"{Val(m.Version)}   {Date(m.Updated)}   {m.Batch}";
                        p.Children.Add(Para(change.Name + "    " + change.Reason, amber));
                        p.Children.Add(Para(change.Id.StartsWith('@') ? change.Detail : $"历史    {Show(a)}\n当前    {Show(b)}"));
                    }
                }, 730);
            }
        }
        catch (Exception e) { Tell("无法读取历史 · " + e.Message); }
    }
}
