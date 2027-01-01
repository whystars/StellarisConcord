// SPDX-License-Identifier: GPL-3.0-only
using SMT;
using SMT.Lab;
using System.Diagnostics;
using System.Text.Json;

if (args is ["--self-test"]) { Checks.Run(); return 0; }
if (args is ["--help"])
{
    Console.WriteLine("""
        ChecksumLab [--game DIR] [--profile DIR] [--repeat | --compare VALUE | --begin | --begin-pair ROUND | --observe XXXX]
        ChecksumLab --history | --import-pair RECORD | --self-test
        默认只读扫描。用 --compare 比较队友发来的完整结果。
        双方在游戏启动前各运行 --begin-pair 加同一轮次，在主菜单用 --observe 录入本次实际四位码。
        一方用 --import-pair 导入队友的验证记录。--history 查看配对结果。--begin 只用于回放。
        """);
    return 0;
}

var journal = new Journal(Path.Combine(AppContext.BaseDirectory, "Data"));
bool interactive = args.Length == 0 && !Console.IsInputRedirected && !Console.IsOutputRedirected;
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
try
{
    if (OperatingSystem.IsWindows()) Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
    string? profile = null, game = null, value = null;
    string mode = "";
    for (int i = 0; i < args.Length; i++)
    {
        string Next() => ++i < args.Length ? args[i] : throw new InvalidDataException("缺少参数，见 --help");
        switch (args[i])
        {
            case "--profile": profile = Path.GetFullPath(Next()); break;
            case "--game": game = Path.GetFullPath(Next()); break;
            case "--begin" or "--history" or "--repeat" or "--observe" or "--compare"
                or "--begin-pair" or "--import-pair" when mode == "":
                mode = args[i];
                if (mode is "--compare" or "--observe" or "--begin-pair" or "--import-pair") value = Next();
                break;
            default: throw new InvalidDataException("参数不正确，见 --help");
        }
    }
    if (mode == "--import-pair")
    {
        journal.Import(value!);
        Console.WriteLine("已完成本轮配对");
    }
    if (mode is not ("--history" or "--import-pair"))
    {
        (string Build, string Key)? peer = mode == "--compare" ? EnvironmentToken.Parse(value!) : null;
        var watch = Stopwatch.StartNew();
        var home = profile ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Paradox Interactive", "Stellaris");
        Scan Sources()
        {
            var current = Scanner.Read("Lab", home: home);
            if (current.Conflict || current.Data.Mods.Any(m => m.Warning != "") ||
                (profile == null && current.Data.Warning != ""))
                throw new InvalidDataException("启用列表有冲突、缺失或未交叉验证，请先核实来源");
            EnvironmentFingerprint.CheckReferences(home, current.Data.Mods.Select(m => current.Directories[m.Id]).ToArray());
            return current;
        }
        var scan = Sources();
        game ??= Path.Combine(scan.Library, "steamapps", "common", "Stellaris");
        var build = scan.Data.Build;
        string[] mods = scan.Data.Mods.Select(m => scan.Directories[m.Id]).ToArray();
        Console.WriteLine($"Steam Build {build} · {scan.Data.Source} · {mods.Length} 个 Mod · 定位 {watch.ElapsedMilliseconds} ms");
        EnvironmentFingerprint? result = null;
        int runs = mode == "--repeat" ? 3 : 1;
        for (int i = 1; i <= runs; ++i)
        {
            watch.Restart();
            var next = EnvironmentFingerprint.Measure(game, build, mods, stop.Token);
            Console.WriteLine($"第 {i} 次扫描 {watch.ElapsedMilliseconds} ms");
            if (result != null && next != result) throw new InvalidDataException("重复扫描结果变化，不生成稳定指纹");
            result = next;
        }
        var after = Sources();
        if (build != after.Data.Build || !scan.Data.Mods.SequenceEqual(after.Data.Mods) ||
            !mods.SequenceEqual(after.Data.Mods.Select(m => after.Directories[m.Id])))
            throw new InvalidDataException("启用项或安装记录正在变化，请重试");
        var r = result!;
        Console.WriteLine($"候选范围包含本体 {r.BaseFiles} 文件 / {r.BaseBytes:N0} 字节，Mod {r.ModFiles} 文件 / {r.ModBytes:N0} 字节");
        Console.WriteLine($"未命中清单的 Mod {r.EmptyMods} 个，同路径重复 {r.Overlaps} 次。实验按最后一份同路径文件计算。");
        stop.Token.ThrowIfCancellationRequested();
        Console.WriteLine($"启动前比对结果  {EnvironmentToken.Encode(build, r.Key)}");
        if (interactive)
        {
            Console.WriteLine("这是实验结果，仍需进游戏确认。粘贴队友的比对结果后按回车，直接回车退出。");
            var input = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(input)) { interactive = false; return 0; }
            peer = EnvironmentToken.Parse(input);
        }
        if (peer is { } other)
        {
            if (other.Build != build)
                throw new InvalidDataException($"Build 不同（本机 {build}，队友 {other.Build}），请先核对游戏版本");
            if (Trial.Conflict(journal.Read(), build, r.Key, other.Key) is string issue)
                throw new InvalidDataException($"这组比对在本机记录中出现过{issue}，无法判定。请核对游戏主菜单。");
            if (r.Key != other.Key)
            {
                Console.WriteLine("预检结果不同，请交换 .smt 详情核对版本、批次、覆盖顺序和文件内容。");
                return 2;
            }
            Console.WriteLine("预检结果相同，暂时不需要交换 Mod 详情。仍以游戏主菜单为准。");
        }
        if (mode is "--begin" or "--begin-pair")
        {
            var trial = new Trial(build, r.Key, DateTimeOffset.UtcNow);
            if (mode == "--begin-pair") trial = trial.ForPair(value!);
            journal.Begin(trial);
            Console.WriteLine($"已记录{(trial.Round == null ? "回放" : "验证轮次 " + trial.Round)}。启动后请用 --observe 录入本次主菜单实测值。");
        }
        if (mode == "--observe")
        {
            var observed = journal.Record(build, r.Key, value!);
            Console.WriteLine($"已记录主菜单实测 {observed.Code}");
            if (observed.Round != null) Console.WriteLine($"配对验证记录  {observed.Export()}");
        }
    }
    if (mode == "--history")
    {
        var replay = journal.Replay();
        var check = Trial.Compare(replay);
        Console.WriteLine($"回放 {replay.Length} 次，同 Build 可比 {check.Pairs} 对，不纳入新验证。");
        Console.WriteLine(check.Summary());
        foreach (var s in journal.Read().Where(s => s.Round != null && s.Start.HasValue))
            Console.WriteLine($"本机验证记录  {s.Export()}");
    }
    if (mode is "--history" or "--import-pair" or "--observe")
    {
        var validation = journal.Pairs();
        Console.WriteLine($"预先指定的配对验证已完成 {validation.Counts.Pairs} 对，另有 {validation.Incomplete} 对只收到一份。");
        Console.WriteLine(validation.Counts.Summary());
        foreach (var failure in validation.Failures) Console.WriteLine(failure);
        var audit = Trial.Compare(journal.Read());
        if (audit.HasCounterexample || audit.SameKeyDifferentCode > 0)
            Console.WriteLine($"所有记录交叉核查发现 {audit.SameCodeDifferentKey} 对误报、{audit.SameKeyDifferentCode} 对漏报。存在反例，不能认定双向一致。交叉核查不计入配对统计。");
        Console.WriteLine("样本统计不保证未测环境的结果。");
    }
    return 0;
}
catch (OperationCanceledException) { Console.Error.WriteLine("扫描已取消"); return 130; }
catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException
    or ArgumentException or JsonException or AmbiguousLibrary)
{
    Console.Error.WriteLine($"实验停止。{ex.Message}");
    return 1;
}
finally
{
    if (interactive) { Console.WriteLine("按回车退出。"); Console.ReadLine(); }
}
