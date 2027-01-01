// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

namespace SMT;

public partial class Main
{
    MessageBoxResult Confirm(string title, string message, string accept, string? alternative = null, Inspector? owner = null)
    {
        var result = MessageBoxResult.Cancel;
        Dialog(title, (w, p) =>
        {
            p.Children.Add(Para(message));
            var controls = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            void Choose(MessageBoxResult choice) { result = choice; w.Close(); }
            controls.Children.Add(B(accept, () => Choose(MessageBoxResult.Yes), "primary"));
            if (alternative != null) controls.Children.Add(B(alternative, () => Choose(MessageBoxResult.No)));
            controls.Children.Add(B("取消", w.Close, "plain"));
            p.Children.Add(controls);
        }, 560, owner);
        return result;
    }

    string? Ask(string label, string current)
    {
        string? result = null;
        Dialog(label, (w, p) =>
        {
            p.Children.Add(Para("此昵称只用于校验报告。要修改游戏中的名字，请打开「联机昵称」。"));
            var input = Input(current); input.MaxLength = 24; input.Margin = new Thickness(0, 10, 0, 14);
            p.Children.Add(input);
            var ok = B("确定", () => { if (!string.IsNullOrWhiteSpace(input.Text)) { result = input.Text.Trim(); w.Close(); } }, "primary");
            ok.IsDefault = true; p.Children.Add(Row(ok, B("取消", w.Close)));
            w.ContentRendered += (_, _) => { input.Focus(); input.SelectAll(); };
        }, 430);
        return result;
    }
    void EditName()
    {
        if (busy) return;
        var name = Ask("报告昵称", prefs.Player);
        if (name == null || name == prefs.Player) return;
        var old = roster.Items.FirstOrDefault(s => s.Player == lastLocalName);
        if (old != null) { roster.Remove(old); lastLocalName = ""; }
        prefs.Player = name; SavePrefs();
        if (local != null)
        {
            bool valid = CanUse;
            local = local with { Data = local.Data with { Player = name } };
            if (valid) measured = local.Data;
        }
        Draw();
    }
    bool EnsureName() { if (prefs.Player == "") EditName(); return prefs.Player != ""; }
    void About()
    {
        Dialog("关于群星联机工具箱", (w, p) =>
        {
            var crest = BrandMark(68);
            crest.ToolTip = prefs.Blessings ? "查阅机械修会维护手册" : null;
            var quote = Para("Stellaris Multiplayer Toolkit", accent); quote.MaxWidth = 340;
            if (prefs.Blessings) Click(crest, () => quote.Text = "技术神甫手册，第七页    重启。\n前六页为祷文。");
            p.Children.Add(M(Block(Row(crest, M(Col(T("SMT", 26, fg, true), quote), 20))), 0, 0, 0, 14)); p.Children.Add(Para($"v{ProductVersion}    ·    GPL-3.0-only\n环境指纹用于启动前比对。最终以游戏主菜单校验码为准。", muted));
            p.Children.Add(M(Block(Col(Field("切换页面", "Ctrl + 1   /   Ctrl + 2"), Field("重新校验", "F5"), Field("搜索 / 清空", "Ctrl + F   /   Esc"), Field("本机列表", "↑ ↓ 移动，空格勾选，Enter 查看详情"), Field("翻页 / 首尾", "Page Up、Page Down   /   Home、End"), Field("粘贴报告或指纹", "Ctrl + V"))), 0, 9, 0, 18));
            p.Children.Add(B("查看开源许可", () =>
            {
                using var reader = new StreamReader(typeof(Main).Assembly.GetManifestResourceStream("GPL.txt")!);
                using var third = new StreamReader(typeof(Main).Assembly.GetManifestResourceStream("ThirdParty.txt")!);
                using var font = new StreamReader(typeof(Main).Assembly.GetManifestResourceStream("FontNotice.txt")!);
                using var ofl = new StreamReader(typeof(Main).Assembly.GetManifestResourceStream("FontLicense.txt")!);
                Dialog("GPL-3.0-only 与第三方声明", (sub, box) =>
                {
                    foreach (var document in new[] { font, ofl, reader, third })
                        box.Children.Add(Para(document.ReadToEnd()));
                }, 720);
            }));
        });
    }
    void Details(Mod m)
    {
        Dialog("Mod 详情", (w, p) =>
        {
            var heading = T(m.Name, 21, fg, true); heading.TextTrimming = TextTrimming.None; heading.TextWrapping = TextWrapping.Wrap;
            p.Children.Add(M(heading, 0, 2, 0, 5));
            p.Children.Add(M(T(m.Local ? "本地 Mod" : "Steam 创意工坊", 14, muted), 0, 0, 0, 23));
            p.Children.Add(Block(Col(Field("Mod 版本", Val(m.Version)), Field("支持游戏版本", Val(m.Supports)),
                Field("更新时间", Date(m.Updated), true), M(Rule(), 0, 7, 0, 7),
                Field("安装批次", Val(m.Batch, "未知"), true), Field(m.Local ? "本地标识" : "创意工坊 ID", m.Id, true))));
            if (m.Warning != "") p.Children.Add(Para(m.Warning, amber));
            p.Children.Add(M(T("文件校验", 16, fg, true), 0, 24, 0, 2));
            if (m.Effective is { } files)
                p.Children.Add(Para(files.Count > 0
                    ? $"参与环境指纹    {files.Count:N0} 个生效文件\n{files.Digest}"
                    : "当前没有文件参与环境指纹。可能未命中游戏清单，或被后续 Mod 覆盖。", muted));
            if (m.Hash != "") p.Children.Add(Para($"文件指纹　{m.Algorithm}　·　{m.Files:N0} 文件　·　复用 {m.Reused:N0}\n{m.Hash}", muted));
            else p.Children.Add(Para("尚未深度校验。对单个 Mod 校验后，可与队友逐项核对文件指纹。", muted));
            var bar = Row();
            if (!m.Local && !(multi && inExample)) bar.Children.Add(B("打开创意工坊", () => OpenWorkshop(m.Id), "link", IconName.External));
            if (!multi && !busy) bar.Children.Insert(0, B("校验此项", () => { w.Close(); _ = Deep([m.Id], false); }, "primary", IconName.Scan));
            p.Children.Add(M(bar, 0, 19));
        });
    }
    async void Online()
    {
        if (local == null || busy) return;
        var input = local.Data;
        if (Confirm("可选联网检查", "本次向 Steam 发送已启用的创意工坊 ID。不会发送昵称、路径或日志。公开更新时间仅作参考。", "查询更新") != MessageBoxResult.Yes) return;
        busy = true;
        using var cts = new CancellationTokenSource();
        cancellation = cts; Tell("正在查询 Steam 公开更新时间…"); Draw();
        Dictionary<string, long> dates;
        try { dates = await WorkshopUpdate.Query(input, cts.Token); }
        catch (Exception) { Tell(cts.IsCancellationRequested ? "已取消查询" : "未能核实公开信息，离线结论保持不变。"); return; }
        finally { busy = false; cancellation = null; Draw(); refreshOpenHistory?.Invoke(); }
        Tell($"已收到 {dates.Count} 项公开记录，离线结论保持不变。");
        Dialog("创意工坊更新 · 仅供参考", (w, p) =>
        {
            p.Children.Add(Para($"来源    Steam Workshop    ·    查询于 {DateTime.Now:g}。公开时间较晚不代表一定缺少更新。", muted));
            foreach (var m in input.Mods.Where(m => !m.Local).OrderByDescending(m => m.Updated > 0 && dates.GetValueOrDefault(m.Id) > m.Updated))
            {
                var t = dates.GetValueOrDefault(m.Id);
                bool newer = m.Updated > 0 && t > m.Updated;
                string label = newer ? "可能有更新" : m.Updated == 0 || t == 0 ? "无法确认" : "未发现更新线索";
                var text = Para($"{m.Name}    ·    {label}\n本地 {Date(m.Updated)}    公开 {Date(t)}", newer ? amber : fg);
                AddLine(p, Sides(text, B("创意工坊", () => OpenWorkshop(m.Id), "link")));
            }
        }, 760);
    }
    async void Recent()
    {
        if (local == null) return;
        var scan = local;
        try
        {
            var since = DateTime.Now.AddDays(-7);
            DateTime? success = await Task.Run(() => history?.LastSuccess()?.Data.Time.LocalDateTime);
            var records = await Task.Run(() => History.Recent(scan, since));
            Dialog("创意工坊更新记录", (w, p) =>
            {
                p.Children.Add(Para("仅列出当前启用项在 Steam 日志中的事件。发现更新的时间不代表实际安装完成时间。", muted));
                var summary = Para("", accent);
                var events = Para("");
                void Display(DateTime time, string[] changes)
                {
                    summary.Text = $"{time:g} 至今   ·   {changes.Length} 条日志事件";
                    events.Text = changes.Length == 0 ? "没有可用记录。日志有可能已被轮换。" : string.Join("\n\n", changes);
                }
                var controls = Row();
                void Choice(string label, DateTime from) => controls.Children.Add(B(label, async () =>
                {
                    controls.IsEnabled = false;
                    try { Display(from, await Task.Run(() => History.Recent(scan, from))); }
                    catch { summary.Text = "日志读取失败"; events.Text = ""; }
                    finally { controls.IsEnabled = true; }
                }));
                Choice("过去 24 小时", DateTime.Now.AddHours(-24)); Choice("近 7 天", since);
                Choice("近 30 天", DateTime.Now.AddDays(-30));
                if (success != null) Choice("上次成功联机以来", success.Value);
                p.Children.Add(controls); p.Children.Add(summary); p.Children.Add(events);
                Display(since, records);
            }, 740);
        }
        catch (Exception e) { Tell("日志不可用 · " + e.Message); }
    }
}
