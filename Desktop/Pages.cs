// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace SMT;

public partial class Main
{
    List<Issue> issues = [];
    string Summary()
    {
        if (roster.Items.Count < 2) return "加入至少两份校验结果";
        if (issues.Count == 0 && EnvironmentToken.Summarize(roster.Items).Match == false) return "环境指纹不一致";
        if (issues.Count > 0) return $"{issues.Count} 项差异或待核实";
        if (roster.Items.Any(s => s.Warning != "" || s.Build == "" || !s.OrderKnown || !s.CompleteList ||
            s.Mods.Any(m => m.Batch == "" || m.Warning != ""))) return "可比字段一致，部分证据缺失";
        if (EnvironmentToken.Summarize(roster.Items).Match == true) return "快查项目一致，环境指纹一致";
        return roster.Items.All(p => p.Mods.All(m => m.Hash != "")) ? "已检查项目一致" : "快查项目一致，未比较文件内容";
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
                if (field.Text.Length > 6 && h != ModRowHeight)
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
        e.Focusable = true; e.FocusVisualStyle = (Style)Application.Current.FindResource("KeyFocus");
        e.KeyDown += (_, ev) => { if (ev.Key is Key.Enter or Key.Space) { ev.Handled = true; a(); } };
    }
    void AddLine(StackPanel stack, UIElement item)
    {
        var box = Box(item); box.BorderBrush = line; box.BorderThickness = new Thickness(0, 0, 0, 1); stack.Children.Add(box);
    }
    bool Match(Mod m) => query == "" || m.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || m.Id.Contains(query);
    static string AdviceText(Issue x) => string.Join("  ·  ", x.Actions.GroupBy(a => a.Action).Select(g => string.Join("、", g.Select(a => a.Player)) + "　" + g.Key));
    static string EvidenceText(Issue issue) => string.Join("\n", issue.Evidence.Select(group =>
        $"{string.Join("、", group.Players)}    {group.Files.Count:N0} 个生效文件    摘要 {group.Files.Digest[..12]}"));

    static IEnumerable<Issue> SharedChecks(IEnumerable<Issue> all, string player) =>
        all.Where(x => x.Actions.Length == 0 && (x.Id == "@manifest" ||
            x.Evidence.Any(g => g.Players.Contains(player))));

    FrameworkElement FileEvidence(Issue issue)
    {
        var summary = new StackPanel();
        foreach (var group in issue.Evidence)
        {
            var count = T($"{group.Files.Count:N0} 个生效文件", 13, muted);
            var digest = T(group.Files.Digest[..12], 14, selectInk, true, true);
            digest.ToolTip = "生效文件摘要\n" + group.Files.Digest;
            var names = Para(string.Join("、", group.Players), fg);
            names.Margin = new Thickness(0, 3, 8, 3);
            summary.Children.Add(Sides(names, Row(count, M(T("摘要", 13, muted), 18), M(digest, 8))));
        }
        var box = Box(summary, rowOver, 0, 6);
        box.Padding = new Thickness(12, 6, 12, 6);
        return M(box, 10, 8, 10, 0);
    }

    string Report(string? person = null)
    {
        var text = new StringBuilder((inExample ? "SMT  ·  四人示例  ·  " : "SMT  ·  ") + Summary() + "\n");
        var fp = EnvironmentToken.Summarize(roster.Items);
        text.AppendLine(fp.Text);
        if (fp.Match == false && issues.Count == 0) text.AppendLine("请分别做深度校验，并核对游戏本体文件。");
        foreach (var s in roster.Items.Where(p => person == null || p.Player == person))
        {
            if (EnvironmentToken.KeyFor(s) is string key) text.AppendLine($"{s.Player}    {GroupKey(key)}");
            text.AppendLine($"{s.Player}　{s.Playset}　Build {s.Build}　{s.Time.LocalDateTime:g}　{Coverage(s)}　{Warnings(s)}");
        }
        var byPlayer = person == null ? roster.Items.Select(s => (s, mods: s.Mods.ToDictionary(m => m.Id))).ToArray() : [];
        foreach (var x in issues)
        {
            var mine = x.Actions.Where(a => person == null || a.Player == person).ToArray();
            if (person != null && mine.Length == 0 && x.Actions.Length > 0) continue;
            text.AppendLine($"\n{x.Name}  ·  {x.Reason}  {x.Detail}");
            if (x.Evidence.Length > 0) text.AppendLine(EvidenceText(x));
            if (person == null && Exchange.SteamId(x.Id))
                foreach (var (s, mods) in byPlayer)
                {
                    var m = mods.GetValueOrDefault(x.Id);
                    text.AppendLine(s.Player + "　" + (m == null ? (s.CompleteList ? "未启用" : "未知") : $"{Val(m.Version)}　{Date(m.Updated)}　{Val(m.Batch, "批次未知")}　{m.Warning}"));
                }
            foreach (var a in mine) text.AppendLine($"{a.Player}　{a.Action}");
            if (!inExample && Exchange.SteamId(x.Id)) text.AppendLine(Workshop(x.Id));
        }
        text.AppendLine("\n最终请在游戏内核对校验码。"); return text.ToString();
    }
    void ComparePage()
    {
        var party = roster.Items;
        if (party.Count == 0) return;
        foreach (var s in party.Where(s => s.Warning != "" || !s.OrderKnown || s.Build == ""))
            AddFixed(Para($"{s.Player}　{Val(s.Warning, "存在缺失的采集信息")}", amber));
        if (party.Count < 2) return;
        if (view == 1)
        {
            foreach (var s in party)
            {
                var title = T(s.Player + "    ·    " + s.Playset, 17, fg, true);
                title.ToolTip = title.Text;
                var header = Col(Sides(title, B("复制处理清单", () => Copy(Report(s.Player)), "link", IconName.Copy)),
                    Para($"Build {Val(s.Build, "未知")}   ·   {Coverage(s)}", muted));
                var top = Box(header, panel, outline: true);
                top.CornerRadius = new CornerRadius(8, 8, 0, 0);
                top.Padding = new Thickness(14, 12, 14, 0);
                top.BorderThickness = new Thickness(1, 1, 1, 0);
                AddFixed(top);
                int start = rows.Count;
                void AddAdvice(string text, Brush ink)
                {
                    rows.Add(new("", host =>
                    {
                        var line = Box(Para(text, ink), panel, outline: true);
                        line.Padding = new Thickness(14, 0, 14, 0);
                        line.BorderThickness = new Thickness(1, 0, 1, 0);
                        host.Tag = null;
                        host.Child = line;
                    }));
                }
                foreach (var x in issues)
                    foreach (var a in x.Actions.Where(a => a.Player == s.Player))
                        AddAdvice(x.Name + "　" + a.Action, amber);
                foreach (var x in SharedChecks(issues, s.Player))
                    AddAdvice($"{x.Name}　{x.Reason}。{x.Detail}", amber);
                if (rows.Count == start && issues.Count == 0 && EnvironmentToken.Summarize(party).Match == false)
                    AddAdvice("请做深度校验并核对游戏本体文件。", amber);
                else if (rows.Count == start) AddAdvice("当前没有针对该玩家的处理建议。", accent);
                if (issues.Any(x => x.Actions.Length == 0)) AddAdvice("另有差异，请在「按问题查看」中核对。", muted);
                var foot = Box(new Border { Height = 12 }, panel, outline: true);
                foot.CornerRadius = new CornerRadius(0, 0, 8, 8);
                foot.BorderThickness = new Thickness(1, 0, 1, 1);
                AddFixed(M(foot, 0, 0, 0, 10));
            }
            return;
        }
        IEnumerable<Issue> display = issues;
        if (view == 2)
        {
            var byId = issues.ToDictionary(x => x.Id);
            display = party.SelectMany(p => p.Mods).DistinctBy(m => m.Id).Where(Match).OrderBy(m => m.Name)
                .Select(m => byId.TryGetValue(m.Id, out var issue) ? issue : new Issue(m.Id, m.Name, "查看记录", []));
        }
        var items = display.ToList();
        if (view == 0 && EnvironmentToken.Summarize(party).Match == false && issues.Count == 0)
        {
            AddFixed(Para("环境指纹不同，报告里的 Mod 信息未发现差异。请分别做深度校验，并核对游戏本体文件。", amber));
            return;
        }
        if (items.Count == 0) { AddFixed(Para(view == 2 ? "没有匹配的 Mod。" : Summary() + "。最终请在游戏内核对校验码。", accent)); return; }
        if (selected != "-" && (selected == "" || items.All(x => x.Id != selected))) selected = items[0].Id;
        foreach (var x in items)
            rows.Add(new(x.Id, host => BindIssue(host, x)));
    }

    void BindIssue(Border host, Issue x)
    {
        var party = roster.Items;
        bool open = selected == x.Id;
        var stack = new StackPanel();
        var arrow = I(IconName.Down, muted, 16);
        if (!open) arrow.LayoutTransform = new RotateTransform(-90);
        var heading = Cells([-36, 2.1, 1.6, -135], [arrow, T(x.Name, 16, fg, true), T(x.Reason, 14, x.Reason == "查看记录" ? muted : amber), T(Exchange.SteamId(x.Id) ? x.Id : "", 13, muted, false, true)], 49, Clear);
        heading.MouseEnter += (_, _) => heading.Background = rowOver;
        heading.MouseLeave += (_, _) => heading.Background = Clear;
        heading.ToolTip = x.Name + "　" + x.Reason; Click(heading, () => ActivateIssue(x.Id, keyboardNavigation && heading.IsKeyboardFocused));
        stack.Children.Add(heading);
        if (open)
        {
            if (!x.Id.StartsWith('@'))
            {
                double[] w = [1.4, 1.05, -161, -199, 1.08];
                stack.Children.Add(Cells(w, new[] { "玩家", "版本", "更新时间", "安装批次 (Manifest)", "顺序 / 状态" }.Select(h => T(h, 13, muted)).ToArray(), 35, soft));
                var groups = party.Select(p => p.Mods.FirstOrDefault(m => m.Id == x.Id)?.Batch ?? "").Where(v => v != "").GroupBy(v => v).ToArray();
                if (groups.Length > 1)
                {
                    var label = T($"{groups.Length} 个安装批次    ·    点击玩家行查看声明版本和文件指纹", 13, muted);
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
                    if (m != null)
                    {
                        row.ToolTip = "查看版本、支持范围和文件指纹";
                        Click(row, () => Details(m));
                        var baseBrush = row.Background;
                        row.MouseEnter += (_, _) => row.Background = warn ? warm : rowOver;
                        row.MouseLeave += (_, _) => row.Background = baseBrush;
                    }
                    AddLine(stack, row);
                }
            }
            if (x.Evidence.Length > 0) stack.Children.Add(FileEvidence(x));
            var text = string.Join("。", new[] { x.Detail, AdviceText(x) }.Where(z => z != ""));
            var advice = x.Evidence.Length == 0 ? text : text + "\n" + EvidenceText(x);
            var tools = Row();
            if (!inExample && Exchange.SteamId(x.Id)) tools.Children.Add(B("打开创意工坊", () => OpenWorkshop(x.Id), "link", IconName.External));
            if (text != "") tools.Children.Add(B("复制建议", () => Copy((inExample ? "示例　" : "") + x.Name + "　" + advice + (!inExample && Exchange.SteamId(x.Id) ? "\n" + Workshop(x.Id) : "")), "link", IconName.Copy));
            var tips = Para(text, amber);
            var action = Sides(tips, tools); stack.Children.Add(M(action, 13, 8, 6, 8));
        }
        var card = Box(stack, panel, 0, 13, true);
        if (open) card.BorderBrush = rim; card.Margin = new Thickness(0, 0, 0, 9);
        host.Tag = heading;
        host.Child = card;
    }
    static string Workshop(string id) => "https://steamcommunity.com/sharedfiles/filedetails/?id=" + id;
    static void OpenWorkshop(string id)
    {
        if (Exchange.SteamId(id)) Process.Start(new ProcessStartInfo(Workshop(id)) { UseShellExecute = true });
    }
}
