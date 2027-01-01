// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;

namespace SMT;

public partial class Main
{
    bool inExample;
    static Snapshot[] Examples()
    {
        string[] mods = ["Orbital Archive","恒星基地扩展","Deep Space Signals","繁星之间 · 中文界面增强",
            "行星地貌与气候","边境哨站改良","星海之路 · 舰队指挥扩展","星门远征","环世界重建计划","星云观测站","星际航道","恒星图谱"];
        static string Sample(string seed) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(seed)));
        var a = new Snapshot("星野", "星海远征", "27144646", mods.Select((name, i) =>
            new Mod((2000000000 + i).ToString(), name)
            {
                Effective = new(18 + i, Sample($"paths-{i}"), Sample($"files-{i}")),
                Version = i % 3 == 0 ? "4.6.2" : "1.0." + i,
                Updated = 1797292800 - i * 93450,
                Batch = (12714464690123346789UL + (ulong)i).ToString()
            }).ToArray())
        {
            Source = "四人示例",
            GameFiles = new(2354, Sample("base-paths"), Sample("base")),
            ManifestHash = Sample("manifest"),
            Time = DateTimeOffset.Parse("2026-12-19T20:32:00+08:00"),
            EnvironmentToken = EnvironmentToken.Encode("27144646", "71DB96CF6423E810B9CDD921E8E22A610E3024ACC6F1594542F4297B7DD9AFF0")
        };
        var old = a.Mods[0] with
        {
            Batch = "997001122433885512", Updated = a.Mods[0].Updated - 86400,
            Effective = a.Mods[0].Effective! with { Digest = Sample("older") }
        };
        var other = a with
        {
            Player = "林深",
            EnvironmentToken = EnvironmentToken.Encode(a.Build, "4A3EB9602F88C31663CE260A077982A8B4D01164810B229695ACDCE97A062132"),
            Mods = [old, .. a.Mods.Skip(2)]
        };
        return [a, a with { Player = "白夜" }, a with { Player = "阿澈" }, other];
    }
    void UseExample()
    {
        if (roster.Items.Count != 0) return;
        lastLocalName = ""; inExample = true;
        foreach (var s in Examples()) roster.Add(s);
        view = 0; selected = ""; query = "";
        Tell("四人示例    ·    玩家、Mod 和安装记录均为虚构");
        Draw(true);
    }
    void EndExample()
    {
        if (!inExample) return;
        inExample = false; roster.Clear(); view = 0; selected = ""; query = "";
        Tell("已退出示例"); Draw(true);
    }
    void PlayerSheet(Snapshot s)
    {
        Dialog("玩家报告", (w, p) =>
        {
            var name = T(s.Player, 20, fg, true); name.TextWrapping = TextWrapping.Wrap;
            p.Children.Add(M(name, 0, 0, 0, 12));
            var key = EnvironmentToken.KeyFor(s);
            p.Children.Add(Block(Col(Field("播放集", s.Playset), Field("Steam Build", s.Build, true),
                Field("启用数量", $"{s.Mods.Length} 个 Mod"), Field("环境指纹", key == null ? "无可比指纹" : GroupKey(key), true), Field("校验时间", s.Time.LocalDateTime.ToString("g")))));
            p.Children.Add(M(Label("处理建议"), 0, 21, 0, 10));
            int n = 0;
            foreach (var issue in issues)
                foreach (var advice in issue.Actions.Where(a => a.Player == s.Player))
                {
                    p.Children.Add(M(T(issue.Name, 15, fg, true), 0, 6)); p.Children.Add(Para(advice.Action, amber)); n++;
                }
            foreach (var issue in SharedChecks(issues, s.Player))
            {
                p.Children.Add(Para($"{issue.Name}　{issue.Reason}。{issue.Detail}", amber));
                n++;
            }
            if (n == 0) p.Children.Add(Para(issues.Count == 0 && EnvironmentToken.Summarize(roster.Items).Match == false ?
                "请做深度校验并核对游戏本体文件。" : "当前没有单独针对这位玩家的处理建议。", muted));
            p.Children.Add(M(Row(B("复制处理清单", () => { Copy(Report(s.Player)); w.Close(); }, "primary", IconName.Copy),
                B("关闭", w.Close, "plain")), 0, 19));
        }, 540);
    }
}
