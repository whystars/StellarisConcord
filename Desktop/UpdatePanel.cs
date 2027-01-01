// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;

namespace SMT;

public partial class Main
{
    Border? updateSlot;
    void RefreshUpdateNav()
    {
        if (updateSlot == null) return;
        updateSlot.Child = Nav(restoredUpdate ? "更新已回退" : Available != null ? "发现新版本" : "软件更新",
            IconName.Download, ShowUpdates, Available != null || restoredUpdate);
    }

    void ShowUpdates()
    {
        try
        {
            Dialog("软件更新", (pane, panel) =>
            {
                var summary = new StackPanel();
                panel.Children.Add(summary);
                panel.Children.Add(M(Rule(), 0, 20, 0, 17));
                var auto = new CheckBox { Content = "自动检查更新", Foreground = fg, FontSize = 14, IsChecked = prefs.AutoUpdate };
                auto.Click += (_, _) => { prefs.AutoUpdate = auto.IsChecked == true; SavePrefs(); };
                panel.Children.Add(Sides(T("更新来源", 16, fg, true), auto));
                var options = new WrapPanel { Margin = new Thickness(0, 13, 0, 2) };
                panel.Children.Add(options);
                var custom = Input(prefs.MirrorUrl);
                custom.MaxLength = 512;
                custom.ToolTip = "HTTPS 镜像根地址";
                panel.Children.Add(custom);
                var hint = Para("", muted);
                panel.Children.Add(hint);
                var results = new StackPanel();
                panel.Children.Add(results);
                var mode = UpdateMode;
                void Choose()
                {
                    hint.Foreground = muted;
                    options.Children.Clear();
                    foreach (var (label, value) in new[]{("自动",UpdateSourceChoice.Automatic),("GitHub",UpdateSourceChoice.GitHub),
                        ("gh-proxy.com",UpdateSourceChoice.GhProxy),("ghproxy.net",UpdateSourceChoice.GhProxyNet),("自定义",UpdateSourceChoice.CustomMirror)})
                    {
                        var b = B(label, () =>
                        {
                            if (mode == value) return;
                            mode = value;
                            Choose();
                            Render();
                            if (mode != UpdateSourceChoice.CustomMirror) _ = Apply();
                            else custom.Focus();
                        }, value == mode ? "tab" : "plain");
                        b.Background = mode == value ? selection : soft;
                        b.Padding = new Thickness(11, 0, 11, 0); b.Height = 34;
                        options.Children.Add(M(b, 0, 0, 6, 4));
                    }
                    bool manual = mode == UpdateSourceChoice.CustomMirror;
                    custom.Visibility = manual ? Visibility.Visible : Visibility.Collapsed;
                    hint.Text = manual ? "填入 HTTPS 根地址，点击「保存并检查」后生效。" :
                        mode == UpdateSourceChoice.Automatic ? "同时核对三条线路。优先选最新的已签名版本，下载失败时自动换线。" : "仅使用所选线路检查和下载更新。";
                }
                bool Editing() => mode != UpdateMode || (mode == UpdateSourceChoice.CustomMirror && custom.Text.Trim() != prefs.MirrorUrl);
                async Task Apply()
                {
                    if (mode == UpdateSourceChoice.CustomMirror && !ReleaseUpdates.TryCustomMirror(custom.Text.Trim(), out _))
                    {
                        hint.Text = "请输入 HTTPS 根地址，不能包含账号、查询参数或片段。";
                        hint.Foreground = amber;
                        custom.Focus();
                        return;
                    }
                    if (Editing())
                    {
                        prefs.UpdateSource = mode.ToString();
                        if (mode == UpdateSourceChoice.CustomMirror) prefs.MirrorUrl = custom.Text.Trim();
                        SavePrefs();
                        updateCheck = null;
                    }
                    await CheckForUpdatesAsync();
                }
                void Render()
                {
                    bool locked = checkingUpdates || download != null;
                    options.IsEnabled = custom.IsEnabled = !locked;
                    summary.Children.Clear(); results.Children.Clear();
                    paintTransfer = null;
                    var check = Editing() ? null : updateCheck;
                    var offer = check == null ? null : Available;
                    var version = check?.Offer?.Release.Version;
                    string title = startingUpdate ? "正在交给更新程序" : download != null ? "正在下载更新" :
                        checkingUpdates ? "正在核对发布清单…" : offer != null ? "发现新版本" :
                        version != null ? (ProductVersion == version ? "已是最新版本" : "本机版本较新") :
                        check == null ? "检查新版本" : check.Results.All(x => x.State == RouteState.Missing) ? "未找到发布清单" : "检查未完成";
                    var checkButton = B(checkingUpdates ? "检查中" : mode == UpdateSourceChoice.CustomMirror ? "保存并检查" :
                        check == null ? "检查更新" : "重新检查", async () => await Apply(), offer == null ? "primary" : "plain", IconName.Refresh);
                    checkButton.IsEnabled = !locked;
                    var headline = Row(T(title, 22, fg, true));
                    if (offer != null) headline.Children.Add(M(T("v" + offer.Release.Version, 19, accent, true, true), 11, 2));
                    summary.Children.Add(Sides(headline, download == null ? checkButton : T("")));
                    summary.Children.Add(M(T($"当前版本  v{ProductVersion}    ·    {(portable ? "便携版" : "安装版")}    ·    Windows x64", 14, muted), 0, 3));
                    if (restoredUpdate) summary.Children.Add(Para("上次更新未完成，已重新启动原版本。", amber));
                    if (!Editing() && updateError.Length > 0) summary.Children.Add(Para(updateError, amber));
                    if (download != null)
                    {
                        if (startingUpdate) summary.Children.Add(Para("校验已通过，工具箱即将重启。"));
                        else DownloadProgress(summary);
                    }
                    else if (!checkingUpdates && offer != null)
                    {
                        var size = Package(offer).Size / 1048576d;
                        if (offer.Release.Notes.Length > 0) summary.Children.Add(M(Para(offer.Release.Notes), 0, 15, 0, 14));
                        summary.Children.Add(M(Sides(Row(B("下载并重启", async () => await DownloadAndApplyAsync(offer), "primary", IconName.Download),
                            M(T($"{size:N1} MiB", 14, muted, false, true), 6)), Row(I(IconName.Shield, accent, 17), M(T("签名已验证", 13, accent), 6))), 0, 4));
                    }
                    else if (!checkingUpdates && check is { Offer: null }) summary.Children.Add(Para(check.Message, muted));
                    if (readOnly) results.Children.Add(Para("数据目录不可写，设置仅对本次运行生效。", amber));
                    if (check != null && !checkingUpdates)
                    {
                        results.Children.Add(M(Sides(T("线路状态", 14, fg, true), T("上次检查  " + updateTime, 13, muted)), 0, 17, 0, 9));
                        foreach (var r in check.Results)
                        {
                            bool primary = r.Route.Name == check.Offer?.SourceName;
                            var ink = primary ? accent : r.State == RouteState.Error ? amber : muted;
                            var dot = new Ellipse { Width = 7, Height = 7, Fill = ink, VerticalAlignment = VerticalAlignment.Center };
                            var time = T($"{r.Milliseconds} ms", 13, muted, false, true);
                            time.Width = 93; time.TextAlignment = TextAlignment.Right;
                            var left = Row(dot, M(T(r.Route.Name, 14, primary ? accent : fg, primary), 11));
                            if (primary) left.Children.Add(M(T("首选", 13, accent), 10));
                            results.Children.Add(Rule());
                            results.Children.Add(M(Sides(left, Row(T(r.Message, 14, ink), time)), 3, 10, 3, 10));
                        }
                    }
                    results.Children.Add(M(Para("自动检查在启动后及每 6 小时运行一次。安装前会核对文件大小和 SHA-256。", muted), 0, 16));
                }
                custom.TextChanged += (_, _) => { hint.Foreground = muted; hint.Text = "填入 HTTPS 根地址，点击「保存并检查」后生效。"; Render(); };
                paintUpdates = Render;
                Choose(); Render();
                if (prefs.AutoUpdate && updateCheck == null && !restoredUpdate) _ = CheckForUpdatesAsync();
            }, 610);
        }
        finally
        {
            paintTransfer = paintUpdates = null;
            if (!startingUpdate) download?.Cancel();
            restoredUpdate = false;
            RefreshUpdateNav();
        }
    }

    void DownloadProgress(StackPanel summary)
    {
        var info = T("正在连接…", 14, muted);
        var fraction = T("", 15, accent, true, true);
        var bar = new ProgressBar { Height = 6, Foreground = accent, Background = soft, BorderThickness = new Thickness(0), Maximum = 1 };
        paintTransfer = () =>
        {
            if (transfer is not { } t) return;
            bar.Value = (double)t.Received / t.Total;
            fraction.Text = $"{bar.Value:P0}";
            info.Text = $"{t.Host}    ·    {t.Received / 1048576d:N1} / {t.Total / 1048576d:N1} MiB";
        };
        paintTransfer();
        summary.Children.Add(M(Sides(info, fraction), 0, 20, 0, 10));
        summary.Children.Add(bar);
        summary.Children.Add(M(Sides(T("关闭此面板会取消下载。", 13, muted), B("取消下载", () => download?.Cancel(), "plain", IconName.Close)), 0, 6));
    }
}
