// SPDX-License-Identifier: GPL-3.0-only
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SMT;

public record NameBackup(DateTimeOffset SavedAt, string? Name);

public sealed class NameSetting
{
    const string Stamp = "yyyyMMdd-HHmmss-fffffff";
    static readonly UTF8Encoding Utf8 = new(false, true);
    static readonly Regex NameField = new(@"^[ \t]*name[ \t]*=[ \t]*""([^""\r\n\\]*)""[ \t]*(?:#.*)?$");
    readonly string path;
    readonly string original;
    readonly int start;
    public string Name { get; }

    public NameSetting(string path)
    {
        this.path = Path.GetFullPath(path);
        using var file = OpenSettings(this.path);
        original = Read(file);
        (start, Name) = Locate(original);
    }

    static FileStream OpenSettings(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 ||
            (File.GetAttributes(Path.GetDirectoryName(path)!) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("不支持链接形式的配置文件或配置目录。");
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
    }

    static string Read(FileStream file)
    {
        if (file.Length is 0 or > 1024 * 1024) throw new InvalidDataException("配置文件大小异常。");
        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        try
        {
            string result = Utf8.GetString(bytes);
            if (!result.Contains('\0')) return result;
        }
        catch (DecoderFallbackException) { }
        throw new InvalidDataException("仅支持 UTF-8 格式的群星设置文件。");
    }

    // Only accept a standalone assignment at the root. Braces and # inside
    // quoted text do not change block depth or start a comment.
    static (int Start, string Value) Locate(string text)
    {
        int depth = 0, offset = text.StartsWith('\uFEFF') ? 1 : 0;
        (int, string)? found = null;
        static InvalidDataException Invalid() => new("无法唯一识别联机昵称，请先在游戏内生成标准配置。");
        while (offset < text.Length)
        {
            int end = text.IndexOf('\n', offset);
            if (end < 0) end = text.Length;
            var line = text[offset..end].TrimEnd('\r');
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted && c == '\\') { i++; continue; }
                if (c == '"') { quoted = !quoted; continue; }
                if (quoted) continue;
                if (c == '#') break;
                if (c == '{') depth++;
                if (c == '}') depth--;
                if (depth < 0) throw Invalid();
                if (depth != 0 || c != '=') continue;
                var key = line.AsSpan(0, i).TrimEnd();
                if (!key.EndsWith("name", StringComparison.Ordinal) ||
                    (key.Length > 4 && (char.IsLetterOrDigit(key[^5]) || key[^5] == '_'))) continue;
                var match = NameField.Match(line);
                if (found != null || !match.Success) throw Invalid();
                var field = match.Groups[1];
                found = (offset + field.Index, field.Value);
            }
            if (quoted) throw Invalid();
            offset = end + 1;
        }
        if (depth != 0 || found == null) throw Invalid();
        return found.Value;
    }

    public static void Check(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 48 || text.Any(c => char.IsControl(c) || c == '"' || c == '\\'))
            throw new InvalidDataException("请输入 1 至 48 个字符，不含双引号、反斜杠或控制字符。");
        try { Utf8.GetByteCount(text); }
        catch (EncoderFallbackException) { throw new InvalidDataException("昵称包含不完整的字符。"); }
    }

    public static NameBackup[] Backups(string directory, int skip = 0, int take = 8)
    {
        if (!Directory.Exists(directory)) return [];
        CheckDirectory(directory);
        var entries = new List<NameBackup>();
        foreach (var file in Directory.EnumerateFiles(directory, "*.txt").OrderDescending(StringComparer.Ordinal))
        {
            if (!DateTimeOffset.TryParseExact(Path.GetFileNameWithoutExtension(file), Stamp,
                CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)) continue;
            if (skip-- > 0) continue;
            if (entries.Count >= take) break;
            try
            {
                var name = new NameSetting(file).Name;
                Check(name);
                entries.Add(new(time, name));
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                entries.Add(new(time, null));
            }
        }
        return entries.ToArray();
    }

    static void CheckDirectory(string directory)
    {
        if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("备份目录是链接，请检查本机数据目录。");
    }

    public void Save(string name, string backup)
    {
        Check(name);
        if (Name == name) return;
        string changed = original[..start] + name + original[(start + Name.Length)..];
        var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using var guard = OpenSettings(path);
        if (Read(guard) != original) throw new IOException("设置已变化，请重新打开联机昵称。");
        Directory.CreateDirectory(backup);
        CheckDirectory(backup);
        try
        {
            WriteNew(tmp, changed);
            // Windows may report the same timestamp for two fast saves.
            var at = DateTime.UtcNow;
            string back;
            do
            {
                back = Path.Combine(backup, at.ToString(Stamp, CultureInfo.InvariantCulture) + ".txt");
                at = at.AddTicks(1);
            } while (File.Exists(back));
            WriteNew(back, original);
            // The handle denies writers. Recheck the path in case another app
            // replaced the file by renaming a new version over it.
            using var current = OpenSettings(path);
            if (Read(current) != original) throw new IOException("设置已变化，请重新打开联机昵称。");
            File.Replace(tmp, path, null);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    static void WriteNew(string path, string text)
    {
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        output.Write(Utf8.GetBytes(text));
        output.Flush(true);
    }
}
