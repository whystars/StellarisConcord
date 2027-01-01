// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace SMT;

public partial class Main
{
    EnvironmentFingerprint? environment;
    string environmentNote = "";
    double seconds;
    Snapshot? measured;
    bool CanUse => !busy && environment != null && local?.Data == measured;
    static string GroupKey(string value) => string.Join("-", Enumerable.Range(0, 4).Select(i => value.Substring(i * 4, 4)));
    string Token => EnvironmentToken.Encode(measured!.Build, environment!.Key);
    void ClearEnvironment()
    {
        environment = null; measured = null; environmentNote = "";
        if (local?.Data.EnvironmentToken != null) local = local with { Data = local.Data.WithoutEnvironment() };
    }
    static readonly string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Paradox Interactive", "Stellaris");

    async Task CalculateEnvironment(Scan scan, CancellationToken stop)
    {
        ClearEnvironment();
        if (export != "" || scan.Conflict || Warnings(scan.Data) != "")
        {
            environmentNote = export != "" ? "手动播放集仅用于报告，切回当前播放集可计算指纹。" : Warnings(scan.Data);
            return;
        }
        var timer = Stopwatch.StartNew();
        var lib = prefs.Library;
        var progress = new Progress<(int Done, int Total)>(p =>
        {
            if (cancellation?.Token == stop && environment == null && !stop.IsCancellationRequested)
                Tell($"环境指纹    ·    已读取 {p.Done:N0} / {p.Total:N0} 个生效文件");
        });
        try
        {
            var result = await Task.Run(() =>
            {
                var mods = scan.Data.Mods.Select(m => scan.Directories[m.Id]).ToArray();
                EnvironmentFingerprint.CheckReferences(profile, mods, stop);
                var computed = EnvironmentFingerprint.Measure(Path.Combine(scan.Library, "steamapps", "common", "Stellaris"),
                    scan.Data.Build, mods, stop, progress);
                var after = Scanner.Read(scan.Data.Player, lib);
                scan.RequireSameInputs(after);
                if (Warnings(after.Data) != "") throw new IOException("校验期间安装记录有变化，请重新校验。");
                EnvironmentFingerprint.CheckReferences(profile, mods, stop);
                return computed;
            }, stop);
            stop.ThrowIfCancellationRequested();
            seconds = timer.Elapsed.TotalSeconds;
            measured = result.AttachTo(scan.Data);
            environment = result;
            local = scan with { Data = measured };
        }
        catch (InvalidDataException e) { environmentNote = e.Message; }
    }
    void PrintDetails()
    {
        if (!CanUse) return;
        var fp = environment!;
        Dialog("环境指纹", (w, p) =>
        {
            p.Children.Add(Para("首页展示前 16 位，实际核对使用完整数据。最终请以主菜单的四位校验码为准。", muted));
            var value = Input(Token); value.IsReadOnly = true; value.TextWrapping = TextWrapping.Wrap; value.FontFamily = NumericFont;
            p.Children.Add(value);
            p.Children.Add(M(Block(Col(Field("游戏本体", $"{fp.BaseFiles:N0} 个候选文件"), Field("Mod", $"{fp.ModFiles:N0} 个候选文件"), Field("同路径覆盖", $"{fp.Overlaps:N0} 次"), Field("未命中清单", $"{fp.EmptyMods} 个 Mod"))), 0, 15, 0, 10));
            p.Children.Add(Para($"按加载顺序处理同路径覆盖后，共 {fp.BaseFiles + fp.ModFiles - fp.Overlaps:N0} 个文件参与指纹。未命中清单的 Mod 仍可能已加载。", muted));
            p.Children.Add(Row(B("复制完整指纹", () => { Copy(Token); w.Close(); }, "primary", IconName.Copy), B("关闭", w.Close)));
        });
    }
    void VerifyPrint(string initial = "")
    {
        if (!CanUse) { Tell("本次环境指纹尚未生成，请先完成本机校验。"); return; }
        string build = measured!.Build, key = environment!.Key;
        bool compare = false, share = false;
        Dialog("核对环境指纹", (w, p) =>
        {

            var input = Input(initial); input.TextWrapping = TextWrapping.Wrap; input.MaxLength = 120; input.FontFamily = NumericFont;
            input.MinHeight = 69;
            var result = Para("", muted); result.MinHeight = 44;
            void PasteKey()
            {
                try
                {
                    var raw = Clipboard.GetText().Trim();
                    if (raw.Length == 0 || raw.Length > input.MaxLength)
                    {
                        input.Text = ""; result.Foreground = amber; result.Text = "剪贴板中没有可用指纹。请让队友点击「复制指纹」。"; return;
                    }
                    input.Text = raw;
                }
                catch (Exception) { input.Text = ""; result.Foreground = amber; result.Text = "暂时无法读取剪贴板，请重试。"; }
            }
            p.Children.Add(M(Sides(T("队友发来的完整指纹", 15, fg, true), B("从剪贴板粘贴", PasteKey, "link", IconName.Paste)), 0, -5, 0, 7));
            p.Children.Add(input);
            var mine = T("本机    " + GroupKey(key), 17, fg, true, true);
            mine.Margin = new Thickness(0, 0, 0, 7);
            var peer = T("", 17, muted, true, true);
            var sample = Block(Col(mine, peer)); p.Children.Add(M(sample, 0, 17, 0, 8));
            p.Children.Add(result);
            var more = Row(B("复制详细报告", () => { share = true; w.Close(); }, "primary", IconName.Copy),
                         B("去多人对比", () => { compare = true; w.Close(); }, "", IconName.Players), B("关闭", w.Close, "plain"));
            var close = Row(B("关闭", w.Close));
            p.Children.Add(more); p.Children.Add(close);
            void Show()
            {
                var t = input.Text.Trim();
                var check = EnvironmentToken.Compare(t, build, key);
                result.Text = t == "" ? "复制时会附上游戏和算法版本。请粘贴完整数据，手动输入前 16 位无法核对。" : check.Message;
                result.Foreground = t == "" ? muted : check.Match == true ? accent : amber;
                peer.Foreground = !check.Match.HasValue ? muted : check.Match == true ? accent : amber;
                peer.Text = check.Match.HasValue ? "队友    " + GroupKey(EnvironmentToken.Parse(t).Key) : "队友    等待指纹";
                if (check.Match == false && GroupKey(EnvironmentToken.Parse(t).Key) == GroupKey(key)) result.Text = "前 16 位相同，完整指纹不同。建议交换报告核对。";
                more.Visibility = check.Match == false ? Visibility.Visible : Visibility.Collapsed;
                close.Visibility = check.Match == false ? Visibility.Collapsed : Visibility.Visible;
            }
            Show(); input.TextChanged += (_, _) => Show();
            w.ContentRendered += (_, _) => { input.Focus(); input.SelectAll(); };
        });
        if (compare) { if (inExample) EndExample(); Switch(true); if (local != null && EnsureName()) Join(local.Data); }
        if (share) Share(false);
    }
    async Task PasteAny()
    {
        try
        {
            var t = Clipboard.GetText().Trim();
            if (t.Length < 130 && t.Contains('.') && !t.Contains(':') && !t.StartsWith('{')) VerifyPrint(t);
            else await Paste();
        }
        catch (Exception) { Tell("暂时无法读取剪贴板，请重试。"); }
    }
}
