// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace Concord;

public partial class Main
{
    List<Issue> issues = [];
    string Summary()
    {
        if (roster.Items.Count < 2) return "加入至少两份校验结果";
        if (issues.Count > 0) return $"{issues.Count} 项差异或待核实";
        if (roster.Items.Any(s => s.Warning != "" || s.Build == "" || !s.OrderKnown || !s.CompleteList ||
            s.Mods.Any(m => m.Batch == "" || m.Warning != ""))) return "可比字段一致，部分证据缺失";
        return roster.Items.All(p => p.Mods.All(m => m.Hash != "")) ? "已检查项目一致" : "快查项目一致，未比较文件内容";
    }
    Border Hero()
    {
        var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var s = local?.Data;
        var actions = Row();
        if (multi)
        {
            issues = Comparison.Run(roster.Items);
            var count = roster.Items.Count;
            int flagged = issues.SelectMany(x => x.Actions).Select(a => a.Player).Distinct().Count();
            p.Children.Add(T($"{count} 份校验结果" + (flagged > 0 ? $"     ·     {flagged} 人有处理建议" : ""), 14, issues.Count > 0 ? amber : accent, true));
            var headline = T(Summary(), compact ? 22 : 28, fg, true);
            if (prefs.Blessings && count > 1 && issues.Count == 0 && roster.Items.All(p => p.Warning == "" && p.Build != "" && p.Mods.Length > 0 && p.Mods.All(m => m.Hash != "" && m.Warning == "")))
                headline.ToolTip = "愿帝皇赐福这支舰队，也赐福最后一个点「准备」的人。";
            headline.Margin = new Thickness(0, 4, 0, 6); p.Children.Add(headline);
            var players = Row();
            foreach (var rec in roster.Items)
            {
                var b = B(rec.Player + "   ×", () => { roster.Remove(rec); Draw(true); }, "", IconName.None, $"移除 {rec.Player}  ·  {rec.Time.LocalDateTime:g}  ·  {rec.Playset}");
                b.Height = 32; players.Children.Add(b);
            }
            if (count == 0) players.Children.Add(T("粘贴校验数据或拖入文件，也可从历史记录选择。", 14, muted));
            var scroll = new ScrollViewer
            {
                Content = players,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Height = 51,
                HorizontalAlignment = HorizontalAlignment.Left,
                MaxWidth = Math.Max(430, ActualWidth * .73)
            };
            p.Children.Add(scroll);
            actions.Children.Add(B("粘贴数据", async () => await Paste(), "primary", IconName.Paste, "粘贴数据  Ctrl+V"));
            actions.Children.Add(B("导入文件", PickFiles, "", IconName.Upload));
            if (s != null) actions.Children.Add(B("加入本机", () => { if (EnsureName()) Join(local!.Data); }, "", IconName.Plus));
            if (count > 0) actions.Children.Add(B("清空对比", () => { roster.Clear(); Draw(true); }, "plain"));
        }
        else
        {
            string warning = s == null ? "" : Warnings(s);
            var checkInfo = T(busy ? "正在检查本机环境…" : s == null ? "未获取本机环境" : warning != "" ? warning : "✓   本机检查完成    ·    未发现本机异常", 14, warning != "" ? amber : accent, true);
            checkInfo.TextWrapping = TextWrapping.Wrap;
            checkInfo.MaxWidth = Math.Max(440, ActualWidth * .61);
            checkInfo.HorizontalAlignment = HorizontalAlignment.Left;
            p.Children.Add(checkInfo);
            var title = T(s == null ? "群星同调院" : s.Playset, compact ? 26 : 34, fg, true);
            title.MaxWidth = Math.Max(425, ActualWidth * .57); title.HorizontalAlignment = HorizontalAlignment.Left;
            title.TextWrapping = TextWrapping.Wrap;
            title.MaxHeight = compact ? 84 : 102;
            title.ToolTip = title.Text; title.Margin = new Thickness(0, 5, 0, 4); p.Children.Add(title);
            var nick = B(prefs.Player == "" ? "设置昵称" : Nick, EditName, "link", IconName.Edit); nick.Height = 32; nick.ToolTip = Nick;
            nick.Padding = new Thickness(0); nick.MaxWidth = 144;
            p.Children.Add(Row(nick, T(s == null ? "  Steam   ·   Stellaris" : $"   |   Build {Val(s.Build, "未知")}   |   {s.Mods.Length} 个 Mod   |   {s.Source}", 14, muted)));
            actions.Margin = new Thickness(0, compact ? 9 : 17, 0, 0);
            if (!busy && s != null)
            {
                actions.Children.Add(B("复制校验数据", () => Share(false), "primary", IconName.Copy));
                actions.Children.Add(B("导出文件", () => Share(true), "", IconName.Download));
            }
            if (!busy) actions.Children.Add(B("重新校验", async () => await Refresh(), "", IconName.Refresh));
            if (s != null && !busy) actions.Children.Add(B(chosen.Count == 0 ? "深度校验" : $"深度校验 ({chosen.Count})", DeepOptions, "link", IconName.Scan));
        }
        if (busy && cancellation != null) actions.Children.Add(B("取消扫描", () => cancellation?.Cancel()));
        p.Children.Add(actions);
        var img = new ImageBrush(Asset(day ? "day" : "night")) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Right };
        var result = Box(p, img); result.MinHeight = compact ? 185 : 220; result.Padding = new Thickness(compact ? 18 : 36, 0, 12, 0);
        return result;
    }

    DockPanel Toolbar()
    {
        var left = Row(); var right = Row();
        if (multi)
        {
            foreach ((string text, int i) in new[] { ("按问题查看", 0), ("按玩家查看", 1), ("完整列表", 2) })
                left.Children.Add(Tab(text, i == view, () => { view = i; selected = ""; query = ""; Draw(true); }));
            if (view != 2)
            {
                right.Children.Add(B("复制结论", () => Copy(Report()), "link", IconName.Copy));
                right.Children.Add(B("导出报告", () => SaveText(Report(), "群星同调报告.txt"), "plain", IconName.Download));
            }
        }
        else
        {
            left.Children.Add(Tab("全部 Mod   " + (local?.Data.Mods.Length ?? 0), true, () => { query = ""; Draw(true); }));
            left.Children.Add(B("近期变化", Recent, "plain", IconName.History));
            if (chosen.Count > 0) left.Children.Add(B("清除勾选", () => { chosen.Clear(); Draw(); }, "plain"));
        }
        if (!multi || view == 2)
        {
            var search = Input(query); search.Width = compact ? 160 : 235; search.ToolTip = "搜索名称或创意工坊 ID";
            search.TextChanged += (_, _) => { query = search.Text.Trim(); RenderBody(); body.ScrollToTop(); };
            right.Children.Add(T("搜索 Mod    ", 13, muted)); right.Children.Add(search);
        }
        var toolbar = Sides(left, right); toolbar.Height = compact ? 49 : 59; return toolbar;
    }

    void RenderBody()
    {
        content.Children.Clear();
        if (multi) ComparePage();
        else LocalPage();
    }
    Grid Cells(double[] widths, UIElement[] items, double h = 43, Brush? fill = null)
    {
        var g = new Grid { MinHeight = h, Background = fill ?? Clear };
        foreach (double w in widths) g.ColumnDefinitions.Add(new() { Width = new GridLength(Math.Abs(w), w < 0 ? GridUnitType.Pixel : GridUnitType.Star) });
        for (int i = 0; i < items.Length; i++)
        {
            var e = items[i]; if (e is FrameworkElement fe) fe.Margin = new Thickness(10, 0, 6, 0);
            if (e is TextBlock field)
            {
                field.ToolTip ??= field.Text;
                if (field.Text.Length > 6)
                {
                    field.TextTrimming = TextTrimming.None;
                    field.TextWrapping = TextWrapping.Wrap;
                    field.Padding = new Thickness(0, 6, 0, 6);
                }
            }
            Grid.SetColumn(e, i); g.Children.Add(e);
        }
        return g;
    }
    static void Click(FrameworkElement e, Action a)
    {
        e.Cursor = Cursors.Hand; e.MouseLeftButtonUp += (_, _) => a();
    }
    void AddLine(StackPanel stack, UIElement item)
    {
        var box = Box(item); box.BorderBrush = line; box.BorderThickness = new Thickness(0, 0, 0, 1); stack.Children.Add(box);
    }
    void LocalPage()
    {
        if (local == null)
        {
            content.Children.Add(Para(busy ? "正在读取启动器和 Steam 的安装记录…" : message, amber));
            if (!busy) content.Children.Add(Row(B("定位 Steam 游戏库", Settings), B("选择播放集 JSON", PickPlayset)));
            return;
        }
        var data = local.Data;
        var info = Row(T(Coverage(data) + "    ·    " + data.Time.LocalDateTime.ToString("HH:mm:ss"), 13, muted));
        if (export != "") info.Children.Add(B("返回当前播放集", async () => { export = ""; source = ""; await Refresh(); }, "link"));
        else info.Children.Add(B("指定播放集", PickPlayset, "link"));
        content.Children.Add(Sides(info, B("查询创意工坊更新", Online, "plain", IconName.Globe, "可选联网检查，仅供参考")));
        var rows = new StackPanel();
        double[] widths = [-55, -77, 3, 1.15, -174, 1.65, -36];
        var header = new List<UIElement> { T("选取", 13, muted) };
        string[] labels = ["顺序", "Mod 名称", "版本", "更新时间", "本机状态"];
        for (int i = 0; i < labels.Length; i++)
        {
            int idx = i;
            var t = T(labels[i] + (idx == sortIndex ? (descending ? " ↓" : " ↑") : ""), 13, muted);
            Click(t, () => { descending = idx == sortIndex && !descending; sortIndex = idx; RenderBody(); });
            header.Add(t);
        }
        rows.Children.Add(Cells(widths, header.ToArray(), 38, soft));
        var all = data.Mods.Select((m, i) => (m, i)).Where(r => Match(r.m));
        var sorted = sortIndex switch
        {
            1 => all.OrderBy(r => r.m.Name),
            2 => all.OrderBy(r => r.m.Version),
            3 => all.OrderBy(r => r.m.Updated),
            4 => all.OrderBy(r => r.m.Warning),
            _ => all.OrderBy(r => r.i)
        };
        foreach (var (m, i) in descending ? sorted.Reverse() : sorted)
        {
            var check = new CheckBox { IsChecked = chosen.Contains(m.Id), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ToolTip = "勾选后可单独校验文件" };
            check.Click += (_, e) => { e.Handled = true; if (!chosen.Add(m.Id)) chosen.Remove(m.Id); Draw(); };
            var state = m.Warning != "" ? m.Warning : m.Hash != "" ? "✓  已计算指纹" : m.Local ? "本地 Mod" : "✓  正常";
            var title = T(m.Name, 15); title.ToolTip = m.Name + " · " + m.Id;
            var statusText = T(state, 14, m.Warning == "" ? accent : amber); statusText.ToolTip = state;
            var row = Cells(widths, [check,T((i+1).ToString("D2"),14,muted,false,true),title,T(Val(m.Version),14,muted),
                T(Date(m.Updated),14,muted,false,true),statusText,T("›",20,muted)], 45, m.Warning != "" ? warm : panel);
            Click(row, () => Details(m));
            AddLine(rows, row);
        }
        if (rows.Children.Count == 1) rows.Children.Add(Para("没有匹配的 Mod。"));
        content.Children.Add(Box(rows, panel, 0, 9, true));
    }
    bool Match(Mod m) => query == "" || m.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || m.Id.Contains(query);
    static string AdviceText(Issue x) => string.Join("  ·  ", x.Actions.GroupBy(a => a.Action).Select(g => string.Join("、", g.Select(a => a.Player)) + "　" + g.Key));
    string Report(string? person = null)
    {
        var text = new StringBuilder("群星同调院  ·  " + Summary() + "\n");
        foreach (var s in roster.Items.Where(p => person == null || p.Player == person))
        {
            text.AppendLine($"{s.Player}　{s.Playset}　Build {s.Build}　{s.Time.LocalDateTime:g}　{Coverage(s)}　{Warnings(s)}");
        }
        foreach (var x in issues)
        {
            var mine = x.Actions.Where(a => person == null || a.Player == person).ToArray();
            if (person != null && mine.Length == 0 && x.Actions.Length > 0) continue;
            text.AppendLine($"\n{x.Name}  ·  {x.Reason}  {x.Detail}");
            if (person == null && Exchange.SteamId(x.Id))
                foreach (var s in roster.Items)
                {
                    var m = s.Mods.FirstOrDefault(v => v.Id == x.Id);
                    text.AppendLine(s.Player + "　" + (m == null ? (s.CompleteList ? "未启用" : "未知") : $"{Val(m.Version)}　{Date(m.Updated)}　{Val(m.Batch, "批次未知")}　{m.Warning}"));
                }
            foreach (var a in mine) text.AppendLine($"{a.Player}　{a.Action}");
            if (Exchange.SteamId(x.Id)) text.AppendLine(Workshop(x.Id));
        }
        text.AppendLine("\n最终请在游戏内核对校验码。"); return text.ToString();
    }
    void ComparePage()
    {
        var party = roster.Items;
        if (party.Count == 0) { content.Children.Add(Para("可直接按 Ctrl+V 粘贴校验数据，或将朋友发来的校验文件拖进窗口。", muted)); return; }
        var chips = new WrapPanel();
        foreach (var s in party)
        {
            var t = T($"{s.Player}  ·  {s.Time.LocalDateTime:MM-dd HH:mm}  ·  {s.Mods.Length} 项    ", 13, muted);
            t.ToolTip = $"{s.Playset}   Build {s.Build}\n{s.Source}\n{Coverage(s)}"; t.Margin = new Thickness(2, 0, 10, 10);
            chips.Children.Add(t);
        }
        content.Children.Add(chips);
        foreach (var s in party.Where(s => s.Warning != "" || !s.OrderKnown || s.Build == ""))
            content.Children.Add(Para($"{s.Player}　{Val(s.Warning, "存在缺失的采集信息")}", amber));
        if (party.Count < 2) { content.Children.Add(Para("再加入一份结果即可比较。", muted)); return; }
        if (view == 1)
        {
            foreach (var s in party)
            {
                var stack = new StackPanel(); stack.Children.Add(Sides(T(s.Player + "    ·    " + s.Playset, 17, fg, true), B("复制处理清单", () => Copy(Report(s.Player)), "link", IconName.Copy)));
                stack.Children.Add(Para($"Build {Val(s.Build, "未知")}   ·   {Coverage(s)}", muted));
                int n = 0;
                foreach (var x in issues)
                    foreach (var a in x.Actions.Where(a => a.Player == s.Player))
                    {
                        stack.Children.Add(Para(x.Name + "　" + a.Action, amber)); n++;
                    }
                if (n == 0) stack.Children.Add(Para("当前没有针对该玩家的处理建议。", accent));
                if (issues.Any(x => x.Actions.Length == 0)) stack.Children.Add(Para("另有未归属差异，请在「按问题查看」中核对。", muted));
                var card = Box(stack, panel, 14, 8, true); card.Margin = new Thickness(0, 0, 0, 10); content.Children.Add(card);
            }
            return;
        }
        IEnumerable<Issue> display = issues;
        if (view == 2) display = party.SelectMany(p => p.Mods).DistinctBy(m => m.Id).Where(Match).OrderBy(m => m.Name)
            .Select(m => issues.FirstOrDefault(x => x.Id == m.Id) ?? new Issue(m.Id, m.Name, "查看记录", []));
        var items = display.ToList();
        if (items.Count == 0) { content.Children.Add(Para(view == 2 ? "没有匹配的 Mod。" : Summary() + "。最终请在游戏内核对校验码。", accent)); return; }
        if (selected != "-" && (selected == "" || items.All(x => x.Id != selected))) selected = items[0].Id;
        foreach (var x in items)
        {
            bool open = selected == x.Id;
            var stack = new StackPanel();
            var heading = Cells([-36, 2.1, 1.6, -135], [T(open ? "∨" : "›", 19, muted), T(x.Name, 16, fg, true), T(x.Reason, 14, x.Reason == "查看记录" ? muted : amber), T(Exchange.SteamId(x.Id) ? x.Id : "", 13, muted, false, true)], 47, panel);
            heading.ToolTip = x.Name + "　" + x.Reason; Click(heading, () => { selected = open ? "-" : x.Id; RenderBody(); });
            stack.Children.Add(heading);
            if (open)
            {
                if (!x.Id.StartsWith('@'))
                {
                    double[] w = [1.4, 1.1, -177, -211, 1];
                    stack.Children.Add(Cells(w, new[] { "玩家", "版本", "更新时间", "安装批次 (Manifest)", "顺序 / 状态" }.Select(h => T(h, 13, muted)).ToArray(), 35, soft));
                    var groups = party.Select(p => p.Mods.FirstOrDefault(m => m.Id == x.Id)?.Batch ?? "").Where(v => v != "").GroupBy(v => v).ToArray();
                    if (groups.Length > 1)
                    {
                        var label = T($"{groups.Length} 个安装批次   ·   按批次排列   ·   点击玩家行查看完整证据", 13, muted);
                        label.Margin = new Thickness(10, 5, 10, 5); stack.Children.Add(label);
                    }
                    foreach (var p in party.OrderBy(p => p.Mods.FirstOrDefault(m => m.Id == x.Id)?.Batch))
                    {
                        var m = p.Mods.FirstOrDefault(m => m.Id == x.Id);
                        bool warn = x.Actions.Any(a => a.Player == p.Player);
                        var color = warn ? amber : fg;
                        var row = Cells(w, [T(p.Player,14,color,warn),T(m==null?"—":Val(m.Version),14,color),
                            T(m==null?"—":Date(m.Updated),14,color,false,true),T(Val(m?.Batch,"—"),14,warn?amber:muted,false,true),
                            T(m==null?(p.CompleteList?"未启用":"未知"):!p.OrderKnown?"顺序未知":"第 "+(Array.IndexOf(p.Mods,m)+1)+" 位",14,color)], 38, warn ? warm : panel);
                        if (m != null) { row.ToolTip = "查看版本、支持范围和文件指纹"; Click(row, () => Details(m)); }
                        AddLine(stack, row);
                    }
                }
                var text = string.Join("。", new[] { x.Detail, AdviceText(x) }.Where(z => z != ""));
                if (text != "") { var tips = Para(text, amber); tips.Margin = new Thickness(14, 10, 14, 6); stack.Children.Add(tips); }
                var tools = Row();
                if (Exchange.SteamId(x.Id)) tools.Children.Add(B("打开创意工坊", () => OpenWorkshop(x.Id), "link", IconName.External));
                if (text != "") tools.Children.Add(B("复制建议", () => Copy(x.Name + "　" + text + (Exchange.SteamId(x.Id) ? "\n" + Workshop(x.Id) : "")), "link", IconName.Copy));
                tools.HorizontalAlignment = HorizontalAlignment.Right; stack.Children.Add(tools);
            }
            var card = Box(stack, panel, 0, 8, true); card.Margin = new Thickness(0, 0, 0, 9); content.Children.Add(card);
        }
    }
    static string Workshop(string id) => "https://steamcommunity.com/sharedfiles/filedetails/?id=" + id;
    static void OpenWorkshop(string id)
    {
        if (Exchange.SteamId(id)) Process.Start(new ProcessStartInfo(Workshop(id)) { UseShellExecute = true });
    }
}
