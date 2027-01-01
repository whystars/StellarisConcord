// SPDX-License-Identifier: GPL-3.0-only
using SMT;

static class HistoryChecks
{
    public static void Run(Action<bool, string> check)
    {
        var temp = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "history-" + Guid.NewGuid()));
        try
        {
            var time = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(8));
            var a = new Mod("100", "A") { Version = "1", Batch = "10000", Updated = 100 };
            var b = new Mod("200", "B");
            var c = new Mod("local:C", "C");
            string Hash(char value) => new(value, 64);
            var deepA = a with { Hash = Hash('A'), Algorithm = "tree", Files = 3, Bytes = 90 };
            var deepB = b with { Hash = Hash('B'), Algorithm = "tree", Files = 4, Bytes = 120 };
            var atStart = new Snapshot("甲", "测试", "120", [a, b]) { Time = time };
            Snapshot Scan(int days, params Mod[] mods) => atStart with { Time = time.AddDays(days), Mods = mods };
            var db = new History(temp.FullName);
            var id = db.Save(atStart);
            var alias = Scan(1, a with { Name = "renamed" }, b) with { Player = "乙", Playset = "改名", Source = "游戏清单" };
            check(id == db.Save(alias) && db.List().Single().Data.Time == alias.Time, "report alias, display and source changes reuse latest environment");
            check(id == db.Save(Scan(2, deepA, b)) && db.List().Single().Data.Mods[0].Hash == deepA.Hash,
                "additional verification enriches an unpinned row");
            check(id == db.Save(Scan(3, a, b)) && db.List().Single().Data.Time == time.AddDays(2) && db.List().Single().LastChecked == time.AddDays(3),
                "quick checks keep prior deep evidence and its original clock");
            check(db.List(time.AddDays(3)).Count == 1 && db.List(time.AddDays(4)).Count == 0, "filter by most recent observation");
            try { db.SetPinned(id, true, time); check(false, "stale marker"); }
            catch (IOException) { check(db.LastSuccess() == null, "refuse marking an entry replaced since display"); }
            db.SetPinned(id, true, time.AddDays(2));
            check(db.Save(Scan(4, deepA with { Reused = 3 }, b)) == id && db.LastSuccess()?.Data.Time == time.AddDays(2)
                && db.LastSuccess()?.LastChecked == time.AddDays(4), "successful evidence and date frozen across repeat checks");
            var second = db.Save(Scan(5, deepA, deepB));
            check(id != second && db.List().Count == 2 && db.LastSuccess()?.Data.Mods[1].Hash == "", "later deep evidence cannot modify a pinned success");
            var third = db.Save(Scan(6, deepA with { Hash = Hash('E') }, deepB));
            check(third != second && db.List().Count == 3, "changed full files with identical batches retained");
            db.SetPinned(third, true);
            check(db.Page(null, false, 0, 2) is { HasMore: true, Unpinned: 1 } &&
                db.Page(null, false, 2, 2).Entries.Single().Id == id, "history pages include earlier success without duplicate rows");
            check(db.LastSuccess()?.Id == third && db.List(successOnly: true).Count == 2 &&
                db.Page(time.AddDays(8), false, 0, 2) is { Entries.Length: 0, Success.Id: var found } && found == third,
                "success shortcut remains independent of filtered timeline");
            db.SetPinned(third, false);
            try { db.ClearUnpinned(1); check(false, "stale cleanup request"); }
            catch (IOException) { check(db.List().Count == 3, "cleanup rolls back if the confirmed count changed"); }
            db.ClearUnpinned(2);
            check(db.List().Single().Id == id, "clearing unmarked checks preserves successful snapshots");
            var inserted = Scan(1, c, a, b);
            var diff = HistoryComparison.Between(inserted, atStart);
            check(diff.Earlier == atStart && diff.Changes.Single() is { Id: "local:C", Reason: "新增启用" },
                "time direction and local mod insertion without spurious order change");
            check(HistoryComparison.Between(inserted, Scan(2, b, a)).Changes.Select(x => x.Id).SequenceEqual(["@order", "local:C"]),
                "relative swap and removal are separate changes");
            var incomplete = Scan(2, b) with { CompleteList = false, OrderKnown = false };
            check(HistoryComparison.Between(atStart, incomplete).Changes.Count == 0 &&
                HistoryComparison.Between(atStart, incomplete).Limits.Length == 2, "unknown membership and order do not become changes");
            check(HistoryComparison.Between(Scan(1, deepA, b), atStart).Changes.Count == 0 &&
                HistoryComparison.Between(Scan(1, deepA, b), atStart).Limits.Length == 1, "depth coverage alone is not a file change");
            var files = new EffectiveFiles(3, Hash('A'), Hash('B'));
            var prev = Scan(1, a with { Effective = files }) with { GameFiles = files, ManifestHash = Hash('A'), EnvironmentToken = EnvironmentToken.Encode("120", Hash('C')) };
            var later = Scan(2, a with { Effective = files with { Digest = Hash('C') }, Version = "2", Batch = "20000", Updated = 200 }) with
            {
                GameFiles = files with { Scope = Hash('D') },
                ManifestHash = Hash('E'),
                EnvironmentToken = EnvironmentToken.Encode("120", Hash('F'))
            };
            var changes = HistoryComparison.Between(prev, later).Changes;
            var mod = changes.Single(x => x.Id == a.Id);
            check(changes.Count == 3 && changes.Single(x => x.Id == "@game").Reason == "生效范围变化" &&
                mod.Reason.Contains("生效内容") && mod.Before.Contains("10000") && mod.After.Contains("20000"),
                "historical changes distinguish manifest, scope, contents and show both batches");
            check(HistoryComparison.Between(prev, later with { Build = "121" }).Changes.All(x => x.Id != "@game" && !x.Reason.Contains("生效")),
                "do not attribute active-file changes across game builds");
            check(HistoryComparison.Between(Scan(2, a, b), Scan(3, a, b)).Changes.Count == 0, "identical environments have no differences");
        }
        finally { temp.Delete(true); }
    }
}
