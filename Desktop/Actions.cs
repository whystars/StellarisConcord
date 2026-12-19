// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Concord;

public partial class Main
{
    async Task Refresh()
    {
        if (busy) return;
        busy = true; Tell("正在读取启动器和 Steam 安装清单…"); Draw();
        try
        {
            var next = await Task.Run(() => Scanner.Read(Nick, prefs.Library, source, export));
            if (next.Conflict)
            {
                var result = Confirm("选择校验对象", next.ConflictText, "使用启动器播放集", "使用游戏加载清单");
                if (result == MessageBoxResult.Cancel) { local = null; Tell("已取消。两份记录尚未核对。"); return; }
                source = result == MessageBoxResult.Yes ? "launcher" : "load";
                next = await Task.Run(() => Scanner.Read(Nick, prefs.Library, source, export)); source = "";
            }
            chosen.RemoveWhere(id => !next.Directories.ContainsKey(id));
            local = next;
            await Record("快查完成    ·    " + next.Data.Time.LocalDateTime.ToString("HH:mm:ss"));
        }
        catch (AmbiguousLibrary e)
        {
            local = null; Tell(e.Message);
            string? pick = null;
            Dialog("选择群星游戏库", (w, p) =>
            {
                foreach (var path in e.Paths) p.Children.Add(B(path, () => { pick = path; w.Close(); }));
            });
            if (pick != null) { prefs.Library = pick; SavePrefs(); _ = Dispatcher.InvokeAsync(async () => await Refresh()); }
        }
        catch (Exception ex) { local = null; source = ""; export = ""; Tell("检查未完成    ·    " + ex.Message); }
        finally { busy = false; Draw(true); }
    }
    async Task Record(string note)
    {
        var snapshot = local!.Data;
        if (lastLocalName == snapshot.Player && roster.Items.Any(p => p.Player == lastLocalName))
            roster.Add(snapshot, true);
        Tell(note);
        if (history != null)
            try { await Task.Run(() => history.Save(snapshot)); }
            catch (Exception e) { Tell("已完成校验，历史保存失败 · " + e.Message); }
    }

    void DeepOptions()
    {
        if (busy || local == null) return;
        bool start = false, force = false; HashSet<string>? ids = null;
        Dialog("深度校验", (w, p) =>
        {
            p.Children.Add(Para("读取所选 Mod 的实际文件，计算 SHA-256 指纹。两边都完成校验后，才可比较内容。"));
            var fresh = new CheckBox { Content = "强制完整复核，绕过所有缓存", Foreground = fg, Margin = new Thickness(0, 12, 0, 12) };
            p.Children.Add(fresh); p.Children.Add(Para("默认按大小和修改时间复用结果。若怀疑文件被替换且大小和时间未变，请强制复核。", muted));
            void Go(bool selectedOnly) { start = true; force = fresh.IsChecked == true; ids = selectedOnly ? new(chosen) : null; w.Close(); }
            var row = Row(B($"全部 {local.Data.Mods.Length} 项", () => Go(false), chosen.Count == 0 ? "primary" : ""));
            if (chosen.Count > 0) row.Children.Add(B($"勾选的 {chosen.Count} 项", () => Go(true), "primary"));
            p.Children.Add(row);
        });
        if (start) _ = Deep(ids, force);
    }
    async Task Deep(HashSet<string>? ids, bool force)
    {
        if (local == null || busy) return;
        busy = true; var current = local;
        using var cts = new CancellationTokenSource(); cancellation = cts;
        Tell("正在检查文件…"); Draw();
        try
        {
            var progress = new Progress<string>(s => { if (cancellation == cts) Tell(s); });
            var result = await Task.Run(() => Fingerprint.Run(current, readOnly ? null : folder, ids, force, progress, cts.Token));
            cts.Token.ThrowIfCancellationRequested();
            var check = await Task.Run(() => Scanner.Read(current.Data.Player, prefs.Library, current.Data.Source == "游戏清单" ? "load" : "launcher", export));
            if (check.Data.Build != current.Data.Build || check.Data.Playset != current.Data.Playset ||
                !check.Data.Mods.Select(m => (m.Id, m.Batch)).SequenceEqual(current.Data.Mods.Select(m => (m.Id, m.Batch))))
                throw new IOException("扫描期间环境发生变化，请重新校验");
            cts.Token.ThrowIfCancellationRequested();
            local = result; chosen.Clear();
            await Record($"校验结束   ·   {Coverage(result.Data)}   ·   {result.Data.Mods.Sum(m => m.Bytes) / 1073741824.0:F2} GiB");
        }
        catch (OperationCanceledException) { Tell("已取消，保留上次校验结果。"); }
        catch (Exception ex) { Tell("本次扫描未完成 · " + ex.Message); }
        finally { busy = false; cancellation = null; Draw(); }
    }

    void Copy(string text)
    {
        try { Clipboard.SetText(text); Tell("已复制到剪贴板"); }
        catch { Tell("剪贴板正忙，请重试或导出文件"); }
    }
    void Share(bool save)
    {
        if (!EnsureName() || local == null) return;
        var data = local.Data;
        if (save)
        {
            var name = string.Concat(Nick.Where(c => !Path.GetInvalidFileNameChars().Contains(c)));
            SaveText(Exchange.FileText(data), $"同调院-{name}-{DateTime.Now:yyyyMMdd-HHmm}.concord");
        }
        else
        {
            var text = Exchange.Encode(data);
            try { Clipboard.SetText(text); Tell($"已复制 {text.Length:N0} 个字符。群聊若截断，请改发校验文件。"); }
            catch { Tell("无法复制，请导出校验文件。"); }
        }
    }
    void SaveText(string text, string name)
    {
        var d = new SaveFileDialog { FileName = name, Filter = name.EndsWith(".txt") ? "文本报告|*.txt" : "同调院校验数据|*.concord" };
        if (d.ShowDialog(this) != true) return;
        try { File.WriteAllText(d.FileName, text); Tell(prefs.Blessings ? "文件已保存    ·    院方已加盖纯洁印。请交给房主，勿交给审判庭。" : "文件已保存"); }
        catch (Exception ex) { Tell("未保存 · " + ex.Message); }
    }
    async Task Paste()
    {
        try
        {
            var text = Clipboard.GetText();
            if (text.Length == 0) { Tell("剪贴板没有校验数据。请复制整份数据或拖入文件。"); return; }
            var s = await Task.Run(() => Exchange.Decode(text));
            Join(s);
        }
        catch (Exception) { Tell("无法识别或数据不完整。请复制整份校验数据，或直接拖入文件。"); }
    }
    async void PickFiles()
    {
        var d = new OpenFileDialog { Multiselect = true, Filter = "校验结果|*.concord;*.json|所有文件|*.*" };
        if (d.ShowDialog(this) == true) await Import(d.FileNames);
    }
    async Task Import(string[] files)
    {
        List<string> errors = []; int count = 0;
        foreach (var file in files)
        {
            try
            {
                var s = await Task.Run(() => Exchange.Decode(Exchange.ReadFile(file)));
                if (Join(s, false)) count++;
            }
            catch (Exception e) { errors.Add(Path.GetFileName(file) + "　" + e.Message); }
        }
        multi = true; view = 0; selected = ""; Draw(true);
        Tell($"已加入 {count} 份，跳过 {files.Length - count - errors.Count} 份，失败 {errors.Count} 份");
        if (errors.Count > 0) Dialog("未导入的文件", (w, p) => p.Children.Add(Para(string.Join("\n", errors))));
    }
    bool Join(Snapshot s, bool draw = true)
    {
        bool mine = ReferenceEquals(s, local?.Data);
        if (s.Source is "v2" or "v3")
        {
            var nick = Ask("为旧快照填写昵称", "");
            if (nick == null) return false;
            s = s with { Player = nick };
        }
        var result = roster.Add(s);
        if (result == Admission.Confirm)
        {
            var reply = Confirm("确认玩家", $"已有「{s.Player}」的结果。是同一个玩家吗？", "更新该玩家的结果", "使用其他昵称");
            if (reply == MessageBoxResult.Cancel) return false;
            if (reply == MessageBoxResult.No)
            {
                var name = Ask("区分同名玩家", s.Player + " 2");
                if (name == null || roster.Items.Any(p => p.Player.Equals(name, StringComparison.OrdinalIgnoreCase))) return false;
                s = s with { Player = name };
            }
            result = roster.Add(s, true);
        }
        if (result == Admission.Older) { Tell("这份结果比现有记录早，已保留较新的结果。"); return false; }
        if (mine) lastLocalName = s.Player;
        else if (result == Admission.Replaced && s.Player == lastLocalName) lastLocalName = "";
        if (draw)
        {
            multi = true; view = 0; selected = "";
            Tell(result == Admission.Duplicate ? "相同记录已在列表中" : $"已加入 {s.Player}    ·    {s.Time.LocalDateTime:g}");
            Draw(true);
        }
        return result != Admission.Duplicate;
    }
    async void PickPlayset()
    {
        if (busy) return;
        var dialog = new OpenFileDialog { Filter = "播放集 JSON|*.json" };
        if (dialog.ShowDialog(this) == true) { export = dialog.FileName; await Refresh(); }
    }
}
