// SPDX-License-Identifier: GPL-3.0-only
using System.Text.Json;

namespace SMT.Lab;

internal sealed class Journal(string folder)
{
    private sealed record Book(Trial? Pending, Observation[] Samples);
    private readonly string path = Path.Combine(folder, $"trials-{EnvironmentToken.Revision}.json");
    private Book Load() => File.Exists(path)
        ? JsonSerializer.Deserialize<Book>(File.ReadAllText(path)) ?? throw new InvalidDataException("实验记录不可读")
        : new(null, []);

    private void Write(Book book)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(book));
        File.Move(path + ".tmp", path, true);
    }

    public void Begin(Trial trial)
    {
        var book = Load();
        if (trial.Round != null) CheckSlot(book, trial.Round, trial.Build, trial.Run);
        Write(book with { Pending = trial });
    }

    public Observation Record(string build, string key, string code)
    {
        var book = Load();
        var trial = book.Pending ?? throw new InvalidDataException("请在启动游戏前运行 --begin");
        var sample = trial.Observe(build, key, code);
        if (trial.Round != null) CheckSlot(book, trial.Round, build, trial.Run);
        Write(new(null, [.. book.Samples, sample]));
        return sample;
    }

    private static void CheckSlot(Book book, string round, string build, Guid run)
    {
        var existing = book.Samples.Where(s => s.Round == round).ToArray();
        if (existing.Length >= 2) throw new InvalidDataException("本轮已完成，请使用新的轮次");
        if (existing.Any(s => s.Build != build)) throw new InvalidDataException("验证双方的 Build 不同");
        if (run == Guid.Empty || book.Samples.Any(s => s.Run == run))
            throw new InvalidDataException("不能重复使用同一次启动记录");
    }

    public void Import(string text)
    {
        var sample = Observation.Parse(text);
        var book = Load();
        CheckSlot(book, sample.Round!, sample.Build, sample.Run);
        if (!book.Samples.Any(s => s.Round == sample.Round && s.Start.HasValue))
            throw new InvalidDataException("请先在本机完成同一轮的主菜单记录");
        Write(book with { Samples = [.. book.Samples, sample] });
    }

    public Observation[] Read() => Load().Samples;
    public Observation[] Replay() => Read().Where(s => s.Round == null).ToArray();

    public (Agreement Counts, int Incomplete, List<string> Failures) Pairs()
    {
        long same = 0, missed = 0, falseAlarm = 0, different = 0;
        int incomplete = 0;
        List<string> failures = [];
        foreach (var round in Read().Where(s => s.Round != null).GroupBy(s => s.Round))
        {
            var pair = round.ToArray();
            if (pair.Length == 1) { incomplete++; continue; }
            if (pair.Length != 2 || pair[0].Build != pair[1].Build || pair[0].Run == pair[1].Run)
                throw new InvalidDataException("已有配对记录不合规");
            var a = pair[0]; var b = pair[1];
            bool equal = a.Key == b.Key, actual = a.Code == b.Code;
            if (equal && actual) same++;
            else if (!equal && !actual) different++;
            else
            {
                if (equal) missed++; else falseAlarm++;
                failures.Add($"{a.Round} · Build {a.Build} · {(equal ? "漏报" : "误报")} · 游戏码 {a.Code} / {b.Code}");
            }
        }
        return (new(same, missed, falseAlarm, different), incomplete, failures);
    }
}
