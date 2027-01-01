// SPDX-License-Identifier: GPL-3.0-only
namespace SMT;

public sealed record HistoryChange(string Id, string Name, string Reason, string Before, string After);
public sealed record HistoryComparison(Snapshot Earlier, Snapshot Later, IReadOnlyList<HistoryChange> Changes, string[] Limits)
{
    public static HistoryComparison Between(Snapshot first, Snapshot second)
    {
        var (old, current) = first.Time <= second.Time ? (first, second) : (second, first);
        List<HistoryChange> changes = [];
        List<string> limits = [];
        static string Short(string? hash) => hash is { Length: >= 12 } ? hash[..12] : "未记录";
        static string Value(string value) => value == "" ? "未记录" : value;
        static string Files(EffectiveFiles files) => $"{files.Count} 个文件 · {Short(files.Digest)}";
        static bool ScopeChanged(EffectiveFiles a, EffectiveFiles b) => a.Scope != b.Scope || a.Count != b.Count;
        bool sameBuild = old.Build != "" && old.Build == current.Build;
        bool ordered = old.OrderKnown && current.OrderKnown;
        if (!old.CompleteList || !current.CompleteList) limits.Add("存在不完整的列表，仅显示可以确认的启用变化。");
        if (!ordered) limits.Add("缺少加载顺序，无法判断顺序变化。");
        if (old.Warning != "" && old.Warning == current.Warning) limits.Add("两次校验均有提示 · " + old.Warning);
        if (old.Build != current.Build) changes.Add(new("@build", "群星本体", "Steam Build", Value(old.Build), Value(current.Build)));
        if (old.Warning != current.Warning)
            changes.Add(new("@warning", "校验状态", "提示变化", Value(old.Warning), Value(current.Warning)));
        if (sameBuild && old.ManifestHash != null && current.ManifestHash != null && old.ManifestHash != current.ManifestHash)
            changes.Add(new("@manifest", "游戏校验清单", "清单变化", Short(old.ManifestHash), Short(current.ManifestHash)));
        if (sameBuild && old.GameFiles is { } gameA && current.GameFiles is { } gameB && gameA != gameB)
            changes.Add(new("@game", "群星本体", ScopeChanged(gameA, gameB) ? "生效范围变化" : "生效内容变化", Files(gameA), Files(gameB)));

        var before = old.Mods.ToDictionary(m => m.Id);
        var after = current.Mods.ToDictionary(m => m.Id);
        if (ordered)
        {
            var a = old.Mods.Where(m => after.ContainsKey(m.Id)).ToArray();
            var b = current.Mods.Where(m => before.ContainsKey(m.Id)).ToArray();
            int i = 0;
            while (i < a.Length && a[i].Id == b[i].Id) i++;
            if (i < a.Length)
                changes.Add(new("@order", "加载顺序", $"共同启用项从第 {i + 1} 项开始不同",
                    string.Join(" → ", a.Skip(i).Take(3).Select(m => m.Name)),
                    string.Join(" → ", b.Skip(i).Take(3).Select(m => m.Name))));
        }
        static string Describe(Mod m)
        {
            string date = m.Updated > 0 ? $"\n更新时间  {DateTimeOffset.FromUnixTimeSeconds(m.Updated).LocalDateTime:yyyy-MM-dd  HH:mm:ss}" : "";
            return $"版本 {Value(m.Version)} · 批次 {Value(m.Batch)}{date}";
        }
        bool partial = false;
        foreach (var m in current.Mods)
        {
            if (!before.TryGetValue(m.Id, out var prev))
            {
                if (old.CompleteList) changes.Add(new(m.Id, m.Name, "新增启用", "未启用", Describe(m)));
                continue;
            }
            List<string> labels = [], left = [], right = [];
            void Add(string label, string a, string b) { labels.Add(label); left.Add(a); right.Add(b); }
            if (sameBuild && prev.Effective is { } x && m.Effective is { } y && x != y)
                Add(ScopeChanged(x, y) ? "生效范围变化" : "生效内容变化", Files(x), Files(y));
            if (prev.Hash.Length > 0 && m.Hash.Length > 0 && prev.Algorithm != "" && prev.Algorithm == m.Algorithm)
            {
                if (prev.Hash != m.Hash) Add("完整文件变化", "深度 " + Short(prev.Hash), "深度 " + Short(m.Hash));
            }
            else if (prev.Hash != "" || m.Hash != "") partial = true;
            if (prev.Version != m.Version || prev.Batch != m.Batch || prev.Updated != m.Updated)
                Add(prev.Batch != m.Batch ? "安装批次变化" : prev.Version != m.Version ? "版本声明变化" : "更新时间变化", Describe(prev), Describe(m));
            if (prev.Supports != m.Supports) Add("适用版本变化", Value(prev.Supports), Value(m.Supports));
            if (prev.Warning != m.Warning) Add("提示变化", Value(prev.Warning), Value(m.Warning));
            if (labels.Count > 0) changes.Add(new(m.Id, m.Name, string.Join(" · ", labels), string.Join("\n", left), string.Join("\n", right)));
        }
        if (current.CompleteList)
            foreach (var m in old.Mods.Where(m => !after.ContainsKey(m.Id)))
                changes.Add(new(m.Id, m.Name, "不再启用", Describe(m), "未启用"));
        if (partial) limits.Add("两次深度校验的范围或算法不同，仅比较可核对的文件摘要。");
        return new(old, current, changes, limits.ToArray());
    }
}
