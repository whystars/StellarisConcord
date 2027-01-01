// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace SMT;

public partial class Main
{
    static void RequireGameClosed()
    {
        foreach (var name in new[] { "stellaris", "dowser", "Paradox Launcher" })
        {
            var processes = Process.GetProcessesByName(name);
            foreach (var process in processes) process.Dispose();
            if (processes.Length > 0) throw new IOException("请先退出群星和 Paradox 启动器，再重试。");
        }
    }

    void GameName()
    {
        string file = Path.Combine(profile, "settings.txt"), backup = Path.Combine(folder, "NameBackups");
#if SMT_SMOKE
        var temp = Directory.CreateDirectory(Path.Combine(folder, "nickname-" + Guid.NewGuid()));
        file = Path.Combine(temp.FullName, "settings.txt");
        backup = Directory.CreateDirectory(Path.Combine(temp.FullName, "NameBackups")).FullName;
        File.WriteAllText(file, "name=\"Noob\"\nvolume=30\n");
        File.WriteAllText(Path.Combine(backup,"20261218-120854-0000000.txt"),"name=\"星野\"\nvolume=80\n");
        File.WriteAllText(Path.Combine(backup,"20261212-122000-0000000.txt"),"name=\"阿澈\"\n");
#endif
        Dialog("联机昵称", (win, p) =>
        {
            NameSetting current;
            try { current = new NameSetting(file); }
            catch (Exception e)
            {
                p.Children.Add(Para("暂时无法读取联机昵称", amber));
                p.Children.Add(Para(e is FileNotFoundException or DirectoryNotFoundException
                    ? "请先启动一次群星并正常退出，生成 settings.txt 后再试。" : e.Message));
                p.Children.Add(Para(file, muted)); p.Children.Add(B("关闭", win.Close));
                return;
            }
            var portrait = Box(I(IconName.Card, accent, 25), active, 12, 25);
            var nick = T(Val(current.Name, "尚未设置"), 21, fg, true);
            nick.MaxWidth = 430; nick.ToolTip = current.Name;
            p.Children.Add(Row(portrait, M(Col(T("当前游戏昵称", 13, muted), nick), 14)));
            var text = Input(current.Name); text.MaxLength = 48;
            var hint = Para("", amber); hint.Visibility = Visibility.Collapsed;
            void Warn(string message) { hint.Text = message; hint.Visibility = Visibility.Visible; hint.BringIntoView(); }
            void Save(string next, bool restore)
            {
                try
                {
                    NameSetting.Check(next);
                    if (next == current.Name) { Warn("昵称没有变化。"); return; }
#if !SMT_SMOKE
                    RequireGameClosed();
#endif
                    if (Confirm(restore ? "恢复联机昵称" : "修改联机昵称",
                        $"将「{current.Name}」改为「{next}」？\n\n先备份当前设置，再仅替换游戏昵称。其他设置保持原样。\n{file}",
                        restore ? "确认恢复" : "确认修改", owner: win) != MessageBoxResult.Yes) return;
#if !SMT_SMOKE
                    RequireGameClosed();
#endif
                    current.Save(next, backup);
                    win.Close(); Tell($"已备份设置，联机昵称已改为「{next}」。下次启动后请在大厅确认。");
                }
                catch (Exception e) { Warn(e.Message); }
            }
            var useAlias = B("填入报告昵称", () => { text.Text = Nick; text.Focus(); text.SelectAll(); }, "link", tip: Nick);
            useAlias.Visibility = string.IsNullOrWhiteSpace(prefs.Player) ? Visibility.Collapsed : Visibility.Visible;
            p.Children.Add(M(Sides(T("新昵称", 15, fg, true), useAlias), 0, 17, 0, 4));
            var save = B("备份并修改", () => Save(text.Text.Trim(), false), "primary", IconName.Edit);
            save.IsEnabled = false;
            text.TextChanged += (_, _) =>
            {
                hint.Visibility = Visibility.Collapsed;
                save.IsEnabled = text.Text.Trim().Length > 0 && text.Text.Trim() != current.Name;
            };
            p.Children.Add(Sides(M(text, 0, 0, 10), save));
            p.Children.Add(hint);
            p.Children.Add(M(Para("请先退出群星和 Paradox 启动器。只修改 settings.txt 中的游戏昵称，报告昵称和存档保持原样。账号或启动器可能在下次启动时覆盖昵称。", muted), 0, 13));
            p.Children.Add(M(Rule(), 0, 18, 0, 16));
            var open = B("打开备份目录", () =>
            {
                try { Process.Start(new ProcessStartInfo(backup) { UseShellExecute = true }); }
                catch (Exception e) { Warn(e.Message); }
            }, "link", IconName.Folder);
            open.IsEnabled = Directory.Exists(backup);
            p.Children.Add(Sides(T("昵称备份", 17, fg, true), open));
            p.Children.Add(Para("恢复只取回所选昵称，同时备份当前设置，方便撤销。", muted));
            var rows = new StackPanel();
            p.Children.Add(rows);
            const int count = 4;
            void Load(int skip)
            {
                rows.Children.Clear();
                try
                {
                    var page = NameSetting.Backups(backup, skip, count + 1);
                    if (page.Length == 0) rows.Children.Add(M(Para("首次修改后，原昵称会出现在这里。", muted), 0, 12));
                    foreach (var entry in page.Take(count))
                    {
                        var label = T(entry.Name ?? "无法读取备份", 15, entry.Name == null ? amber : fg, true);
                        label.MaxWidth = 229; label.ToolTip = entry.Name;
                        var restore = B(entry.Name == current.Name ? "当前昵称" : "恢复此昵称",
                            () => Save(entry.Name!, true), "link", IconName.History);
                        restore.IsEnabled = entry.Name != null && entry.Name != current.Name;
                        var when = T($"{entry.SavedAt.LocalDateTime:yyyy-MM-dd  HH:mm:ss}", 13, muted, false, true);
                        rows.Children.Add(M(Rule(), 0, 6, 0, 6));
                        rows.Children.Add(Sides(label, Row(when, M(restore, 14))));
                    }
                    if (page.Length > count || skip > 0)
                    {
                        var prev = B("上一页", () => Load(skip - count), "plain");
                        var next = B("下一页", () => Load(skip + count), "plain");
                        prev.IsEnabled = skip > 0; next.IsEnabled = page.Length > count;
                        rows.Children.Add(M(Sides(T($"第 {skip / count + 1} 页", 13, muted), Row(prev, next)), 0, 10));
                    }
                }
                catch (Exception e) { rows.Children.Add(Para(e.Message, amber)); }
            }
            Load(0);
        }, 620);
#if SMT_SMOKE
        temp.Delete(true);
#endif
    }
}
