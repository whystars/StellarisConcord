// SPDX-License-Identifier: GPL-3.0-only
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Concord;

public static class Exchange
{
    const int Limit = 8 * 1024 * 1024;
    const string Prefix = "SC1:";
    static readonly JsonSerializerOptions Options = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        MaxDepth = 32
    };
    public static bool SteamId(string id) => id is { Length: > 0 and <= 20 } && id.All(char.IsAsciiDigit);
    public static string ReadFile(string path)
    {
        if (new FileInfo(path).Length > Limit) throw new InvalidDataException("文件过大");
        return File.ReadAllText(path);
    }
    public static string FileText(Snapshot s) => JsonSerializer.Serialize(s, Options);
    public static string Encode(Snapshot s)
    {
        using var buffer = new MemoryStream();
        using (var zip = new GZipStream(buffer, CompressionLevel.SmallestSize, true))
            zip.Write(Encoding.UTF8.GetBytes(FileText(s)));
        return Prefix + Convert.ToBase64String(buffer.ToArray());
    }
    public static Snapshot Decode(string text)
    {
        if (text.Length > Limit) throw new InvalidDataException("数据过大");
        text = text.Trim().TrimStart('\uFEFF');
        if (text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            var input = Convert.FromBase64String(text[Prefix.Length..]);
            using var zip = new GZipStream(new MemoryStream(input), CompressionMode.Decompress);
            using var output = new MemoryStream();
            var block = new byte[8192];
            int read;
            while ((read = zip.Read(block)) > 0)
            {
                if (output.Length + read > Limit) throw new InvalidDataException("解压结果过大");
                output.Write(block, 0, read);
            }
            if (input.Length < 18 || BitConverter.ToUInt32(input, input.Length - 4) != output.Length)
                throw new InvalidDataException("粘贴不完整，请改用文件");
            text = Encoding.UTF8.GetString(output.ToArray());
        }
        using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 32 });
        var root = doc.RootElement;
        var fmt = Field(root, "Format");
        if (fmt == "StellarisConcord/1" && new[] { "Time", "CompleteList", "OrderKnown" }.Any(k => !root.TryGetProperty(k, out _)))
            throw new InvalidDataException("时间或校验范围缺失，请重新导出");
        Snapshot s = fmt switch
        {
            "StellarisConcord/1" => root.Deserialize<Snapshot>(Options)!,
            "stellaris-playset-environment/v2" or "stellaris-playset-environment/v3" => Legacy(root, fmt),
            _ => throw new InvalidDataException("无法识别校验结果格式")
        };
        static bool Text(string? v, int max = 320) => v != null && v.Length <= max && !v.Any(char.IsControl);
        if (s.Mods == null || s.Mods.Length > 4096 || !Text(s.Player, 60) || string.IsNullOrWhiteSpace(s.Player)
            || !Text(s.Playset) || !Text(s.Build, 40) || !Text(s.Source) || !Text(s.Warning, 1000))
            throw new InvalidDataException("玩家或播放集信息无效");
        HashSet<string> ids = [];
        foreach (var m in s.Mods)
        {
            if (m == null || !Text(m.Id, 128) || !(SteamId(m.Id) || m.Local) || !ids.Add(m.Id)
                || !Text(m.Name) || !Text(m.Version) || !Text(m.Supports) || !Text(m.Warning, 1000)
                || !Text(m.Batch, 32) || (m.Batch != "" && !SteamId(m.Batch)) || !Text(m.Hash, 64)
                || (m.Hash != "" && (m.Hash.Length != 64 || !m.Hash.All(char.IsAsciiHexDigit)))
                || !Text(m.Algorithm, 60) || m.Updated is < 0 or > 253402214300)
                throw new InvalidDataException("Mod 记录无效或存在重复 ID");
        }
        return s;
    }
    static string Field(JsonElement e, string key) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) ? v.ToString() : "";
    static JsonElement Obj(JsonElement e, string key) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) ? v : default;
    static Snapshot Legacy(JsonElement root, string fmt)
    {
        var version = fmt[^2..];
        var mods = root.GetProperty("EnabledMods").EnumerateArray().OrderBy(x => int.Parse(Field(x, "Position"))).Select(x =>
        {
            var manifest = Obj(x, "LocalWorkshopManifest");
            var fp = Obj(x, "DirectoryFingerprint");
            var hash = Field(fp, "TreeSha256");
            return new Mod(Field(x, "SteamId"), Field(x, "DisplayName"))
            {
                Version = Field(x, "Version"),
                Supports = Field(x, "SupportedVersion"),
                Batch = Field(manifest, "Manifest"),
                Updated = long.TryParse(Field(manifest, "TimeUpdated"), out var t) ? t : 0,
                Warning = Field(Obj(x, "LocalDescriptor"), "Exists") == "True" ? "" : "旧快照未找到描述文件，请核实",
                Hash = hash,
                Algorithm = hash == "" ? "" : "legacy-" + version
            };
        }).ToArray();
        var candidates = Obj(Obj(root, "SteamDiscovery"), "Candidates");
        var build = candidates.ValueKind == JsonValueKind.Array ? candidates.EnumerateArray().Select(x => Field(x, "GameBuildId")).FirstOrDefault(x => x != "") : "";
        DateTimeOffset.TryParse(Field(root, "GeneratedAtUtc"), out var time);
        return new("旧版玩家", "旧版播放集", build ?? "", mods)
        {
            Time = time,
            Source = version,
            OrderKnown = false,
            CompleteList = false,
            Warning = "旧快照可能采用规则列表，启用范围和顺序待核实"
        };
    }
}
