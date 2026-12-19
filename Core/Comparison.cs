// SPDX-License-Identifier: GPL-3.0-only
namespace Concord;

public static class Comparison
{
    public static List<Issue> Run(IReadOnlyList<Snapshot> party)
    {
        List<Issue> result = [];
        if (party.Count < 2) return result;
        if (party.Where(p => p.Build != "").Select(p => p.Build).Distinct().Count() > 1)
            result.Add(new("@game", "群星游戏版本", "Build 不同", [], string.Join("，", party.Select(p => $"{p.Player} · {(p.Build == "" ? "未知" : p.Build)}")) + "。请先核对 Steam 游戏版本和测试分支"));
        var index = party.Select(s => s.Mods.ToDictionary(m => m.Id)).ToArray();
        foreach (var mod in party.SelectMany(s => s.Mods).DistinctBy(m => m.Id))
        {
            var rows = party.Select((s, i) => (s, m: index[i].GetValueOrDefault(mod.Id))).ToArray();
            var present = rows.Where(r => r.m != null).Select(r => (r.s, m: r.m!)).ToArray();
            List<string> reasons = [], detail = [];
            List<Advice> actions = [];
            int yes = present.Length, no = rows.Count(r => r.m == null && r.s.CompleteList);
            if (no > 0 && !mod.Local)
            {
                reasons.Add("启用状态不同");
                var vote = Math.Max(yes, no) >= 2 && yes != no;
                detail.Add($"{(vote ? "多数推测" : "无明确多数")} · {yes}/{yes + no} 人启用，{party.Count - yes - no} 人未知");
                if (vote)
                    foreach (var (s, m) in rows.Where(x => x.m != null || x.s.CompleteList))
                        if ((m == null) == (yes > no))
                            actions.Add(new(s.Player, yes > no ? "多数推测，请核对是否漏开" : "多数推测，请核对是否多开"));
            }

            var comparable = present.Length > 1 && present.All(r => r.m.Hash != "" && r.m.Algorithm != "" && r.m.Algorithm == mod.Algorithm);
            var same = comparable && present.All(r => r.m.Hash == mod.Hash);
            if (comparable && !same)
            {
                reasons.Add("文件内容不同");
                detail.Add("请核对本地修改、残留文件及未完成的下载");
            }
            if (!comparable && present.Length > 1 && present.Any(r => r.m.Hash != ""))
            {
                reasons.Add("文件未核实");
                detail.Add("指纹覆盖范围或算法不一致，请对该 Mod 重新校验");
            }
            if (present.Select(r => r.m.Version).Where(v => v != "").Distinct().Count() > 1)
                reasons.Add("版本声明不同");
            if (present.Any(r => r.m.Warning != ""))
            {
                reasons.Add("本机异常");
                foreach (var (s, m) in present.Where(r => r.m.Warning != "")) actions.Add(new(s.Player, m.Warning));
            }
            if (mod.Local) { reasons.Add("本地 Mod"); detail.Add("请手动核对来源，未自动匹配同名项目"); }
            var batches = present.Where(r => r.m.Batch != "").GroupBy(r => r.m.Batch).ToArray();
            if (batches.Length > 1)
            {
                reasons.Add("安装批次不同");
                bool reliable = batches.All(g => g.All(r => r.m.Updated > 0) && g.Select(r => r.m.Updated).Distinct().Count() == 1);
                if (same) detail.Add("已核对的文件一致，无需仅因批次不同重新订阅");
                else if (reliable && batches.Select(g => g.First().m.Updated).Distinct().Count() == batches.Length)
                {
                    long latest = batches.Max(g => g.First().m.Updated);
                    foreach (var (s, m) in present.Where(r => r.m.Batch != "" && r.m.Updated < latest))
                        actions.Add(new(s.Player, "安装记录可能较早，请检查 Steam 更新"));
                }
                else detail.Add("更新时间不足或矛盾，无法判断新旧");
            }
            if (reasons.Count > 0) result.Add(new(mod.Id, mod.Name, string.Join("、", reasons), actions.ToArray(), string.Join("。", detail)));
        }
        CompareOrder(party, result);
        return result;
    }

    // 同一对玩家只比较共有 ID，保留第三人缺少的交集中的真实移动。
    private static void CompareOrder(IReadOnlyList<Snapshot> party, List<Issue> result)
    {
        var players = party.Where(s => s.OrderKnown).ToArray();
        if (players.Length < 2) return;
        var lists = players.Select(s => s.Mods.Where(m => !m.Local).Select(m => m.Id).ToArray()).ToArray();
        var sets = lists.Select(ids => ids.ToHashSet()).ToArray();
        var common = lists[0].Where(id => sets.All(set => set.Contains(id))).ToHashSet();
        var groups = players.Select((s, i) => (s, seq: string.Join(",", lists[i].Where(common.Contains)))).GroupBy(x => x.seq).OrderByDescending(g => g.Count()).ToArray();
        var names = players.SelectMany(s => s.Mods).DistinctBy(m => m.Id).ToDictionary(m => m.Id, m => m.Name);
        var changes = new List<string>();
        var seen = new HashSet<(string, string)>();
        for (int i = 0; i < players.Length; i++)
            for (int j = i + 1; j < players.Length; j++)
            {
                var a = lists[i].Where(sets[j].Contains).ToArray();
                var b = lists[j].Where(sets[i].Contains).ToArray();
                for (int k = 0; k < a.Length; k++)
                {
                    if (a[k] == b[k]) continue;
                    var key = string.CompareOrdinal(a[k], b[k]) < 0 ? (a[k], b[k]) : (b[k], a[k]);
                    if (seen.Add(key)) changes.Add($"{players[i].Player} 先加载 {names[a[k]]}，{players[j].Player} 先加载 {names[b[k]]}");
                    break;
                }
            }
        if (changes.Count == 0) return;
        Advice[] actions = [];
        if (groups.Length > 1 && groups[0].Count() * 2 > players.Length)
        {
            changes.Insert(0, $"多数推测 · {groups[0].Count()}/{players.Length} 人的共同项顺序一致");
            actions = groups.Skip(1).SelectMany(g => g).Select(r => new Advice(r.s.Player, "多数推测，请核对共同 Mod 的相对顺序")).ToArray();
        }
        result.Add(new("@order", "加载顺序", "共同 Mod 的相对顺序不同", actions, string.Join("。", changes)));
    }
}
