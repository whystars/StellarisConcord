// SPDX-License-Identifier: GPL-3.0-only
namespace SMT;

static class EvidenceChecks
{
    sealed class Callback<T>(Action<T> action) : IProgress<T>
    {
        public void Report(T value) => action(value);
    }

    public static void Run(Action<bool, string> check)
    {
        var temp = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "evidence-" + Guid.NewGuid()));
        try
        {
            const string rules = "directory\nname = common\nsub_directories = yes\nfile_extension = .txt\n";
            string[] Install(string root)
            {
                var dirs = new[] { "Game", "first mod", "second mod" }.Select(name =>
                    temp.CreateSubdirectory(Path.Combine(root, name)).FullName).ToArray();
                foreach (var path in dirs) Directory.CreateDirectory(Path.Combine(path, "common"));
                File.WriteAllText(Path.Combine(dirs[0], "checksum_manifest.txt"), rules);
                File.WriteAllText(Path.Combine(dirs[0], "common/base.txt"), "original");
                foreach (var path in dirs.Skip(1)) File.WriteAllText(Path.Combine(path, "descriptor.mod"), "name=\"demo\"");
                File.WriteAllText(Path.Combine(dirs[1], "common/overlap.txt"), "hidden");
                File.WriteAllText(Path.Combine(dirs[2], "common/overlap.txt"), "abc");
                return dirs;
            }
            var a = Install("甲 SteamLibrary");
            var b = Install("B");
            var mods = new[] { new Mod("101", "A"), new Mod("102", "B") }
                .Select(m => m with { Batch = "77", Updated = 100, Version = "1.0" }).ToArray();
            Snapshot Read(string[] roots, string name) =>
                EnvironmentFingerprint.Measure(roots[0], "123", roots[1..]).AttachTo(new(name, "demo", "123", mods));
            var alice = Read(a, "Alice");
            var bob = Read(b, "Bob");
            check(alice.EnvironmentToken == bob.EnvironmentToken && Comparison.Run([alice, bob]).Count == 0,
                "independent library paths yield identical evidence");
            var mark = alice.Mods[1].Effective!;
            check(alice.Mods[0].Effective!.Count == 0 && mark.Count == 1 && alice.GameFiles!.Count == 1,
                "only effective files attributed to each layer");
            var text = Exchange.FileText(alice);
            check(!text.Contains("SteamLibrary") && !text.Contains("overlap.txt") && !text.Contains("base.txt"),
                "layer evidence contains no local paths or file names");
            var hidden = Path.Combine(b[1], "common/overlap.txt");
            var visible = Path.Combine(b[2], "common/overlap.txt");
            File.WriteAllText(hidden, "changed");
            File.WriteAllText(Path.Combine(b[1], "common/art.dds"), "picture");
            check(Comparison.Run([alice, Read(b, "Bob")]).Count == 0, "hidden and cosmetic changes do not trigger advice");

            var stamp = File.GetLastWriteTimeUtc(visible);
            File.WriteAllText(visible, "def");
            File.SetLastWriteTimeUtc(visible, stamp);
            var changed = Exchange.Decode(Exchange.Encode(Read(b, "Bob")));
            var issue = Comparison.Run([Exchange.Decode(text), changed]).Single();
            check(issue.Id == "102" && issue.Reason == "生效内容不同" && issue.Actions.Length == 0 &&
                issue.Evidence.Length == 2, "same batch, version, size and timestamp still identify changed mod");
            var late = changed with { Mods = [changed.Mods[0] with { Batch = "22", Updated = 200 }, changed.Mods[1]] };
            var ranked = Comparison.Run([alice, late]);
            check(ranked.Count == 2 && ranked[0].Id == "102" && ranked[1].Actions.Length == 0,
                "real differences rank above irrelevant batch drift");
            check(Comparison.Run([alice, changed with { Build = "456" }]).All(i => i.Evidence.Length == 0),
                "layers from different game builds are never compared");
            var pending = bob.WithoutEnvironment();
            check(pending.GameFiles == null && pending.ManifestHash == null && pending.Mods.All(m => m.Effective == null)
                && Comparison.Run([pending, changed]).Count == 0, "missing measurements are not mismatches");

            File.WriteAllText(visible, "abc");
            check(Comparison.Run([alice, Read(b, "Bob")]).Count == 0, "recheck removes resolved issue");
            var extra = Path.Combine(b[2], "common/extra.txt");
            File.WriteAllText(extra, "xyz");
            check(Comparison.Run([alice, Read(b, "Bob")]).Single().Reason == "生效范围不同", "changed coverage differs from changed bytes");
            File.Delete(extra);
            var vanilla = Path.Combine(b[0], "common/base.txt");
            File.WriteAllText(vanilla, "new");
            check(Comparison.Run([alice, Read(b, "Bob")]).Single().Id == "@base", "base game diagnosed separately");
            File.WriteAllText(vanilla, "original");
            File.WriteAllText(Path.Combine(b[0], "checksum_manifest.txt"), rules + "\n");
            check(Comparison.Run([alice, Read(b, "Bob")]).Single().Id == "@manifest", "manifest diagnosed separately");
            File.WriteAllText(Path.Combine(b[0], "checksum_manifest.txt"), rules);

            void Refuse<T>(Action action, string label) where T : Exception
            {
                try { action(); } catch (T) { check(true, label); return; }
                check(false, label);
            }
            Refuse<InvalidDataException>(() => Exchange.Decode(Exchange.FileText(alice with { ManifestHash = "x" })),
                "malformed evidence rejected");
            Refuse<InvalidDataException>(() => Exchange.Decode(Exchange.FileText(alice with { EnvironmentToken = null })),
                "detached evidence rejected");
            using var stop = new CancellationTokenSource();
            Refuse<OperationCanceledException>(() => EnvironmentFingerprint.Measure(b[0], "123", b[1..], stop.Token,
                new Callback<(int, int)>(_ => stop.Cancel())), "cancel fingerprint mid-scan");
            Refuse<IOException>(() => EnvironmentFingerprint.Measure(b[0], "123", b[1..], default,
                new Callback<(int, int)>(v => { if (v.Item1 == v.Item2) File.WriteAllText(extra, "x"); })),
                "file added before final inventory invalidates scan");
            File.Delete(extra);
            check(Read(b, "Bob").EnvironmentToken == alice.EnvironmentToken, "retry produces complete fingerprint");

            var scan = new Scan(alice, new() { ["101"] = a[1], ["102"] = a[2] }, "", "");
            Refuse<IOException>(() => scan.RequireSameInputs(scan with { Directories = new(scan.Directories) { ["102"] = b[2] } }),
                "same ID with changed directory rejected");
            var cache = temp.CreateSubdirectory("data").FullName;
            Scan Deep() => Fingerprint.Run(scan, cache, ["102"], false, null, default);
            var full = Deep();
            check(full.Data.EnvironmentToken == null && full.Data.Mods[1].Effective == null,
                "deep scan cannot carry previous fingerprint into a new report");
            string cacheFile = Directory.GetFiles(Path.Combine(cache, "cache")).Single();
            File.WriteAllText(cacheFile, "{broken");
            var recovered = Deep();
            check(recovered.Data.Mods[1].Reused == 0 && recovered.Data.Mods[1].Hash == full.Data.Mods[1].Hash,
                "corrupt cache rebuilt");
            var added = Path.Combine(a[2], "new-file.txt");
            File.WriteAllText(added, "abc");
            var increment = Deep().Data.Mods[1];
            check(increment.Reused == full.Data.Mods[1].Files && increment.Hash != full.Data.Mods[1].Hash,
                "only added files read on warm scan");
            File.Delete(added);
            check(Deep().Data.Mods[1].Hash == full.Data.Mods[1].Hash, "removed cached files stop contributing");
            using var cts = new CancellationTokenSource();
            Refuse<OperationCanceledException>(() => Fingerprint.Run(scan, cache, ["102"], true,
                new Callback<string>(_ => cts.Cancel()), cts.Token), "cancel deep scan after enumeration");
            check(Deep().Data.Mods[1].Reused == full.Data.Mods[1].Files, "deep retry preserves completed cache");
            var visibleA = Path.Combine(a[2], "common/overlap.txt");
            var stampA = File.GetLastWriteTimeUtc(visibleA);
            File.WriteAllText(visibleA, "def");
            File.SetLastWriteTimeUtc(visibleA, stampA);
            scan = scan with { Data = Read(a, "Alice") };
            var changedCached = Deep().Data.Mods[1];
            check(changedCached.Hash != full.Data.Mods[1].Hash && changedCached.Reused == 0,
                "new effective contents invalidate matching timestamps in deep cache");
        }
        finally { temp.Delete(true); }
    }
}
