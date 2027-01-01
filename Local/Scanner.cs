// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace SMT;

public record Scan(Snapshot Data, Dictionary<string, string> Directories, string Library, string Steam, string ConflictText = "")
{
    public bool Conflict => ConflictText != "";

    public void RequireSameInputs(Scan other)
    {
        static (string, string, string, string, string, long, string) Identity(Mod m) =>
            (m.Id, m.Name, m.Version, m.Supports, m.Batch, m.Updated, m.Warning);
        if (Conflict || other.Conflict || Data.Build != other.Data.Build || Data.Source != other.Data.Source ||
            Data.Playset != other.Data.Playset || Data.Warning != other.Data.Warning ||
            !string.Equals(Library, other.Library, StringComparison.OrdinalIgnoreCase) ||
            !Data.Mods.Select(Identity).SequenceEqual(other.Data.Mods.Select(Identity)) ||
            Data.Mods.Any(m => !Directories.TryGetValue(m.Id, out var a) ||
                !other.Directories.TryGetValue(m.Id, out var b) || !string.Equals(a, b, StringComparison.OrdinalIgnoreCase)))
            throw new IOException("校验期间环境有变化，请重新校验。");
    }
}
public class AmbiguousLibrary(string[] paths) : Exception("检测到多个群星游戏库，请选择对应目录")
{
    public string[] Paths => paths;
}

public static class Scanner
{
    private record Entry(string Id, string Name, string Path, string Ref = "");
    static string Clean(string? text, int length = 300) => new string((text ?? "").Where(c => !char.IsControl(c)).Take(length).ToArray()).Trim();
    static string Read(string file)
    {
        try { return File.Exists(file) ? File.ReadAllText(file) : ""; }
        catch (IOException) { return ""; }
        catch (UnauthorizedAccessException) { return ""; }
    }
    static string Value(string text, string key) => Clean(Regex.Match(text, @"(?im)^\s*""?" + key + @"""?\s*=?\s*""([^""]*)""").Groups[1].Value);
    static string IdFrom(string reference) => Regex.Match(reference, @"(?i)ugc_(\d+)\.mod$").Groups[1].Value;
    static string Root(string path)
    {
        path = Path.TrimEndingDirectorySeparator(path);
        if (Path.GetFileName(path).Equals("steamapps", StringComparison.OrdinalIgnoreCase))
            return Path.GetDirectoryName(path) ?? path;
        return path;
    }

    [SupportedOSPlatform("windows")]
    static string SteamPath() => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string ?? "";
    static (string library, string steam) Locate(string folder)
    {
        var steam = OperatingSystem.IsWindows() ? SteamPath() : "";
        if (folder != "") return (Root(folder), steam);
        if (steam == "") throw new InvalidOperationException("找不到 Steam。请选择包含 steamapps 的游戏库目录。");
        var vdf = Read(Path.Combine(steam, "steamapps", "libraryfolders.vdf"));
        var libs = Regex.Matches(vdf, @"""path""\s*""([^""]+)""").Select(m => m.Groups[1].Value.Replace(@"\\", @"\"))
            .Prepend(steam).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(p => File.Exists(Path.Combine(p, "steamapps", "appmanifest_281990.acf"))).ToArray();
        if (libs.Length > 1) throw new AmbiguousLibrary(libs);
        if (libs.Length == 0) throw new InvalidOperationException("没有找到群星安装清单，请在设置中定位 Steam 游戏库。");
        return (libs[0], steam);
    }

    static (string title, List<Entry>? mods) Launcher(string home)
    {
        var file = Path.Combine(home, "launcher-v2.sqlite");
        if (!File.Exists(file)) return ("", null);
        try
        {
            using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Mode = SqliteOpenMode.ReadOnly, Pooling = false, DefaultTimeout = 1 }.ToString());
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = @"SELECT p.id,p.name,m.steamId,m.displayName,m.dirPath,m.gameRegistryId,pm.modId
                FROM playsets p LEFT JOIN playsets_mods pm ON p.id=pm.playsetId AND pm.enabled=1
                LEFT JOIN mods m ON m.id=pm.modId WHERE p.isActive=1 AND p.isRemoved=0 ORDER BY pm.position";
            using var r = cmd.ExecuteReader();
            string title = "", pid = "";
            var list = new List<Entry>();
            while (r.Read())
            {
                string Col(int i) => r[i].ToString() ?? "";
                if (pid != "" && pid != Col(0)) return ("", null);
                pid = Col(0); title = Clean(Col(1));
                if (!r.IsDBNull(6)) list.Add(new(Col(2), Clean(Col(3)), Col(4), Col(5)));
            }
            return (title, pid == "" ? null : list);
        }
        catch (SqliteException) { return ("", null); }
    }
    static List<Entry>? LoadList(string home)
    {
        try
        {
            using var doc = JsonDocument.Parse(Read(Path.Combine(home, "dlc_load.json")));
            if (!doc.RootElement.TryGetProperty("enabled_mods", out var a) || a.ValueKind != JsonValueKind.Array) return null;
            return a.EnumerateArray().Select(x =>
            {
                var reference = x.GetString() ?? "";
                return new Entry(IdFrom(reference), "", "", reference);
            }).ToList();
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return null; }
    }

    static List<Entry> FromExport(string path, out string title)
    {
        using var doc = JsonDocument.Parse(Exchange.ReadFile(path));
        var root = doc.RootElement;
        title = root.TryGetProperty("name", out var t) ? Clean(t.ToString()) : "指定播放集";
        return root.GetProperty("mods").EnumerateArray().Where(m => m.GetProperty("enabled").GetBoolean())
            .OrderBy(m => m.GetProperty("position").GetInt32()).Select(m => new Entry(m.GetProperty("steamId").ToString(),
                Clean(m.GetProperty("displayName").GetString()), "")).ToList();
    }

    static Dictionary<string, (string id, long time)> Batches(string text)
    {
        // Ignore WorkshopItemDetails (cached metadata), even if it appears first.
        var result = new Dictionary<string, (string, long)>();
        var start = Regex.Match(text, @"""WorkshopItemsInstalled""\s*\{", RegexOptions.IgnoreCase);
        if (!start.Success) return result;
        int depth = 1;
        string key = "", item = "", manifest = ""; long updated = 0;
        foreach (Match token in Regex.Matches(text[(start.Index + start.Length)..], @"""([^""]*)""|[{}]"))
        {
            if (token.Value == "{")
            {
                if (++depth == 2) { item = key; manifest = ""; updated = 0; }
                key = ""; continue;
            }
            if (token.Value == "}")
            {
                if (depth == 2 && Exchange.SteamId(item) && Exchange.SteamId(manifest)) result[item] = (manifest, updated);
                if (--depth == 0) break;
                key = ""; continue;
            }
            if (key == "") key = token.Groups[1].Value;
            else
            {
                var v = token.Groups[1].Value;
                if (depth == 2 && key == "manifest") manifest = v;
                if (depth == 2 && key == "timeupdated") long.TryParse(v, out updated);
                key = "";
            }
        }
        return result;
    }

    public static Scan Read(string player, string folder = "", string source = "", string export = "", string? home = null)
    {
        home ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Paradox Interactive", "Stellaris");
        var (lib, steam) = Locate(folder);
        var apps = Path.Combine(lib, "steamapps");
        var build = Value(Read(Path.Combine(apps, "appmanifest_281990.acf")), "buildid");
        var acf = Path.Combine(apps, "workshop", "appworkshop_281990.acf");
        var stamp = File.GetLastWriteTimeUtc(acf);
        var installed = Batches(Read(acf));
        var (title, db) = Launcher(home);
        var load = LoadList(home);
        string conflict = "", origin;
        List<Entry> selected;
        var warnings = new List<string>();
        if (export != "") { selected = FromExport(export, out title); origin = "指定播放集"; }
        else
        {
            if (db == null && load == null) throw new InvalidOperationException("未找到当前播放集。请先打开官方启动器，或手动选择播放集 JSON。");
            static string Key(Entry e) => e.Id != "" ? e.Id : e.Ref.Replace('\\', '/');
            bool disagree = db != null && load != null && !db.Select(Key).SequenceEqual(load.Select(Key));
            if (disagree && source == "")
            {
                var a = db!.Select(Key).ToArray(); var b = load!.Select(Key).ToArray();
                var first = a.Zip(b).TakeWhile(pair => pair.First == pair.Second).Count();
                conflict = $"启动器 {a.Length} 项，游戏清单 {b.Length} 项。\n从第 {first + 1} 项开始不同，启动器为 {a.ElementAtOrDefault(first) ?? "无"}，清单为 {b.ElementAtOrDefault(first) ?? "无"}。";
            }
            bool useLoad = db == null || (load != null && source == "load");
            selected = useLoad ? load! : db!;
            origin = useLoad ? "游戏清单" : load != null && !disagree ? "启动器与游戏清单一致" : "启动器";
            if (useLoad) title = "游戏加载清单";
            if (disagree) warnings.Add("启动器和加载清单不一致，当前采用" + origin);
            else if (db == null || load == null) warnings.Add("仅能读取" + origin + "，未交叉验证");
        }
        if (build == "") warnings.Add("游戏 Build 未读取");
        if (installed.Count == 0) warnings.Add("无法读取创意工坊安装记录");
        var dirs = new Dictionary<string, string>();
        var list = new List<Mod>();
        foreach (var entry in selected)
        {
            var reference = entry.Ref.Replace('\\', '/');
            string refText = reference.StartsWith("mod/", StringComparison.OrdinalIgnoreCase) && !reference.Contains("..")
                ? Read(Path.Combine(home, reference)) : "";
            var id = entry.Id != "" ? entry.Id : Value(refText, "remote_file_id");
            if (id != "" && !Exchange.SteamId(id)) throw new InvalidDataException("无效的创意工坊 ID");
            if (id == "") id = "local:" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Environment.MachineName + "|" + reference + "|" + entry.Path)));
            if (dirs.ContainsKey(id)) throw new InvalidDataException("启用列表存在重复 ID " + id);
            string root = entry.Path != "" ? entry.Path : Value(refText, "path");
            if (root == "" && !id.StartsWith("local:")) root = Path.Combine(apps, "workshop", "content", "281990", id);
            if (root != "" && !Path.IsPathRooted(root)) root = Path.Combine(home, root);
            dirs.Add(id, root);
            var desc = root == "" ? "" : Read(Path.Combine(root, "descriptor.mod"));
            var name = Value(desc, "name");
            if (name == "") name = entry.Name != "" ? entry.Name : Value(refText, "name");
            installed.TryGetValue(id, out var info);
            string warning = !Directory.Exists(root) ? "未找到本地目录" : desc == "" ? "缺少或无法读取 descriptor.mod" :
                reference != "" && refText == "" ? "未读取启动器描述文件" : !id.StartsWith("local:") && info.id == null ? "缺少 Steam 安装记录" : "";
            var remote = Value(desc, "remote_file_id");
            if (remote != "" && remote != id && !id.StartsWith("local:")) warning = "描述文件 ID 与启用项冲突";
            list.Add(new(id, name != "" ? name : id) { Batch = info.id ?? "", Updated = info.time, Version = Value(desc, "version"), Supports = Value(desc, "supported_version"), Warning = warning });
        }
        if (stamp != File.GetLastWriteTimeUtc(acf)) throw new IOException("Steam 正在变更安装记录，请更新完成后复查。");
        return new(new Snapshot(player, title, build, list.ToArray()) { Source = origin, Warning = string.Join("。", warnings) }, dirs, lib, steam, conflict);
    }
}
