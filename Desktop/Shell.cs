// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;

namespace SMT;

public partial class Main
{
    Brush nav = null!, active = null!, dim = null!, surface = null!, rim = null!;
    double WidthNow => ActualWidth > 0 ? ActualWidth : Width;
    double HeightNow => ActualHeight > 0 ? ActualHeight : Height;
    Brush selection = null!, selectInk = null!, rowPick = null!, rowOver = null!, rowPickOver = null!;
    bool shortWindow => HeightNow < 600;
    int sidePad => WidthNow < 850 ? 14 : compact ? 18 : 30;
    const int ModRowHeight = 48;
    static TElement M<TElement>(TElement e, double l = 0, double t = 0, double r = 0, double b = 0) where TElement : FrameworkElement
    { e.Margin = new Thickness(l, t, r, b); return e; }
    static StackPanel Col(params UIElement[] elements)
    {
        var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var child in elements) p.Children.Add(child);
        return p;
    }
    static FrameworkElement I(IconName name, Brush ink, double size = 18)
    { var icon = Symbol(name, ink); icon.Width = icon.Height = size; return icon; }
    Border Rule() => new() { Height = 1, Background = line };
    Border Divider() => new() { Width = 1, Height = 16, Background = line, VerticalAlignment = VerticalAlignment.Center };
    Button Nav(string label, IconName icon, Action click, bool selected = false, string suffix = "")
    {
        var color = selected ? selectInk : muted;
        var b = B("", click, "plain", tip: label);
        var name = T(label, 15, color, selected);
        var pic = I(icon, color, 20);
        b.Content = compact ? pic : Sides(Row(pic, M(name, 12)), T(suffix, 14, color, true, true));
        b.HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        b.Height = shortWindow ? 36 : 44; b.Background = selected ? selection : Clear;
        b.Padding = new Thickness(compact ? 0 : 14, 0, compact ? 0 : 12, 0);
        b.Margin = new Thickness(0, 0, 0, shortWindow ? 2 : 5);
        return b;
    }
    Border Sidebar()
    {
        var box = new DockPanel { Width = compact ? 72 : 202 };
        var logo = BrandMark(compact ? 36 : 44);
        var letters = T("SMT", 26, fg, true); letters.FontFamily = new FontFamily("Segoe UI Black, Segoe UI");
        var brand = Row(logo);
        if (!compact) brand.Children.Add(M(Col(letters, M(T("群星联机工具箱", 13, muted), 0, -2)), 11));
        var title = B("", About, "plain", tip: "Stellaris Multiplayer Toolkit");
        title.Tag = "Brand"; title.Content = brand; title.Height = shortWindow ? 53 : compact ? 70 : 95; title.Margin = new Thickness(0); title.Padding = new Thickness(0);
        DockTo(box, title, Dock.Top);
        var profileIcon = Box(I(IconName.Players, accent, 18), active, 9, 19);
        var profile = B("", EditName, "plain", tip: "修改报告昵称");
        profile.Height = shortWindow ? 44 : 60; profile.Margin = new Thickness(0); profile.Padding = new Thickness(0);
        var nick = T(Nick, 14, fg, true); nick.MaxWidth = 90;
        profile.Content = compact ? profileIcon : Row(profileIcon, M(Col(nick, T("报告昵称", 13, muted)), 10, 0, 14), I(IconName.Edit, dim, 15));
        updateSlot = new Border();
        RefreshUpdateNav();
        var bottom = Col(updateSlot, Nav("外观与设置", IconName.Settings, Settings));
        if (!compact) bottom.Children.Add(Nav("关于工具箱", IconName.Info, About));
        bottom.Children.Add(M(Rule(), 3, 8, 3, 7));
        bottom.Children.Add(profile);
        DockTo(box, M(bottom, compact ? 10 : 14, 0, compact ? 10 : 14, shortWindow ? 6 : 14), Dock.Bottom);
        var pages = Col(Nav("本机校验", IconName.Finger, () => Switch(false), !multi),
                      Nav("多人对比", IconName.Players, () => Switch(true), multi, roster.Items.Count > 0 ? roster.Items.Count.ToString() : ""),
                      Nav("校验历史", IconName.History, async () => await ShowHistory()), M(Rule(), 9, shortWindow ? 5 : 13, 9, shortWindow ? 8 : 18),
                      Nav("联机昵称", IconName.Card, GameName),
                      Nav("创意工坊更新", IconName.Globe, () => { if (local != null && !busy) Online(); else Tell("请先完成本机校验。"); }));
        // Dock order is not the reading order: reach navigation before settings.
        KeyboardNavigation.SetTabNavigation(box, KeyboardNavigationMode.Local);
        KeyboardNavigation.SetTabIndex(title, 0);
        KeyboardNavigation.SetTabNavigation(pages, KeyboardNavigationMode.Local);
        KeyboardNavigation.SetTabIndex(pages, 1);
        KeyboardNavigation.SetTabNavigation(bottom, KeyboardNavigationMode.Local);
        KeyboardNavigation.SetTabIndex(bottom, 2);
        pages.VerticalAlignment = VerticalAlignment.Top;
        box.Children.Add(M(pages, compact ? 10 : 14, compact ? 8 : 19, compact ? 10 : 14));
        var side = Box(box, nav); side.BorderBrush = line; side.BorderThickness = new Thickness(0, 0, 1, 0); return side;
    }
    void Switch(bool party)
    {
        if (multi == party) return;
        if (!party && inExample) EndExample();
        multi = party; query = "";
        if (multi) Tell("拖入报告或按 Ctrl+V 粘贴");
        else Tell(local == null || busy ? message : environmentNote != "" ? environmentNote : local.Data.Source);
        Draw(true);
    }
    void Reports()
    {
        if (busy || local == null) return;
        Dialog("分享详细报告", (w, p) =>
        {
            p.Children.Add(Para("报告包含昵称、播放集、Mod 版本和安装批次。生成指纹后，还会附上各项的生效文件数量与摘要。", muted));
            if (local.Data.Mods.Length >= 50)
                p.Children.Add(Para("这份报告较长，群聊可能截断。建议导出 .smt 文件，队友可直接拖入「多人对比」。", accent));
            p.Children.Add(Para($"{Nick}    ·    {local.Data.Playset}    ·    {local.Data.Mods.Length} 个 Mod"));
            p.Children.Add(Row(B("复制报告", () => { w.Close(); Share(false); }, "primary", IconName.Copy),
                B("导出 .smt", () => { w.Close(); Share(true); }, "", IconName.Download), B("取消", w.Close, "plain")));
        }, 505);
    }
    DockPanel Heading()
    {
        var heading = T(multi ? "多人对比" : "本机校验", compact ? 21 : 24, fg, true);
        var left = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        DockTo(left, heading, Dock.Left);
        if (!multi && local != null)
        {
            var select = B("", async () =>
            {
                if (busy) return;
                if (export != "") { export = ""; source = ""; await Refresh(); } else PickPlayset();
            }, "plain", tip: export != "" ? "返回当前播放集" : $"{local.Data.Playset}   ·   选择播放集 JSON");
            var name = T(export != "" ? "返回当前播放集" : local.Data.Playset, 14, muted);
            var inner = new DockPanel();
            DockTo(inner, M(I(IconName.Layers, muted, 16), 0, 0, 8), Dock.Left);
            DockTo(inner, M(I(IconName.Down, dim, 13), 8), Dock.Right);
            inner.Children.Add(name); select.Content = inner; select.Padding = new Thickness(6, 0, 6, 0);
            select.HorizontalAlignment = HorizontalAlignment.Left;
            DockTo(left, M(Divider(), 18, 0, 10), Dock.Left);
            select.IsEnabled = !busy; left.Children.Add(select);
        }
        if (multi) left.Children.Add(M(T(inExample ? "四人示例" : $"{roster.Items.Count} 位玩家", 14, muted), 15));
        var right = Row();
        right.Children.Add(B("", () => { prefs.Theme = day ? "夜间" : "日间"; SavePrefs(); Theme(); Draw(); }, "plain",
            day ? IconName.Moon : IconName.Sun, day ? "切换至夜间" : "切换至日间"));
        right.Children.Add(M(Divider(), 0, 0, 13));
        if (multi)
        {
            if (inExample) right.Children.Add(B("退出示例", EndExample, "", IconName.Close));
            else
            {
                if (roster.Items.Count > 0) right.Children.Add(B("清空", () => { roster.Clear(); lastLocalName = ""; Draw(true); }, "plain"));
                if (local != null && !busy) right.Children.Add(B("加入本机", () => { if (EnsureName()) Join(local!.Data); }, "", IconName.Plus));
                right.Children.Add(B("导入文件", PickFiles, "", IconName.Upload));
                right.Children.Add(B("粘贴报告", async () => await PasteAny(), "primary", IconName.Paste, "粘贴队友报告   Ctrl+V"));
            }
        }
        else
        {
            if (!busy && local != null) right.Children.Add(B("分享报告", Reports, "", IconName.Upload));
            if (!busy) right.Children.Add(B("重新校验", async () => await Refresh(), "", IconName.Refresh));
            else if (cancellation != null) right.Children.Add(B("取消扫描", () => cancellation?.Cancel(), "", IconName.Close));
        }
        var header = Sides(left, right); header.Height = shortWindow ? 52 : compact ? 61 : 79;
        return M(header, sidePad, 0, sidePad - 6);
    }
    Button? foldButton;
    TextBlock? busyDetail;
    Border Plate()
    {
        bool folded = prefs.FoldFingerprint;
        var toggle = B("", () =>
        {
            bool focus = foldButton?.IsKeyboardFocused == true;
            prefs.FoldFingerprint = !folded; SavePrefs(); Draw();
            if (focus) foldButton?.Focus();
        }, "plain", folded ? IconName.Down : IconName.Up, folded ? "展开环境指纹" : "收起指纹区，查看更多 Mod");
        foldButton = toggle;
        toggle.Width = 32; toggle.Padding = new Thickness(0); toggle.Margin = new Thickness(0);
        Button CopyKey() => B("复制指纹", () => { if (CanUse) Copy(Token); }, "primary", IconName.Copy, "复制完整指纹和版本信息");
        Button CheckKey() => B("核对指纹", () => VerifyPrint(), "", IconName.Paste, "粘贴队友的指纹");
        if (CanUse && folded)
        {
            var key = Row(I(IconName.Finger, accent, 21), M(T(GroupKey(environment!.Key), compact ? 19 : 23, fg, true, true), 11));
            Click(key, PrintDetails); key.ToolTip = "查看完整指纹和计算范围";
            var strip = Box(Sides(key, Row(CopyKey(), CheckKey(), toggle)), surface, 0, 10, true);
            strip.Padding = new Thickness(17, 9, 10, 9); strip.BorderBrush = rim;
            return M(strip, sidePad, 0, sidePad, compact ? 5 : 8);
        }
        var grid = new Grid();
        var height = compact ? 166 : 202;
        var illustration = new ImageBrush(Asset(day ? "day" : "night"))
        {
            Stretch = Stretch.Uniform,
            AlignmentX = AlignmentX.Right,
            AlignmentY = AlignmentY.Center
        };
        grid.Children.Add(new Border { CornerRadius = new CornerRadius(13), Background = illustration });
        var p = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(compact ? 21 : 29, 0, 0, 0)
        };
        var title = Row(I(IconName.Finger, accent, 21), M(T("环境指纹", 16, fg, true), 9));
        if (CanUse)
        {
            var info = B("", PrintDetails, "plain", IconName.Info, "查看完整指纹和计算范围");
            info.Height = 25; info.Padding = new Thickness(5, 0, 5, 0); title.Children.Add(info);
        }
        p.Children.Add(title);
        if (CanUse)
        {
            var data = local!.Data;
            var digits = Row();
            foreach (var group in GroupKey(environment!.Key).Split('-'))
            {
                if (digits.Children.Count > 0) digits.Children.Add(M(new Border { Background = day ? ColorOf("79A7BB") : ColorOf("54849A"), Width = compact ? 10 : 14, Height = 3 }, 6, 0, 6));
                digits.Children.Add(T(group, compact ? 32 : 39, fg, true, true));
            }
            Click(digits, PrintDetails); digits.ToolTip = "展开完整指纹";
            p.Children.Add(M(digits, 0, compact ? 3 : 6, 0, 1));
            p.Children.Add(T($"Steam Build {data.Build}     ·     {data.Mods.Length} 个 Mod     ·     用时 {seconds:0.00} 秒", 14, day ? muted : ColorOf("B0C8DC")));
            p.Children.Add(M(Row(CopyKey(), CheckKey()), 0, compact ? 10 : 17));
            toggle.HorizontalAlignment = HorizontalAlignment.Right;
            toggle.VerticalAlignment = VerticalAlignment.Top;
            grid.Children.Add(M(toggle, 0, 6, 8));
        }
        else
        {
            var label = busy ? "正在校验…" : local == null ? "未读取本机环境" : "暂时无法生成指纹";
            p.Children.Add(M(T(label, compact ? 21 : 25, fg, true), 0, 6));
            var detail = Para(busy ? message : local == null ? message : Val(environmentNote, "请重新校验"), busy ? muted : amber);
            detail.MaxWidth = compact ? 405 : 502; detail.MaxHeight = compact ? 42 : 62; detail.ToolTip = detail.Text; detail.TextTrimming = TextTrimming.CharacterEllipsis;
            if (busy) busyDetail = detail;
            detail.HorizontalAlignment = HorizontalAlignment.Left; p.Children.Add(detail);
            if (busy) p.Children.Add(M(new ProgressBar { Height = 3, Width = 265, HorizontalAlignment = HorizontalAlignment.Left, IsIndeterminate = true, Foreground = accent, Background = line, BorderThickness = new Thickness(0) }, 0, 6));
            else if (local == null) p.Children.Add(Row(B("定位游戏库", Settings, "primary", IconName.Folder), B("选择播放集", PickPlayset)));
        }
        grid.Children.Add(p);
        var hero = Box(grid, surface, 0, 14, true); hero.BorderBrush = rim; hero.Height = height;
        return M(hero, sidePad, 0, sidePad, compact ? 6 : 12);
    }
    Snapshot[] compared = [];
    void Draw(bool reset = false)
    {
        var offset = reset ? 0 : body.VerticalOffset;
        var editing = !reset && searchField?.IsKeyboardFocused == true ? searchField : null;
        var logicalRow = !reset && !multi && content.IsKeyboardFocusWithin
            ? content.Realized.FirstOrDefault(h => h.IsKeyboardFocusWithin) : null;
        var keepId = logicalRow == null ? null : (content.ItemContainerGenerator.ItemFromContainer(logicalRow) as Line)?.Id;
        searchField = null; resultCount = null; busyDetail = null; allCheck = null;
        // A theme or layout change does not require comparing the same reports.
        if (multi && !compared.SequenceEqual(roster.Items, ReferenceEqualityComparer.Instance))
        {
            issues = Comparison.Run(roster.Items);
            compared = roster.Items.ToArray();
        }
        shell.Children.Clear();
        DockTo(shell, Sidebar(), Dock.Left);
        DockTo(shell, Heading(), Dock.Top);
        status = T(message == "校验完成" && local != null ? local.Data.Source : message, 13, muted);
        status.ToolTip = status.Text;
        var foot = Box(Sides(status, T((readOnly ? "只读    ·    " : "") + (local == null ? "" : $"{local.Data.Time.LocalDateTime:HH:mm:ss}    ·    ") + (portable ? "便携版" : "安装版"), 13, muted)));
        foot.Height = compact ? 30 : 40; foot.Padding = new Thickness(sidePad, 0, sidePad, 0);
        DockTo(shell, foot, Dock.Bottom);
        if (!multi) DockTo(shell, Plate(), Dock.Top);
        else DockTo(shell, Party(), Dock.Top);
        if (!multi && local != null || multi && roster.Items.Count >= 2) DockTo(shell, Toolbar(), Dock.Top);
        if (!multi && local != null) DockTo(shell, M(TableHead(), sidePad, 0, sidePad), Dock.Top);
        content.Margin = new Thickness(sidePad, 0, sidePad - SystemParameters.VerticalScrollBarWidth, 0);
        shell.Children.Add(content);
        layoutVersion++;
        RenderBody();
        body.ScrollToVerticalOffset(offset);
        if (editing != null && searchField is { } next)
        {
            next.Focus();
            next.Select(editing.SelectionStart, editing.SelectionLength);
        }
        else if (keepId != null) FocusRow(rows.FindIndex(r => r.Id == keepId));
    }
}
