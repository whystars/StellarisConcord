// SPDX-License-Identifier: GPL-3.0-only
using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SMT;

public record HistoryEntry(long Id, bool Pinned, Snapshot Data, DateTimeOffset LastChecked);
public record HistoryPage(HistoryEntry[] Entries, HistoryEntry? Success, bool HasMore, int Unpinned);

public sealed class History(string folder)
{
    SqliteConnection Open()
    {
        Directory.CreateDirectory(folder);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Combine(folder, "history.db"), Pooling = false, DefaultTimeout = 2 }.ToString());
        try
        {
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS log(id INTEGER PRIMARY KEY AUTOINCREMENT, fingerprint TEXT, data TEXT,
                    pinned INTEGER DEFAULT 0, checked INTEGER);
                """;
            cmd.ExecuteNonQuery();
            cmd.CommandText = "SELECT count(*) FROM pragma_table_info('log') WHERE name='checked'";
            if ((long)cmd.ExecuteScalar()! == 0)
            {
                cmd.CommandText = "ALTER TABLE log ADD COLUMN checked INTEGER";
                cmd.ExecuteNonQuery();
            }
            return db;
        }
        catch { db.Dispose(); throw; }
    }

    // Labels, clock times and cache hits are not changes to the installation.
    // Compare the optional full-tree hashes separately from the active environment.
    static string EnvironmentKey(Snapshot data)
    {
        var stable = data with
        {
            Time = default,
            Player = "",
            Playset = "",
            Source = "",
            Mods = data.Mods.Select(m => m with { Name = "", Hash = "", Algorithm = "", Files = 0, Bytes = 0, Reused = 0 }).ToArray()
        };
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Exchange.FileText(stable))));
    }

    public long Save(Snapshot data)
    {
        string key = EnvironmentKey(data);
        using var db = Open();
        using var transaction = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        cmd.Parameters.AddWithValue("$key", key);
        cmd.CommandText = "SELECT id,pinned,data,checked FROM log WHERE id=(SELECT MAX(id) FROM log) AND fingerprint=$key";
        HistoryEntry? last;
        using (var reader = cmd.ExecuteReader()) last = reader.Read() ? Read(reader) : null;
        cmd.Parameters.AddWithValue("$time", data.Time.UtcTicks);
        cmd.Parameters.AddWithValue("$data", Exchange.FileText(data));
        if (last != null)
        {
            bool added = false, missing = false, changed = false;
            foreach (var (a, b) in last.Data.Mods.Zip(data.Mods))
            {
                if (a.Hash == "") added |= b.Hash != "";
                else if (b.Hash == "") missing = true;
                else changed |= a.Hash != b.Hash || a.Algorithm != b.Algorithm;
            }
            // Never graft older deep results onto a new scan. Preserve both if
            // either scan has unique evidence or the success snapshot is frozen.
            if (!changed && !(added && (missing || last.Pinned)))
            {
                cmd.Parameters.AddWithValue("$id", last.Id);
                bool retain = last.Pinned || missing || data.Time < last.LastChecked;
                cmd.CommandText = retain
                    ? "UPDATE log SET checked=$time WHERE id=$id AND (checked IS NULL OR checked<$time)"
                    : "UPDATE log SET data=$data,checked=$time WHERE id=$id";
                cmd.ExecuteNonQuery();
                transaction.Commit();
                return last.Id;
            }
        }
        cmd.CommandText = "INSERT INTO log(fingerprint,data,checked) VALUES($key,$data,$time); SELECT last_insert_rowid()";
        long id = (long)cmd.ExecuteScalar()!;
        transaction.Commit();
        return id;
    }

    static HistoryEntry Read(SqliteDataReader reader)
    {
        var snapshot = Exchange.Decode(reader.GetString(2));
        return new(reader.GetInt64(0), reader.GetBoolean(1), snapshot,
            reader.IsDBNull(3) ? snapshot.Time : new DateTimeOffset(reader.GetInt64(3), TimeSpan.Zero));
    }

    public List<HistoryEntry> List(DateTimeOffset? since = null, bool successOnly = false, int skip = 0, int take = 200)
    {
        using var db = Open();
        return Query(db, since, successOnly, skip, take);
    }

    static List<HistoryEntry> Query(SqliteConnection db, DateTimeOffset? since, bool successOnly, int skip, int take)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT id,pinned,data,checked FROM log
            WHERE ($all=1 OR pinned=1) AND ($since=0 OR checked >= $since)
            ORDER BY id DESC LIMIT $take OFFSET $skip
            """;
        cmd.Parameters.AddWithValue("$all", !successOnly);
        cmd.Parameters.AddWithValue("$since", since?.UtcTicks ?? 0);
        cmd.Parameters.AddWithValue("$take", take);
        cmd.Parameters.AddWithValue("$skip", skip);
        using var reader = cmd.ExecuteReader();
        List<HistoryEntry> items = [];
        while (reader.Read()) items.Add(Read(reader));
        return items;
    }

    public HistoryEntry? LastSuccess() => List(successOnly: true, take: 1).FirstOrDefault();

    public HistoryPage Page(DateTimeOffset? since, bool successOnly, int skip, int take)
    {
        using var db = Open();
        var items = Query(db, since, successOnly, skip, take + 1);
        var success = Query(db, null, true, 0, 1).FirstOrDefault();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT count(*) FROM log WHERE pinned=0";
        return new(items.Take(take).ToArray(), success, items.Count > take, Convert.ToInt32(cmd.ExecuteScalar()));
    }

    public void SetPinned(long id, bool pinned, DateTimeOffset? expected = null)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.Parameters.AddWithValue("$id", id);
        if (expected != null)
        {
            cmd.CommandText = "SELECT data FROM log WHERE id=$id";
            if (cmd.ExecuteScalar() is not string text || Exchange.Decode(text).Time != expected)
                throw new IOException("记录已变化，请刷新历史后重试。");
        }
        cmd.CommandText = "UPDATE log SET pinned=$v WHERE id=$id";
        cmd.Parameters.AddWithValue("$v", pinned);
        if (cmd.ExecuteNonQuery() != 1) throw new IOException("记录已变化，请刷新历史后重试。");
        tx.Commit();
    }
    public void ClearUnpinned(int? expectedCount = null)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM log WHERE pinned=0";
        int count = cmd.ExecuteNonQuery();
        if (expectedCount.HasValue && expectedCount.Value != count)
            throw new IOException("记录数量已变化，未清理。请重新打开历史后确认。");
        tx.Commit();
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
