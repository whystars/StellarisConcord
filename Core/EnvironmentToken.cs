// SPDX-License-Identifier: GPL-3.0-only
namespace SMT;

public static class EnvironmentToken
{
    public const string Revision = "SMT1";
    public static string Encode(string build, string key) => $"{Revision}.{build}.{key}";
    public static (string Build, string Key) Parse(string token)
    {
        var fields = token.Trim().Split('.');
        if (fields.Length != 3 || fields[1].Length is < 1 or > 20 || !fields[1].All(char.IsAsciiDigit) ||
            fields[2].Length != 64 || !fields[2].All(char.IsAsciiHexDigit))
            throw new InvalidDataException("请提供包含算法版本、Build 和完整指纹的比对记录");
        if (!fields[0].Equals(Revision, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("指纹版本不同，请使用同一版本的 SMT 重新校验。");
        return (fields[1], fields[2].ToUpperInvariant());
    }

    public static (bool? Match, string Message) Compare(string input, string build, string key)
    {
        try
        {
            var peer = Parse(input);
            if (build != peer.Build) return (null, $"游戏版本不同。本机 Build {build}，队友 {peer.Build}。请先核对 Steam 版本和测试分支。");
            return peer.Key == key ? (true, "指纹一致，可以先启动游戏。") : (false, "指纹不同。交换 .smt 报告，查看哪些生效文件有差异。");
        }
        catch (InvalidDataException e) { return (null, e.Message); }
    }

    public static string? KeyFor(Snapshot s)
    {
        if (s.EnvironmentToken == null || !s.CompleteList || !s.OrderKnown) return null;
        try
        {
            var peer = Parse(s.EnvironmentToken);
            return peer.Build == s.Build ? peer.Key : null;
        }
        catch (InvalidDataException) { return null; }
    }
    public static (bool? Match, string Text) Summarize(IReadOnlyList<Snapshot> party)
    {
        if (party.Count < 2) return (null, "");
        if (party.Select(p => p.Build).Distinct().Count() > 1) return (null, "Build 不同，指纹不可比");
        var keys = party.Select(KeyFor).ToArray();
        if (keys.Any(k => k == null)) return (null, "部分报告缺少可比指纹");
        int n = keys.Distinct().Count();
        return n == 1 ? (true, "环境指纹一致") : (false, $"环境指纹分为 {n} 组");
    }
}
