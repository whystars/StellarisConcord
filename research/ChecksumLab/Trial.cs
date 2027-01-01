// SPDX-License-Identifier: GPL-3.0-only
namespace SMT.Lab;

// Counts are conditioned on the tool's decision, not the subsequent game code.
public sealed record Agreement(long SameBoth, long SameKeyDifferentCode, long SameCodeDifferentKey, long DifferentBoth)
{
    public long EqualKeys => SameBoth + SameKeyDifferentCode;
    public long UnequalKeys => DifferentBoth + SameCodeDifferentKey;
    public long Pairs => EqualKeys + UnequalKeys;
    public decimal? MatchRate => EqualKeys == 0 ? null : (decimal)SameBoth / EqualKeys;
    public bool SameMeetsTarget => MatchRate >= 0.99m;
    public bool HasCounterexample => SameCodeDifferentKey != 0;
    public bool ExactOnSample => EqualKeys > 0 && UnequalKeys > 0 && !HasCounterexample && SameKeyDifferentCode == 0;

    public string Summary()
    {
        var same = EqualKeys == 0 ? "同码暂无样本" :
            $"工具同码，游戏同码 {SameBoth}/{EqualKeys}（{MatchRate:P2}），漏报 {SameKeyDifferentCode} 对";
        var diff = UnequalKeys == 0 ? "异码暂无样本" :
            $"工具异码，游戏异码 {DifferentBoth}/{UnequalKeys}，误报 {SameCodeDifferentKey} 对";
        var verdict = HasCounterexample || SameKeyDifferentCode > 0 ? "存在反例，未达双向一致" :
            ExactOnSample ? "仅在这些样本中双向一致" : "样本不足，无法检查双向一致";
        var target = HasCounterexample || (EqualKeys > 0 && !SameMeetsTarget) ? "样本未达最低要求" :
            EqualKeys == 0 || UnequalKeys == 0 ? "最低要求缺少一侧样本" : "样本内同码一致率达到 99% 且没有误报";
        return $"{same}\n{diff}\n{target}。{verdict}。";
    }
}
public sealed record Observation(string Build, string Key, string Code, DateTimeOffset? Start, DateTimeOffset? End,
    string? Round = null, Guid Run = default)
{
    // No absolute paths, session timestamps, mod list or player identity are shared.
    public string Export() => Round == null ? throw new InvalidDataException("回放记录不能作为新验证") :
        $"{EnvironmentToken.Encode(Build, Key)}.{Round}.{Run:N}.{Code}";

    public static Observation Parse(string text)
    {
        var fields = text.Trim().Split('.');
        if (fields.Length != 6 || !Guid.TryParseExact(fields[4], "N", out var run) || run == Guid.Empty ||
            fields[5].Length != 4 || !fields[5].All(char.IsAsciiHexDigit))
            throw new InvalidDataException("验证记录不完整");
        var (build, key) = EnvironmentToken.Parse(string.Join('.', fields[..3]));
        return new(build, key, fields[5].ToLowerInvariant(), null, null, Trial.RoundId(fields[3]), run);
    }
}

public sealed record Trial(string Build, string Key, DateTimeOffset Start, string? Round = null, Guid Run = default)
{
    internal static string RoundId(string value) => value.Length is >= 1 and <= 24 &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') ? value.ToUpperInvariant() :
        throw new InvalidDataException("轮次请用 1 到 24 个英文字母、数字或短横线");

    public Trial ForPair(string round) => this with { Round = RoundId(round), Run = Guid.NewGuid() };

    public Observation Observe(string build, string key, string code)
    {
        var now = DateTimeOffset.UtcNow;
        if (Build != build || Key != key) throw new InvalidDataException("启动前后 Build 或候选文件不同，未配对");
        if (Start > now || now - Start > TimeSpan.FromHours(2)) throw new InvalidDataException("本轮记录已过期，请重新开始");
        if (code.Length != 4 || !code.All(char.IsAsciiHexDigit)) throw new InvalidDataException("请输入主菜单显示的四位十六进制码");
        return new(build, key, code.ToLowerInvariant(), Start, now, Round, Run);
    }

    public static Agreement Compare(IReadOnlyList<Observation> samples)
    {
        static long Pairs<T>(IEnumerable<IGrouping<T, Observation>> groups) =>
            groups.Select(g => g.LongCount()).Sum(n => n * (n - 1) / 2);
        var both = Pairs(samples.GroupBy(s => (s.Build, s.Key, s.Code)));
        var sameCode = Pairs(samples.GroupBy(s => (s.Build, s.Code)));
        var sameKey = Pairs(samples.GroupBy(s => (s.Build, s.Key)));
        return new(both, sameKey - both, sameCode - both,
            Pairs(samples.GroupBy(s => s.Build)) - sameCode - sameKey + both);
    }

    // Only predeclared pairs count toward the rate. Any observed contradiction
    // can still invalidate this particular comparison, including a replay.
    public static string? Conflict(IReadOnlyList<Observation> samples, string build, string left, string right)
    {
        var seen = samples.Where(s => s.Build == build).ToLookup(s => s.Key, s => s.Code);
        if (left == right)
            return seen[left].Distinct().Skip(1).Any() ? "漏报" : null;
        return seen[left].Intersect(seen[right]).Any() ? "误报" : null;
    }
}
