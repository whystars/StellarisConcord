// SPDX-License-Identifier: GPL-3.0-only
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SMT;

public static class Exchange
{
    const int Limit = 8 * 1024 * 1024;
    const string Prefix = "SMT1:";
    const string WrongFormat = "报告格式不匹配，请使用同一版本的 SMT 重新校验并分享。";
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
        else if (!text.StartsWith('{')) throw new InvalidDataException(WrongFormat);
        using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 32 });
        var root = doc.RootElement;
        var fmt = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("Format", out var format) ? format.ToString() : "";
        if (fmt != Snapshot.CurrentFormat) throw new InvalidDataException(WrongFormat);
        if (new[] { "Time", "CompleteList", "OrderKnown" }.Any(k => !root.TryGetProperty(k, out _)))
            throw new InvalidDataException("时间或校验范围缺失，请重新导出");
        var s = root.Deserialize<Snapshot>(Options)!;
        if (s.Format != Snapshot.CurrentFormat) throw new InvalidDataException(WrongFormat);
        static bool Text(string? v, int max = 320) => v != null && v.Length <= max && !v.Any(char.IsControl);
        if (s.Mods == null || s.Mods.Length > 4096 || !Text(s.Player, 60) || string.IsNullOrWhiteSpace(s.Player)
            || !Text(s.Playset) || !Text(s.Build, 40) || !Text(s.Source) || !Text(s.Warning, 1000))
            throw new InvalidDataException("玩家或播放集信息无效");
        if (s.EnvironmentToken != null && (!Text(s.EnvironmentToken, 128) ||
            EnvironmentToken.Parse(s.EnvironmentToken).Build != s.Build || !s.CompleteList || !s.OrderKnown))
            throw new InvalidDataException("无效的环境指纹");
        static bool Digest(string? value) => value is { Length: 64 } && value.All(char.IsAsciiHexDigit);
        static bool Valid(EffectiveFiles files) => files.Count >= 0 && Digest(files.Digest) && Digest(files.Scope);
        bool hasEvidence = s.GameFiles != null;
        if (hasEvidence != (s.ManifestHash != null) || (hasEvidence &&
            (s.EnvironmentToken == null || !Digest(s.ManifestHash) || !Valid(s.GameFiles!))))
            throw new InvalidDataException("本体或校验清单的文件摘要无效，请重新生成报告。");
        HashSet<string> ids = [];
        foreach (var m in s.Mods)
        {
            if (m == null || !Text(m.Id, 128) || !(SteamId(m.Id) || m.Local) || !ids.Add(m.Id)
                || (m.Effective != null) != hasEvidence || (m.Effective != null && !Valid(m.Effective))
                || !Text(m.Name) || !Text(m.Version) || !Text(m.Supports) || !Text(m.Warning, 1000)
                || !Text(m.Batch, 32) || (m.Batch != "" && !SteamId(m.Batch)) || !Text(m.Hash, 64)
                || (m.Hash != "" && (m.Hash.Length != 64 || !m.Hash.All(char.IsAsciiHexDigit)))
                || !Text(m.Algorithm, 60) || m.Updated is < 0 or > 253402214300)
                throw new InvalidDataException("Mod 记录无效或存在重复 ID");
        }
        return s;
    }
}
