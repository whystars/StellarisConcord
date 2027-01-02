// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace SMT;

public partial class Main
{
    async Task Refresh()
    {
        if (busy) return;
        ClearEnvironment(); local = null; busy = true; Tell("正在读取启动器和 Steam 安装清单…"); Draw();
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
            using var task = new CancellationTokenSource();
            cancellation = task;
            Tell("正在计算环境指纹…");
            Draw();
            try
            {
                await CalculateEnvironment(next, task.Token);
                task.Token.ThrowIfCancellationRequested();
            }
            finally { cancellation = null; }
            await Record(environmentNote == "" ? "校验完成" : environmentNote);
        }
        catch (OperationCanceledException)
        {
            ClearEnvironment();
            local = null;
            Tell("已取消扫描，按 F5 重新校验。");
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
        finally
        {
            busy = false;
            // A player can keep searching or comparing while the scan completes.
            Draw();
            refreshOpenHistory?.Invoke();
        }
    }
    async Task Record(string note)
    {
        var snapshot = local!.Data;
        if (lastLocalName == snapshot.Player && roster.Items.Any(p => p.Player == lastLocalName))
            roster.Add(snapshot, true);
        Tell(note);
        if (history != null)
            try { await Task.Run(() => history.Save(snapshot)); }
            catch (Exception e) { Tell($"{note} · 本次未保存。{HistoryError(e)}"); }
    }

    void DeepOptions()
    {
        if (busy || local == null) return;
        bool start = false, force = false; HashSet<string>? ids = null;
        Dialog("深度校验", (w, p) =>
        {
            p.Children.Add(Para("读取所选 Mod 的实际文件，计算 SHA-256 指纹。两边都完成校验后，才可比较内容。"));
            var fresh = new CheckBox { Content = "强制完整复核，绕过所有缓存", Foreground = fg, Margin = new Thickness(0, 12, 0, 12) };
            p.Children.Add(fresh); p.Children.Add(Para("生效内容改变时会重新读取该 Mod。其他文件按大小和修改时间复用缓存。如怀疑文件被替换，请强制复核。", muted));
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
            bool checkingFiles = true;
            var progress = new Progress<string>(s =>
            {
                if (checkingFiles && cancellation == cts && !cts.IsCancellationRequested) Tell(s);
            });
            var library = prefs.Library;
            var selection = current.Data.Source == "游戏清单" ? "load" : "launcher";
            Scan ReadInputs() => Scanner.Read(current.Data.Player, library, selection, export);
            var result = await Task.Run(() =>
            {
                var before = ReadInputs();
                current.RequireSameInputs(before);
                var checkedFiles = Fingerprint.Run(current, readOnly ? null : folder, ids, force, progress, cts.Token);
                cts.Token.ThrowIfCancellationRequested();
                before.RequireSameInputs(ReadInputs());
                return checkedFiles;
            }, cts.Token);
            checkingFiles = false;
            cts.Token.ThrowIfCancellationRequested();
            Tell("正在核对环境指纹…");
            await CalculateEnvironment(result, cts.Token);
            cts.Token.ThrowIfCancellationRequested();
            if (environment == null) local = result;
            else if (current.Data.EnvironmentToken != null && current.Data.EnvironmentToken != measured!.EnvironmentToken)
                throw new IOException("生效文件已变化，请按 F5 刷新环境后再复核。");
            chosen.Clear();
            cancellation = null;
            await Record($"校验结束   ·   {Coverage(result.Data)}   ·   {result.Data.Mods.Sum(m => m.Bytes) / 1073741824.0:F2} GiB");
        }
        catch (OperationCanceledException)
        {
            ClearEnvironment();
            local = null;
            Tell("已取消扫描，按 F5 重新校验。");
        }
        catch (Exception ex)
        {
            ClearEnvironment();
            local = null;
            Tell("本次扫描未完成 · " + ex.Message);
        }
        finally { busy = false; cancellation = null; Draw(); refreshOpenHistory?.Invoke(); }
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
            SaveText(Exchange.FileText(data), $"SMT-{name}-{DateTime.Now:yyyyMMdd-HHmm}.smt");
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
        var d = new SaveFileDialog { FileName = name, Filter = name.EndsWith(".txt") ? "文本报告|*.txt" : "联机校验数据|*.smt" };
        if (d.ShowDialog(this) != true) return;
        try { File.WriteAllText(d.FileName, text); Tell("文件已保存"); }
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
        catch (InvalidDataException e) { Tell(e.Message); }
        catch (Exception) { Tell("无法识别或数据不完整。请复制整份校验数据，或直接拖入文件。"); }
    }
    async void PickFiles()
    {
        var d = new OpenFileDialog { Multiselect = true, Filter = "SMT 联机报告|*.smt|所有文件|*.*" };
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
        multi = true; query = ""; view = 0; selected = ""; Draw(true);
        Tell($"已加入 {count} 份，跳过 {files.Length - count - errors.Count} 份，失败 {errors.Count} 份");
        if (errors.Count > 0) Dialog("未导入的文件", (w, p) => p.Children.Add(Para(string.Join("\n", errors))));
    }
    bool Join(Snapshot s, bool draw = true)
    {
        if (inExample) EndExample();
        bool mine = ReferenceEquals(s, local?.Data);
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
            multi = true; query = ""; view = 0; selected = "";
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
