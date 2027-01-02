// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Globalization;

namespace SMT;

public partial class Main
{
    Border Party()
    {
        var stack = new StackPanel();
        var count = roster.Items.Count;
        if (count == 0)
        {
            var info = Col(M(I(IconName.Players, accent, 40), 0, 10, 0, 14),
                T("导入队友的校验报告", 19, fg, true), M(T("拖入 .smt 文件，或按 Ctrl+V 粘贴。可以一次拖入多人报告。", 14, muted), 0, 8, 0, 14));
            foreach (FrameworkElement e in info.Children) e.HorizontalAlignment = HorizontalAlignment.Center;
            var example = B("试用四人示例", UseExample, "link", IconName.Players); example.HorizontalAlignment = HorizontalAlignment.Center;
            info.Children.Add(example); stack.Children.Add(info);
        }
        else
        {
            var printed = EnvironmentToken.Summarize(roster.Items);
            var flags = issues.SelectMany(x => x.Actions).Select(a => a.Player).Distinct().ToHashSet();
            string title = issues.Count > 0 ? $"{issues.Count} 项差异" : count == 1 ? "已加入 1 份报告" : Summary();
            var top = Row(I(issues.Count > 0 ? IconName.Scan : IconName.Players, issues.Count > 0 ? amber : accent, 22), M(T(title, 18, fg, true), 10));
            var guide = count == 1 ? "再加入一份报告即可比较" : flags.Count > 0 ? $"{flags.Count} 人需要复查" : "";
            if (guide != "") top.Children.Add(M(T(guide, 14, muted), 17));
            if (printed.Text != "")
            {
                var note = T(printed.Text, 14, printed.Match == true ? accent : printed.Match == false ? amber : muted, true);
                if (printed.Match == true && count >= 3 && issues.Count == 0 && prefs.Blessings)
                    note.ToolTip = "审判庭批注    供词完全一致，建议分开审讯。";
                top.Children.Add(M(note, 18));
            }
            var buttons = Row();
            if (count >= 2)
            {
                buttons.Children.Add(B("复制结论", () => Copy(Report()), "link", IconName.Copy));
                buttons.Children.Add(B("导出报告", () => SaveText(Report(), "SMT-多人对比.txt"), "plain", IconName.Download));
            }
            stack.Children.Add(Sides(top, buttons));
            var list = Row();
            var groups = roster.Items.Select(EnvironmentToken.KeyFor).Distinct().ToList();
            foreach (var s in roster.Items)
            {
                var c = flags.Contains(s.Player) ? amber : positive;
                var badge = Box(T(StringInfo.GetNextTextElement(Val(s.Player)), 14, c, true), flags.Contains(s.Player) ? warm : day ? ColorOf("DCF3EE") : ColorOf("203C3C"), 0, 15);
                badge.Width = badge.Height = 29; badge.Child.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
                var name = T(s.Player, 14, fg, true); name.MaxWidth = compact ? 74 : 108; name.HorizontalAlignment = HorizontalAlignment.Left;
                var key = EnvironmentToken.KeyFor(s);
                var group = groups.IndexOf(key) + 1;
                var groupLabel = group <= 26 ? ((char)('A' + group - 1)).ToString() : group.ToString();
                var header = Row(name);
                if (printed.Match == false)
                    header.Children.Add(M(T(groupLabel + " 组", 13, group == 1 ? muted : day ? ColorOf("2D6CAB") : ColorOf("93BDFF"), true), 11));
                var meta = key == null ? $"{s.Mods.Length} 个 Mod   ·   {s.Time.LocalDateTime:HH:mm}" : compact ? GroupKey(key)[..9] + "…" : GroupKey(key);
                var identity = T(meta, 13, key != null && printed.Match == false ? fg : muted, false, key != null);
                var user = Row(badge, M(Col(header, identity), 9, 0, 4));
                Click(user, () => PlayerSheet(s)); user.ToolTip = $"查看 {s.Player} 的报告与建议";

                var card = Row(user,
                    B("", () => { roster.Remove(s); if (inExample && roster.Items.Count == 0) { EndExample(); return; } if (s.Player == lastLocalName) lastLocalName = ""; Draw(true); }, "plain", IconName.Close, $"移除 {s.Player}"));
                var remove = (Button)card.Children[1]; remove.Padding = new Thickness(0); remove.Width = 23; remove.Margin = new Thickness(0, 0, 6, 0);
                var wrap = Box(card, panel, 0, 12, true); wrap.Padding = new Thickness(11, 7, 0, 7);
                user.MouseEnter += (_, _) => wrap.Background = selection;
                user.MouseLeave += (_, _) => wrap.Background = panel;
                wrap.ToolTip = $"{s.Player}  ·  {s.Playset}  ·  Build {s.Build}\n{s.Mods.Length} 个 Mod    ·    {s.Time.LocalDateTime:g}\n{Coverage(s)}" + (key == null ? "" : "\n" + GroupKey(key));
                list.Children.Add(M(wrap, 0, 0, 10));
            }
            var sc = new ScrollViewer { Content = list, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
            stack.Children.Add(M(sc, 0, compact ? 3 : 11));
        }
        return M(Box(stack, soft, compact ? 12 : 18, 16, true), sidePad, 0, sidePad, compact ? 6 : 12);
    }
    TextBox? searchField;
    TextBlock? resultCount;
    readonly TextBlock?[] sortLabels = new TextBlock?[5];
    FrameworkElement Search()
    {
        var field = Input(query); searchField = field; field.Width = compact ? 175 : 233;
        field.Padding = new Thickness(35, 4, 29, 4); field.FontSize = 14;
        System.Windows.Automation.AutomationProperties.SetName(field, "搜索 Mod 名称或创意工坊 ID");
        field.ToolTip = multi ? "搜索名称或创意工坊 ID    Ctrl+F" : "Ctrl+F 搜索，Esc 清空，↓ 进入列表";
        var icon = I(IconName.Search, muted, 16);
        var hint = T(compact ? "搜索 Mod 或 ID" : "搜索名称或创意工坊 ID", 13, muted);
        hint.Visibility = query != "" ? Visibility.Hidden : Visibility.Visible;
        var g = new Grid();
        g.Children.Add(field);
        var overlay = Row(icon, M(hint, 9)); overlay.IsHitTestVisible = false; overlay.HorizontalAlignment = HorizontalAlignment.Left;
        g.Children.Add(M(overlay, 11));
        var erase = B("", () => { field.Clear(); field.Focus(); }, "plain", IconName.Close, "清空搜索    Esc");
        erase.Visibility = query.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        erase.Width = 27; erase.Padding = new Thickness(0); erase.Margin = new Thickness(0, 0, 3, 0);
        erase.HorizontalAlignment = HorizontalAlignment.Right;
        g.Children.Add(erase);
        field.TextChanged += (_, _) =>
        {
            hint.Visibility = field.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
            erase.Visibility = field.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            string next = field.Text.Trim();
            if (query == next) return;
            query = next;
            RenderBody(); body.ScrollToTop();
        };
        field.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && field.Text.Length > 0) { e.Handled = true; field.Clear(); }
            if (!multi && e.Key is Key.Down or Key.Enter && rows.Count > 0 && rows[0].Id != "")
            { e.Handled = true; FocusRow(0); }
        };
        return g;
    }
    DockPanel Toolbar()
    {
        var left = Row(); var right = Row();
        if (multi)
        {
            foreach ((string name, int i) in new[] { ("按问题查看", 0), ("按玩家查看", 1), ("完整列表", 2) })
                left.Children.Add(Tab(name, i == view, () => { view = i; selected = ""; query = ""; Draw(true); RevealPage(); }));
            if (view == 2) right.Children.Add(Search());
        }
        else if (local != null)
        {
            left.Children.Add(T("已启用 Mod", 17, fg, true));
            resultCount = T("", 13, accent, true, true);
            var count = Box(resultCount, active, 0, 6);
            count.Padding = new Thickness(8, 1, 8, 1); count.Height = 23; count.VerticalAlignment = VerticalAlignment.Center;
            left.Children.Add(M(count, 8, 0, 10));
            left.Children.Add(M(Divider(), 3, 0, 4));
            left.Children.Add(B(compact && WidthNow < 850 ? "" : "近期变化", Recent, "plain", IconName.History, "查看近期创意工坊更新"));
            clearButton = B("取消选择", () => { chosen.Clear(); SyncChosen(); }, "plain");
            clearButton.Visibility = chosen.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            left.Children.Add(clearButton);
            right.Children.Add(M(Search(), 0, 0, 10));
            var deep = B(chosen.Count > 0 ? $"深度校验 ({chosen.Count})" : "深度校验", DeepOptions, "", IconName.Scan);
            deepButton = deep; deep.IsEnabled = !busy;
            right.Children.Add(M(deep));
        }
        var toolbar = Sides(left, right); toolbar.Height = compact ? 52 : 64;
        return M(toolbar, sidePad, 0, sidePad);
    }
    double[] Columns => WidthNow < 850 ? [-34, -58, 2.6, 1.05, -128, -94, -26] : compact ? [-38, -60, 3, 1, -143, -118, -32] : [-44, -70, 3.45, 1, -164, -143, -37];
    Border TableHead()
    {
        var fields = new List<UIElement>();
        var check = new CheckBox { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, ToolTip = "选择当前筛选结果" };
        System.Windows.Automation.AutomationProperties.SetName(check, "选择当前筛选结果");
        var ids = local!.Data.Mods.Where(Match).Select(m => m.Id).ToArray();
        check.IsEnabled = ids.Length > 0 && !busy;
        check.IsChecked = ids.Length > 0 && ids.All(chosen.Contains) ? true : ids.Any(chosen.Contains) ? null : false;
        check.Click += (_, _) =>
        {
            var matches = local.Data.Mods.Where(Match).Select(m => m.Id);
            if (check.IsChecked == true) chosen.UnionWith(matches); else chosen.ExceptWith(matches);
            SyncChosen();
        };
        allCheck = check;
        fields.Add(check);
        string[] labels = ["顺序", "Mod 名称", "版本", "更新时间", "本机状态"];
        for (int i = 0; i < labels.Length; i++)
        {
            var index = i;
            var label = T(labels[i] + (i == sortIndex ? (descending ? " ↓" : " ↑") : ""), 13, i == sortIndex ? accent : muted);
            var defaultInk = label.Foreground;
            label.MouseEnter += (_, _) => label.Foreground = fg;
            label.MouseLeave += (_, _) => label.Foreground = defaultInk;
            sortLabels[index] = label;
            Click(label, () =>
            {
                bool focus = keyboardNavigation && label.IsKeyboardFocused;
                descending = index == sortIndex && !descending; sortIndex = index; Draw(true);
                if (focus) sortLabels[index]?.Focus();
            });
            fields.Add(label);
        }
        var head = Box(Cells(Columns, fields.ToArray(), 38), soft, 0, 0, true);
        head.CornerRadius = new CornerRadius(12, 12, 0, 0); return head;
    }
    CheckBox? allCheck;
    Button? deepButton, clearButton;
    void SelectionChanged()
    {
        if (allCheck == null || local == null) return;
        var visible = local.Data.Mods.Where(Match).Select(m => m.Id).ToArray();
        allCheck.IsChecked = visible.Length > 0 && visible.All(chosen.Contains) ? true : visible.Any(chosen.Contains) ? null : false;
        if (clearButton != null) clearButton.Visibility = chosen.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (deepButton?.Content is DockPanel d && d.Children[d.Children.Count - 1] is TextBlock t)
        {
            t.Text = chosen.Count > 0 ? $"深度校验 ({chosen.Count})" : "深度校验";
            System.Windows.Automation.AutomationProperties.SetName(deepButton, t.Text);
        }
    }
    void LocalPage()
    {
        if (local == null) return;
        var data = local.Data;
        var visible = data.Mods.Select((m, i) => (m, i)).Where(r => Match(r.m)).ToArray();
        if (resultCount != null)
        {
            resultCount.Text = query == "" ? data.Mods.Length.ToString() : $"{visible.Length} / {data.Mods.Length}";
            resultCount.ToolTip = $"当前显示 {visible.Length} 项，共 {data.Mods.Length} 项";
        }
        if (allCheck != null)
        {
            allCheck.IsEnabled = visible.Length > 0 && !busy;
            allCheck.IsChecked = visible.Length > 0 && visible.All(r => chosen.Contains(r.m.Id)) ? true : visible.Any(r => chosen.Contains(r.m.Id)) ? null : false;
        }
        var sorted = sortIndex switch
        {
            1 => visible.OrderBy(r => r.m.Name),
            2 => visible.OrderBy(r => r.m.Version),
            3 => visible.OrderBy(r => r.m.Updated),
            4 => visible.OrderBy(r => r.m.Warning),
            _ => visible.OrderBy(r => r.i)
        };
        foreach (var (m, i) in descending ? sorted.Reverse() : sorted)
        {
            rows.Add(new(m.Id, host =>
            {
                if (host.Tag is not CatalogRow item || item.Layout != layoutVersion)
                    host.Tag = item = MakeRow();
                item.Bind(m, i);
                host.Child = item.View;
            }));
        }
        if (visible.Length == 0)
            AddFixed(M(Para(data.Mods.Length == 0 ? "当前没有启用 Mod。" : "没有匹配的 Mod。", muted), 15, 10, 15, 10));
    }
}
