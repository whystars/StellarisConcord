// SPDX-License-Identifier: GPL-3.0-only
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SMT;

public static class Fingerprint
{
    public const string Scheme = "SMT1-ordinal-sha256";
    record Item(long Length, long Ticks, string Digest);
    record CacheEntry(string? EffectiveDigest, Dictionary<string, Item> Items);

    static Dictionary<string, Item> Cache(string? path, string? effectiveDigest)
    {
        if (path == null || !File.Exists(path)) return [];
        try
        {
            var previous = JsonSerializer.Deserialize<CacheEntry>(File.ReadAllBytes(path));
            // Fresh effective contents outrank file timestamps, including restored timestamps.
            if (previous?.Items != null && previous.EffectiveDigest == effectiveDigest) return previous.Items;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
        return [];
    }

    readonly record struct SourceFile(string Path, long Length, long Ticks);

    static SourceFile[] Files(string dir, CancellationToken token)
    {
        List<SourceFile> paths = [];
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
                else if (entry is FileInfo file)
                    paths.Add(new(Path.GetRelativePath(dir, file.FullName).Replace('\\', '/'),
                        file.Length, file.LastWriteTimeUtc.Ticks));
            }
        }
        paths.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
        return paths.ToArray();
    }

    public static Scan Run(Scan scan, string? folder, HashSet<string>? only, bool force, IProgress<string>? progress, CancellationToken cancel)
    {
        var data = scan.Data.WithoutEnvironment();
        var mods = data.Mods;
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
                var effective = scan.Data.Mods[i].Effective?.Digest;
                var old = force ? [] : Cache(path, effective);
                var files = Files(dir, cancel);
                var next = new Dictionary<string, Item>(files.Length);
                if (files.Length == 0) throw new IOException();
                long bytes = 0; int reused = 0;
                using var tree = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                byte[]? buffer = null;
                foreach (var (relative, size, time) in files)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (next.Count % 128 == 0) progress?.Report($"{completed}/{targets.Length} 个 Mod   ·   {m.Name}   {next.Count}/{files.Length} 文件");
                    string hash;
                    if (old.TryGetValue(relative, out var item) && item != null && item.Length == size && item.Ticks == time && item.Digest is { Length: 64 } && item.Digest.All(char.IsAsciiHexDigit))
                    {
                        hash = item.Digest; reused++;
                    }
                    else
                    {
                        cancel.ThrowIfCancellationRequested();
                        buffer ??= new byte[128 * 1024];
                        using var input = File.OpenRead(Path.Combine(dir, relative));
                        int n;
                        while ((n = input.Read(buffer)) > 0) { cancel.ThrowIfCancellationRequested(); h.AppendData(buffer, 0, n); }
                        hash = Convert.ToHexString(h.GetHashAndReset());
                    }
                    next[relative] = new(size, time, hash);
                    tree.AppendData(Encoding.UTF8.GetBytes(FormattableString.Invariant($"{relative}|{size}|{hash}\n")));
                    bytes += size;
                }
                if (!files.SequenceEqual(Files(dir, cancel))) throw new IOException();
                cancel.ThrowIfCancellationRequested();
                mods[i] = m with { Algorithm = Scheme, Hash = Convert.ToHexString(tree.GetHashAndReset()), Files = files.Length, Bytes = bytes, Reused = reused };
                if (path != null && (force || reused != files.Length || old.Count != files.Length))
                {
                    var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(new CacheEntry(effective, next)));
                        cancel.ThrowIfCancellationRequested();
                        File.Move(temp, path, true);
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                    finally
                    {
                        try { File.Delete(temp); }
                        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                    }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                mods[i] = m with { Hash = "", Algorithm = "", Files = 0, Bytes = 0, Reused = 0, Warning = "文件变化、不可读、为空或含链接，未完成校验" };
            }
            Interlocked.Increment(ref completed);
        });
        cancel.ThrowIfCancellationRequested();
        return scan with { Data = data with { Time = DateTimeOffset.UtcNow } };
    }
}
