// SPDX-License-Identifier: GPL-3.0-only
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Concord;

public static class Fingerprint
{
    public const string Scheme = "SC1-ordinal-sha256";
    record Item(long Length, long Ticks, string Digest);
    static Dictionary<string, Item> Cache(string? path)
    {
        if (path != null && File.Exists(path))
            try { return JsonSerializer.Deserialize<Dictionary<string, Item>>(File.ReadAllText(path)) ?? []; }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
        return [];
    }

    static string[] Files(string dir, CancellationToken token)
    {
        List<string> paths = [];
        var stack = new Stack<string>(); stack.Push(dir);
        while (stack.TryPop(out var path))
        {
            token.ThrowIfCancellationRequested();
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("链接目录");
            foreach (var entry in new DirectoryInfo(path).EnumerateFileSystemInfos())
            {
                token.ThrowIfCancellationRequested();
                if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("链接文件");
                if (entry is DirectoryInfo) stack.Push(entry.FullName);
                else paths.Add(Path.GetRelativePath(dir, entry.FullName).Replace('\\', '/'));
            }
        }
        paths.Sort(StringComparer.Ordinal);
        return paths.ToArray();
    }

    public static Scan Run(Scan scan, string? folder, HashSet<string>? only, bool force, IProgress<string>? progress, CancellationToken cancel)
    {
        var mods = scan.Data.Mods.ToArray();
        var targets = Enumerable.Range(0, mods.Length).Where(i => only == null || only.Contains(mods[i].Id)).ToArray();
        int completed = 0;
        Parallel.ForEach(targets, new ParallelOptions { MaxDegreeOfParallelism = 2, CancellationToken = cancel }, i =>
        {
            var m = mods[i];
            try
            {
                var dir = scan.Directories[m.Id];
                if (!Directory.Exists(dir)) throw new IOException();
                var key = string.Join("|", Scheme, Environment.MachineName, dir, m.Batch);
                var path = folder == null ? null : Path.Combine(folder, "cache", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))) + ".json");
                var old = force ? [] : Cache(path);
                var next = new Dictionary<string, Item>();
                var files = Files(dir, cancel);
                if (files.Length == 0) throw new IOException();
                long bytes = 0; int reused = 0;
                using var tree = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[128 * 1024];
                foreach (string relative in files)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (next.Count % 128 == 0) progress?.Report($"{completed}/{targets.Length} 个 Mod   ·   {m.Name}   {next.Count}/{files.Length} 文件");
                    var info = new FileInfo(Path.Combine(dir, relative));
                    var size = info.Length; var time = info.LastWriteTimeUtc.Ticks;
                    string hash;
                    if (old.TryGetValue(relative, out var item) && item != null && item.Length == size && item.Ticks == time && item.Digest is { Length: 64 } && item.Digest.All(char.IsAsciiHexDigit))
                    {
                        hash = item.Digest; reused++;
                    }
                    else
                    {
                        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                        using var input = info.OpenRead();
                        int n;
                        while ((n = input.Read(buffer)) > 0) { cancel.ThrowIfCancellationRequested(); h.AppendData(buffer, 0, n); }
                        hash = Convert.ToHexString(h.GetHashAndReset());
                    }
                    next[relative] = new(size, time, hash);
                    tree.AppendData(Encoding.UTF8.GetBytes(FormattableString.Invariant($"{relative}|{size}|{hash}\n")));
                    bytes += size;
                }
                if (!files.SequenceEqual(Files(dir, cancel))) throw new IOException();
                foreach (var (keyPath, value) in next)
                {
                    var f = new FileInfo(Path.Combine(dir, keyPath));
                    if (f.Length != value.Length || f.LastWriteTimeUtc.Ticks != value.Ticks) throw new IOException();
                }
                cancel.ThrowIfCancellationRequested();
                mods[i] = m with { Algorithm = Scheme, Hash = Convert.ToHexString(tree.GetHashAndReset()), Files = files.Length, Bytes = bytes, Reused = reused };
                if (path != null)
                {
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(next));
                        File.Move(path + ".tmp", path, true);
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                mods[i] = m with { Hash = "", Algorithm = "", Files = 0, Bytes = 0, Reused = 0, Warning = "文件变化、不可读、为空或含链接，未完成校验" };
            }
            Interlocked.Increment(ref completed);
        });
        cancel.ThrowIfCancellationRequested();
        return scan with { Data = scan.Data with { Mods = mods, Time = DateTimeOffset.UtcNow } };
    }
}
