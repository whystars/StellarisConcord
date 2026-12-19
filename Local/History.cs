// SPDX-License-Identifier: GPL-3.0-only
using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Concord;

public record HistoryEntry(long Id, bool Pinned, Snapshot Data);
public sealed class History(string folder)
{
    SqliteConnection Open()
    {
        Directory.CreateDirectory(folder);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Combine(folder, "history.db"), Pooling = false, DefaultTimeout = 2 }.ToString());
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS log(id INTEGER PRIMARY KEY, fingerprint TEXT, data TEXT, pinned INTEGER DEFAULT 0)";
        cmd.ExecuteNonQuery();
        return db;
    }
    public long Save(Snapshot data)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        var stable = data with { Time = default, Mods = data.Mods.Select(m => m with { Reused = 0 }).ToArray() };
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Exchange.FileText(stable))));
        cmd.CommandText = "SELECT id FROM log WHERE id=(SELECT MAX(id) FROM log) AND fingerprint=$key AND pinned=0";
        cmd.Parameters.AddWithValue("$key", key);
        var last = cmd.ExecuteScalar();
        cmd.Parameters.AddWithValue("$data", Exchange.FileText(data));
        if (last is long id)
        {
            cmd.CommandText = "UPDATE log SET data=$data WHERE id=$id";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery(); return id;
        }
        cmd.CommandText = "INSERT INTO log(fingerprint,data) VALUES($key,$data);SELECT last_insert_rowid()";
        return (long)cmd.ExecuteScalar()!;
    }
    public List<HistoryEntry> List()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id,pinned,data FROM log ORDER BY pinned DESC,id DESC LIMIT 200";
        using var reader = cmd.ExecuteReader();
        List<HistoryEntry> items = [];
        while (reader.Read()) items.Add(new(reader.GetInt64(0), reader.GetBoolean(1), Exchange.Decode(reader.GetString(2))));
        return items;
    }
    public void SetPinned(long id, bool pinned)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "UPDATE log SET pinned=$v WHERE id=$id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$v", pinned);
        cmd.ExecuteNonQuery();
    }
    public void ClearUnpinned()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM log WHERE pinned=0"; cmd.ExecuteNonQuery();
    }

    public static string[] Recent(Scan scan, DateTime since)
    {
        var names = scan.Data.Mods.ToDictionary(m => m.Id, m => m.Name);
        var records = new List<string>();
        if (scan.Steam == "") return [];
        var regex = new Regex(@"^\[([\d\- :]+)\].*?\b281990\b.*?(changed cached item|Download item|download item) (\d+)(.*)", RegexOptions.IgnoreCase);
        foreach (string file in new[] { "workshop_log.txt", "workshop_log.previous.txt" })
        {
            var path = Path.Combine(scan.Steam, "logs", file);
            if (!File.Exists(path)) continue;
            using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            while (reader.ReadLine() is string line)
            {
                var m = regex.Match(line);
                if (!m.Success || !names.TryGetValue(m.Groups[3].Value, out var name) ||
                   !DateTime.TryParse(m.Groups[1].Value, out var t) || t < since) continue;
                var label = m.Groups[2].Value.StartsWith("changed", StringComparison.OrdinalIgnoreCase) ? "发现更新" :
                    m.Groups[4].Value.Contains("result : OK") ? "下载任务成功" : "下载记录";
                records.Add($"{t:yyyy-MM-dd HH:mm}    {label}    {name}");
            }
        }
        return records.Distinct().OrderDescending().ToArray();
    }
}
