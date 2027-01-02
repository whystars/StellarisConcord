// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace SMT;

public partial class Main
{
    bool openingHistory;
    Action? refreshOpenHistory;

    static string HistoryError(Exception error) => error switch
    {
        Microsoft.Data.Sqlite.SqliteException { SqliteErrorCode: SQLitePCL.raw.SQLITE_READONLY }
            => "历史记录只读，请检查数据目录和 history.db 的写入权限。",
        UnauthorizedAccessException => "无法访问历史记录，请检查数据目录的权限。",
        _ => error.Message
    };

    async Task ShowHistory()
    {
        if (history is not { } db) { Tell("本机历史目录不可用"); return; }
        if (openingHistory) return;
        openingHistory = true;
        const int size = 8;
        int skip = 0, filter = 0;
        string note = "";
        HistoryEntry? anchor = null;
        HistoryPage Fetch() => db.Page(filter switch
        {
            1 => DateTimeOffset.Now.AddDays(-7),
            2 => DateTimeOffset.Now.AddDays(-30),
            _ => null
        }, filter == 3, skip, size);
        try
        {
            var page = await Task.Run(Fetch);
            if (updateLifetime.IsCancellationRequested || inspectors.Count != 0) return;
            Dialog("校验历史", (w, p) =>
            {
                async Task Reload(Action? change = null)
                {
                    p.IsEnabled = false;
                    try
                    {
                        page = await Task.Run(() => { change?.Invoke(); return Fetch(); });
                        if (page.Entries.Length == 0 && skip > 0)
                        {
                            skip = Math.Max(0, skip - size);
                            page = await Task.Run(Fetch);
                        }
                        if (w.Frame.Continue) { Render(); p.BringIntoView(new Rect(0, 0, 1, 1)); }
                    }
                    catch (Exception e) { note = ""; p.Children.Insert(0, Para(HistoryError(e), amber)); }
                    finally { p.IsEnabled = true; }
                }

                Button CompareLocal(Snapshot snapshot, bool primary)
                {
                    var b = B("与本机对比", () =>
                    {
                        if (local != null && !busy) HistoryDetails(snapshot, local.Data, w);
                        else Tell("请先完成本机校验。");
                    }, primary ? "primary" : "link", primary ? IconName.Layers : IconName.None);
                    b.IsEnabled = local != null && !busy;
                    return b;
                }

                void Render()
                {
                    p.Children.Clear();
                    if (page.Success is { Data: var s })
                    {
                        var label = T(s.Playset, 18, fg, true); label.ToolTip = s.Playset;
                        var summary = Col(Row(I(IconName.Tick, accent, 16), M(T("上次成功联机", 14, accent, true), 6)),
                            M(label, 0, 6), M(T($"{s.Time.LocalDateTime:yyyy-MM-dd  HH:mm:ss}    ·    {s.Mods.Length} 个 Mod    ·    Build {Val(s.Build, "未知")}", 13, muted), 0, 4));
                        p.Children.Add(Block(Sides(summary, CompareLocal(s, true))));
                    }
                    else
                    {
                        p.Children.Add(T("记录成功联机的环境", 18, fg, true));
                        p.Children.Add(Para("环境变化时自动保存。进房成功后，手动标记对应的校验记录，下次可直接与本机对比。", muted));
                    }
                    if (note != "") p.Children.Add(Para(note, accent));
                    var filters = Row();
                    foreach (var (label, index) in new[] { ("全部", 0), ("近 7 天", 1), ("近 30 天", 2), ("联机成功", 3) })
                    {
                        var b = B(label, async () =>
                        {
                            if (filter == index) return;
                            filter = index; skip = 0; note = ""; await Reload();
                        }, index == filter ? "tab" : "plain");
                        b.Background = index == filter ? selection : Clear;
                        b.Height = 33;
                        filters.Children.Add(b);
                    }
                    var clear = B("清理未标记记录", async () =>
                    {
                        if (Confirm("清理校验历史", $"将永久删除全部时间范围内的 {page.Unpinned} 条未标记记录，保留已标记的成功记录。",
                            "确认清理", owner: w) != MessageBoxResult.Yes) return;
                        anchor = null; skip = 0; note = "";
                        await Reload(() => db.ClearUnpinned(page.Unpinned));
                    }, "plain");
                    clear.IsEnabled = page.Unpinned > 0 && !busy;
                    p.Children.Add(M(Sides(filters, clear), 0, 17, 0, 10));
                    if (anchor != null)
                    {
                        var baseText = T($"已选  {anchor.Data.Time.LocalDateTime:yyyy-MM-dd HH:mm:ss}    ·    {anchor.Data.Playset}", 14, accent, true);
                        p.Children.Add(Sides(baseText, B("取消选择", () => { anchor = null; Render(); }, "link", IconName.Close)));
                    }
                    else p.Children.Add(M(T("按最近检查时间筛选。选作对照后，可以再选另一条历史记录。", 13, muted), 0, 0, 0, 10));
                    foreach (var entry in page.Entries)
                    {
                        var item = entry.Data;
                        p.Children.Add(Rule());
                        var heading = T(item.Playset, 16, fg, true);
                        heading.ToolTip = item.Playset;
                        var status = T(entry.Pinned ? "联机成功" : "", 13, accent, true);
                        var description = Col(Sides(heading, status),
                            M(T($"{item.Time.LocalDateTime:yyyy-MM-dd  HH:mm:ss}    ·    {item.Mods.Length} 个 Mod    ·    Build {Val(item.Build, "未知")}", 13, muted), 0, 4));
                        if (EnvironmentToken.KeyFor(item) is string key)
                            description.Children.Add(M(T(GroupKey(key), 14, muted, false, true), 0, 3));
                        if (entry.LastChecked > item.Time)
                            description.Children.Add(M(T($"最近检查  {entry.LastChecked.LocalDateTime:yyyy-MM-dd HH:mm:ss}", 13, muted), 0, 3));
                        bool selected = anchor?.Id == entry.Id;
                        var pick = B(anchor == null ? "选作对照" : selected ? "已选择" : "对比两次", () =>
                        {
                            if (anchor == null || selected) { anchor = selected ? null : entry; Render(); }
                            else HistoryDetails(anchor.Data, item, w);
                        }, anchor == null ? "plain" : "link");
                        var pin = B(entry.Pinned ? "取消标记" : "标记联机成功", async () =>
                        {
                            note = entry.Pinned ? "已取消成功标记。" : prefs.Blessings
                                ? "帝国行政部已将「上次明明能进」从口供转为档案。" : "已标记为联机成功。";
                            await Reload(() => db.SetPinned(entry.Id, !entry.Pinned, item.Time));
                        }, "plain");
                        var actions = Row(CompareLocal(item, false), pick, pin);
                        p.Children.Add(M(Sides(M(description, 0, 0, 16), actions), 0, 13, 0, 13));
                    }
                    if (page.Entries.Length == 0)
                        p.Children.Add(M(Para(filter == 0 ? "完成第一次本机校验后，记录会显示在这里。" : "没有符合条件的校验记录。", muted), 0, 20));
                    if (page.HasMore || skip != 0)
                    {
                        var prev = B("上一页", async () => { skip -= size; await Reload(); }, "plain");
                        var next = B("下一页", async () => { skip += size; await Reload(); }, "plain");
                        prev.IsEnabled = skip > 0; next.IsEnabled = page.HasMore;
                        p.Children.Add(Sides(T($"第 {skip / size + 1} 页", 13, muted), Row(prev, next)));
                    }
                }
                refreshOpenHistory = () => { if (w.Frame.Continue && p.IsEnabled) _ = Reload(); };
                Render();
            }, 810);
        }
        catch (Exception e) { Tell("无法读取历史 · " + HistoryError(e)); }
        finally { refreshOpenHistory = null; openingHistory = false; }
    }

    void HistoryDetails(Snapshot first, Snapshot second, Inspector owner)
    {
        var result = HistoryComparison.Between(first, second);
        Dialog("历史变化", (w, p) =>
        {
            var a = result.Earlier;
            var b = result.Later;
            var summary = EnvironmentToken.Summarize([a, b]);
            var label = summary.Match == false ? "环境指纹不同" : summary.Text;
            var count = result.Changes.Count;
            p.Children.Add(Sides(T(label, 19, summary.Match == false ? amber : fg, true),
                Row(T($"{count} 项变化", 15, muted), M(B("返回校验历史", w.Close, "link", IconName.Left), 14))));
            UniformGrid Pair(FrameworkElement left, FrameworkElement right)
            {
                var grid = new UniformGrid { Rows = 1, Columns = 2 };
                left.VerticalAlignment = right.VerticalAlignment = VerticalAlignment.Top;
                grid.Children.Add(M(left, 0, 0, 12));
                grid.Children.Add(M(right, 12));
                return grid;
            }
            StackPanel Side(Snapshot s, string when)
            {
                var name = T($"{when}    ·    {s.Playset}", 15, fg, true); name.ToolTip = s.Playset;
                var time = T($"{s.Time.LocalDateTime:yyyy-MM-dd  HH:mm:ss}    ·    {s.Mods.Length} 个 Mod", 13, muted);
                var key = EnvironmentToken.KeyFor(s);
                return Col(name, M(time, 0, 4), M(T(key == null ? "未计算指纹" : GroupKey(key), 14, accent, false, key != null), 0, 4));
            }
            p.Children.Add(M(Block(Pair(Side(a, "较早"), Side(b, "较晚"))), 0, 14, 0, 16));
            foreach (var warning in result.Limits) p.Children.Add(Para(warning, muted));
            if (count == 0)
                p.Children.Add(Para(summary.Match == false ? "没有足够的文件证据定位指纹差异。" : "两次记录中可核对的项目没有变化。", muted));
            const int batch = 16;
            int shown = 0;
            void More()
            {
                foreach (var change in result.Changes.Skip(shown).Take(batch))
                {
                    p.Children.Add(Rule());
                    var title = T(change.Name, 16, fg, true); title.ToolTip = change.Name + " · " + change.Id;
                    var tags = T(change.Reason, 13, accent, true);
                    tags.MaxWidth = 335; tags.ToolTip = change.Reason;
                    p.Children.Add(M(Sides(title, tags), 0, 14, 0, 4));
                    p.Children.Add(M(Pair(Para(change.Before, muted), Para(change.After)), 0, 0, 0, 11));
                    shown++;
                }
                if (shown < count)
                {
                    Button? more = null;
                    more = B($"查看更多变化（剩余 {count - shown} 项）", () => { p.Children.Remove(more!); More(); }, "link");
                    p.Children.Add(more);
                }
            }
            More();
        }, 810, owner);
    }
}
