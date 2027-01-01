// SPDX-License-Identifier: GPL-3.0-only
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SMT;

public sealed record EnvironmentFingerprint(int BaseFiles, long BaseBytes, int ModFiles, long ModBytes,
    string Key, int Overlaps, int EmptyMods)
{
    public EffectiveFiles[] Layers { get; init; } = [];
    public string ManifestHash { get; init; } = "";

    // Record equality would compare the array reference, not the independently measured layers.
    public bool Equals(EnvironmentFingerprint? other) =>
        other != null && Key == other.Key && ManifestHash == other.ManifestHash &&
        BaseFiles == other.BaseFiles && BaseBytes == other.BaseBytes && ModFiles == other.ModFiles &&
        ModBytes == other.ModBytes && Overlaps == other.Overlaps && EmptyMods == other.EmptyMods &&
        Layers.SequenceEqual(other.Layers);

    public override int GetHashCode() => HashCode.Combine(Key, ManifestHash, BaseFiles, BaseBytes,
        ModFiles, ModBytes, Overlaps, EmptyMods);

    public Snapshot AttachTo(Snapshot snapshot)
    {
        if (Layers.Length != snapshot.Mods.Length + 1)
            throw new InvalidOperationException("指纹来源与播放集不一致，请重新校验。");
        return snapshot with
        {
            EnvironmentToken = EnvironmentToken.Encode(snapshot.Build, Key),
            ManifestHash = ManifestHash,
            GameFiles = Layers[0],
            Mods = snapshot.Mods.Select((mod, i) => mod with { Effective = Layers[i + 1] }).ToArray()
        };
    }

    sealed record Entry(int Layer, string Root, string Path, long Length, long Ticks);

    static string ReadDescriptor(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("暂不支持描述文件链接");
        var text = File.ReadAllText(path);
        if (Regex.IsMatch(text, @"(?im)^\s*(replace_path|archive)\s*="))
            throw new InvalidDataException("暂不支持目录替换或压缩包 Mod");
        return text;
    }

    // The launcher database can point to another copy with the same Steam ID.
    public static void CheckReferences(string profile, IReadOnlyList<string> mods, CancellationToken ct = default)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(profile, "dlc_load.json")));
        if (!doc.RootElement.TryGetProperty("enabled_mods", out var refs) ||
            refs.ValueKind != JsonValueKind.Array || refs.GetArrayLength() != mods.Count)
            throw new InvalidDataException("游戏加载清单和本次扫描数量不同");
        for (int i = 0; i < mods.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var reference = refs[i].GetString()?.Replace('\\', '/') ?? "";
            if (!Regex.IsMatch(reference, @"(?i)^mod/[^/:]+\.mod\z") || reference.Contains(".."))
                throw new InvalidDataException($"第 {i + 1} 项没有可验证的 Mod 引用");
            var text = ReadDescriptor(Path.Combine(profile, reference));
            var paths = Regex.Matches(text, @"(?im)^\s*path\s*=\s*""([^""\r\n]+)""");
            static string Root(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            if (paths.Count != 1 || !string.Equals(Root(Path.Combine(profile, paths[0].Groups[1].Value)),
                Root(mods[i]), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"第 {i + 1} 项的启动器目录与游戏实际引用不一致或不明确");
        }
    }

    // Only interpret the simple recursive directory declarations seen on this installation.
    static Dictionary<string, HashSet<string>> Parse(string manifest)
    {
        var lines = manifest.Split(['\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var rules = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        if (lines.Length == 0 || lines.Length % 4 != 0) throw new InvalidDataException("清单为空或不完整");
        for (int i = 0; i < lines.Length; i += 4)
        {
            var name = Regex.Match(lines[i + 1], @"^name\s*=\s*([A-Za-z0-9_]+)$");
            var ext = Regex.Match(lines[i + 3], @"^file_extension\s*=\s*(\.[A-Za-z0-9_]+)$");
            if (lines[i] != "directory" || !name.Success || !ext.Success ||
                !Regex.IsMatch(lines[i + 2], @"^sub_directories\s*=\s*yes$"))
                throw new InvalidDataException("暂不支持当前游戏的校验清单规则，请核对游戏版本。");
            var dir = name.Groups[1].Value;
            if (!rules.TryGetValue(dir, out var set)) rules.Add(dir, set = new(StringComparer.OrdinalIgnoreCase));
            set.Add(ext.Groups[1].Value);
        }
        return rules;
    }

    static List<Entry> Inventory(string[] roots, Dictionary<string, HashSet<string>> rules, CancellationToken ct)
    {
        var items = new List<Entry>();
        for (var i = 0; i < roots.Length; ++i)
        {
            var root = roots[i];
            ct.ThrowIfCancellationRequested();
            if ((File.GetAttributes(root) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != FileAttributes.Directory)
                throw new IOException("根目录不可用或为链接");
            if (i > 0) ReadDescriptor(Path.Combine(root, "descriptor.mod"));
            foreach (var (dir, extensions) in rules)
            {
                var folder = new DirectoryInfo(Path.Combine(root, dir));
                try { File.GetAttributes(folder.FullName); }
                catch (FileNotFoundException) when (i > 0) { continue; }
                catch (DirectoryNotFoundException) when (i > 0) { continue; }
                var pending = new Stack<DirectoryInfo>();
                pending.Push(folder);
                while (pending.TryPop(out var current))
                {
                    ct.ThrowIfCancellationRequested();
                    if ((current.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("清单目录为链接");
                    foreach (var f in current.EnumerateFileSystemInfos())
                    {
                        ct.ThrowIfCancellationRequested();
                        if (f is DirectoryInfo sub) pending.Push(sub);
                        else if (f is FileInfo file && extensions.Contains(file.Extension))
                        {
                            if ((file.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("候选文件为链接");
                            items.Add(new(i, root, Path.GetRelativePath(root, file.FullName).Replace('\\', '/'),
                                file.Length, file.LastWriteTimeUtc.Ticks));
                        }
                    }
                }
            }
        }
        return items.OrderBy(f => f.Layer).ThenBy(f => f.Path, StringComparer.Ordinal).ToList();
    }

    public static EnvironmentFingerprint Measure(string game, string build, IReadOnlyList<string> mods,
        CancellationToken ct = default, IProgress<(int Done, int Total)>? progress = null)
    {
        ct.ThrowIfCancellationRequested();
        if (!Exchange.SteamId(build)) throw new InvalidDataException("游戏 Build 未知");
        var path = Path.Combine(game, "checksum_manifest.txt");
        var manifest = File.ReadAllText(path);
        var rules = Parse(manifest);
        string[] roots = [game, .. mods];
        var files = Inventory(roots, rules, ct);
        if (files.Count == 0 || files[0].Layer != 0) throw new InvalidDataException("未找到本体候选文件");
        // A reproducible key for comparing experiments. Never truncate it to an in-game code.
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Add(string s) => hash.AppendData(Encoding.UTF8.GetBytes(s + "\0"));
        Add(EnvironmentToken.Revision);
        Add(build);
        Add(manifest);
        // Build 27144646, tested with identical relative paths in two loose-file mods.
        // Preserve physical counts for diagnostics, independent of the effective file set.
        var visible = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            if (visible.TryGetValue(file.Path, out var prior) && prior.Path != file.Path)
                throw new InvalidDataException("同一路径存在大小写差异，暂不能判断覆盖关系");
            visible[file.Path] = file;
        }
        // Read each effective file once. The overall key deliberately excludes the source
        // layer so redistributing identical files among mods cannot change it.
        var sources = roots.Select(_ => new List<(byte[] Path, byte[] Hash)>()).ToArray();
        var buffer = new byte[128 * 1024];
        using var content = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int done = 0;
        foreach (var f in visible.Values.OrderBy(f => f.Path, StringComparer.Ordinal))
        {
            if (done % 128 == 0) progress?.Report((done, visible.Count));
            ct.ThrowIfCancellationRequested();
            byte[] name = Encoding.UTF8.GetBytes(f.Path + "\0");
            using var input = File.OpenRead(Path.Combine(f.Root, f.Path));
            int n;
            while ((n = input.Read(buffer)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                content.AppendData(buffer, 0, n);
            }
            var digest = content.GetHashAndReset();
            hash.AppendData(name);
            hash.AppendData(digest);
            sources[f.Layer].Add((name, digest));
            done++;
        }
        progress?.Report((done, visible.Count));
        using var scope = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var layers = new EffectiveFiles[roots.Length];
        for (int i = 0; i < sources.Length; i++)
        {
            ct.ThrowIfCancellationRequested();
            foreach (var entry in sources[i])
            {
                scope.AppendData(entry.Path);
                content.AppendData(entry.Path);
                content.AppendData(entry.Hash);
            }
            layers[i] = new(sources[i].Count, Convert.ToHexString(scope.GetHashAndReset()),
                Convert.ToHexString(content.GetHashAndReset()));
        }
        if (!files.SequenceEqual(Inventory(roots, rules, ct)) || manifest != File.ReadAllText(path))
            throw new IOException("扫描期间文件发生变化，请重试");
        ct.ThrowIfCancellationRequested();
        var vanilla = files.Where(f => f.Layer == 0).ToArray();
        var present = files.Where(f => f.Layer > 0).Select(f => f.Layer).Distinct().Count();
        return new(vanilla.Length, vanilla.Sum(f => f.Length), files.Count - vanilla.Length,
            files.Where(f => f.Layer != 0).Sum(f => f.Length), Convert.ToHexString(hash.GetHashAndReset()),
            files.Count - visible.Count, mods.Count - present)
        {
            Layers = layers,
            ManifestHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(manifest)))
        };
    }
}
