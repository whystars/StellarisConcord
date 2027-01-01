// SPDX-License-Identifier: GPL-3.0-only
namespace SMT.Lab;

internal static class Checks
{
    static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception("FAIL " + label);
        Console.WriteLine("PASS " + label);
    }

    public static void Run()
    {
        var tmp = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "fixture-" + Guid.NewGuid()));
        try
        {
            string New(string name) => tmp.CreateSubdirectory(name).FullName;
            static void Write(string dir, string path, string data)
            {
                var file = Path.Combine(dir, path);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, data);
            }
            var game = New("game");
            var mod = New("mod");
            Write(game, "checksum_manifest.txt", """
                directory
                name = common
                sub_directories = yes
                file_extension = .txt

                directory
                name = events
                sub_directories = yes
                file_extension = .txt
                """);
            Write(game, "common/x/base.txt", "1234");
            Write(game, "events/base.txt", "12");
            Write(mod, "descriptor.mod", "name=\"Lab\"");
            Write(mod, "common/test/a.txt", "abc");
            Write(mod, "localisation/a.txt", "not listed");
            Write(mod, "common/a.dds", "not listed");
            Write(mod, "events/f/b.txt", "xy");
            var first = EnvironmentFingerprint.Measure(game, "1", [mod]);
            Check(first == EnvironmentFingerprint.Measure(game, "1", [mod]) &&
                first != (first with { Layers = first.Layers.Reverse().ToArray() }),
                "repeat compares independent layer values, including their order");
            Check(first.BaseFiles == 2 && first.BaseBytes == 6 && first.ModFiles == 2 && first.ModBytes == 5,
                "manifest selects only the declared directories and extensions including subdirectories");
            var other = New("另一个目录");
            Write(other, "descriptor.mod", "name=\"Renamed\"");
            Write(other, "events/f/b.txt", "xy");
            Write(other, "common/test/a.txt", "abc");
            var cosmetic = New("ui");
            Write(cosmetic, "descriptor.mod", "name=\"UI\"");
            Write(cosmetic, "gfx/a.dds", "ui");
            Check(first.Key == EnvironmentFingerprint.Measure(game, "1", [mod]).Key &&
                first.Key == EnvironmentFingerprint.Measure(game, "1", [cosmetic, other]).Key,
                "repeat, move, creation order, label and out-of-scope files do not change the key");
            var stamp = File.GetLastWriteTimeUtc(Path.Combine(mod, "common/test/a.txt"));
            Write(mod, "common/test/a.txt", "xyz");
            File.SetLastWriteTimeUtc(Path.Combine(mod, "common/test/a.txt"), stamp);
            Check(first.Key != EnvironmentFingerprint.Measure(game, "1", [mod]).Key &&
                first.Key != EnvironmentFingerprint.Measure(game, "2", [other]).Key,
                "a same-length edit with the same timestamp or a new build changes the key");
            var collision = EnvironmentFingerprint.Measure(game, "1", [other, mod, cosmetic]);
            Check(collision.Overlaps == 2 && collision.EmptyMods == 1 &&
                collision.Key != EnvironmentFingerprint.Measure(game, "1", [mod, other, cosmetic]).Key,
                "count overlaps and respect order when the same relative paths have different contents");
            void Refuse(string label, Action scan)
            {
                try { scan(); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or OperationCanceledException)
                { Check(true, label); return; }
                Check(false, label);
            }
            Refuse("unknown build", () => EnvironmentFingerprint.Measure(game, "", [mod]));
            Refuse("missing mod root", () => EnvironmentFingerprint.Measure(game, "1", [Path.Combine(tmp.FullName, "missing")]));
            Refuse("cancelled", () => EnvironmentFingerprint.Measure(game, "1", [mod], new CancellationToken(true)));
            var home = New("profile");
            Write(home, "dlc_load.json", """{"enabled_mods":["mod/a.mod"]}""");
            var pathLine = $"path=\"{mod.Replace('\\', '/')}\"";
            Write(home, "mod/a.mod", pathLine);
            EnvironmentFingerprint.CheckReferences(home, [mod]);
            Refuse("same ID but launcher points to different content", () => EnvironmentFingerprint.CheckReferences(home, [other]));
            Write(home, "mod/a.mod", pathLine + "\nreplace_path=\"common/test\"");
            Refuse("a replacement declared only in the launcher file is not ignored", () => EnvironmentFingerprint.CheckReferences(home, [mod]));
            Write(home, "dlc_load.json", """{"enabled_mods":[]}""");
            Refuse("profile changed since selecting the mods", () => EnvironmentFingerprint.CheckReferences(home, [mod]));
            Write(mod, "descriptor.mod", "name=\"X\"\nreplace_path=\"common/test\"");
            Refuse("unsupported replacement", () => EnvironmentFingerprint.Measure(game, "1", [mod]));
            Write(game, "checksum_manifest.txt", "directory\nname = ..\nsub_directories = yes\nfile_extension = .txt");
            Refuse("unsupported manifest", () => EnvironmentFingerprint.Measure(game, "1", []));
            var pending = new Trial("1", first.Key, DateTimeOffset.UtcNow);
            var a = pending.Observe("1", first.Key, "ABcD");
            Check(a.Code == "abcd", "a four-digit menu observation is normalized");
            Refuse("changed inputs during launch", () => pending.Observe("1", collision.Key, "1234"));
            Refuse("reject a non-game code", () => pending.Observe("1", first.Key, "zzzz"));
            var b = a with { Key = collision.Key };
            var c = a with { Code = "d111" };
            var otherBuild = b with { Build = "2" };
            Check(Trial.Compare([a, b, otherBuild]) == new Agreement(0, 0, 1, 0),
                "equal game codes with distinct keys violate the requested direction within one build");
            Check(Trial.Compare([a, c]) == new Agreement(0, 1, 0, 0),
                "equal keys with distinct game codes are a separate counterexample");
            Check(Trial.Compare([a, a, c]) == new Agreement(1, 2, 0, 0),
                "repeat observations count separately");
            Check(Trial.Compare([a, a, b, c]) == new Agreement(1, 2, 2, 1),
                "all four outcomes use the tool result as the denominator");
            var none = Trial.Compare([]);
            Check(none.MatchRate == null && !none.SameMeetsTarget && !none.HasCounterexample,
                "no observations do not count as success");
            var boundary = new Agreement(99, 1, 1, 900);
            Check(boundary.MatchRate == 0.99m && boundary.SameMeetsTarget && boundary.HasCounterexample &&
                !new Agreement(98, 1, 0, 10000).SameMeetsTarget,
                "99 percent on equal keys, one false alarm defeats the different-key requirement");
            Check(new Agreement(4, 0, 0, 11).ExactOnSample &&
                !new Agreement(999, 1, 0, 9).ExactOnSample && !new Agreement(999, 0, 1, 9).ExactOnSample &&
                !new Agreement(0, 0, 0, 42).ExactOnSample && !new Agreement(42, 0, 0, 0).ExactOnSample,
                "two-sided agreement needs coverage in both directions and zero errors of either kind");
            Check(Trial.Conflict([a, b], "1", a.Key, b.Key) == "误报" &&
                Trial.Conflict([a, c], "1", a.Key, a.Key) == "漏报" &&
                Trial.Conflict([a, otherBuild], "1", a.Key, b.Key) == null &&
                Trial.Conflict([a, a], "1", a.Key, a.Key) == null,
                "prior contradictory observations block a confident comparison regardless of round");
            var journal = new Journal(New("records"));
            journal.Begin(pending);
            Refuse("wrong input cannot consume a trial", () => journal.Record("1", collision.Key, "1234"));
            journal.Record("1", first.Key, "abcd");
            Refuse("one observation per trial", () => journal.Record("1", first.Key, "abcd"));
            Check(journal.Read().Single().Code == "abcd", "retain only paired observations");
            var peer = new Journal(New("peer"));
            var leftRun = pending.ForPair("case01");
            var rightRun = pending.ForPair("case01");
            journal.Begin(leftRun);
            peer.Begin(rightRun);
            var x = journal.Record("1", first.Key, "abcd");
            var y = peer.Record("1", first.Key, "ABCD");
            Check(x.Export() != y.Export() && Observation.Parse(y.Export()).Key == first.Key,
                "each paired launch gets its own identifier and a portable observation");
            Refuse("cannot count own observation twice", () => journal.Import(x.Export()));
            Refuse("only the prepared build can be paired", () => journal.Import((y with { Build = "2" }).Export()));
            Refuse("unprepared pair ignored", () => journal.Import((y with { Round = "case02" }).Export()));
            Refuse("incompatible or malformed observation", () => journal.Import("bad"));
            journal.Import(y.Export());
            Refuse("cannot reuse a completed pair", () => journal.Import(y.Export()));
            Refuse("a completed round cannot be restarted", () => journal.Begin(pending.ForPair("case01")));
            Check(journal.Replay().Length == 1 && journal.Pairs().Counts == new Agreement(1, 0, 0, 0),
                "exclude replays and count a pair once");
            journal.Begin(pending.ForPair("case02"));
            journal.Record("1", first.Key, "abcd");
            var shifted = new Trial("1", collision.Key, DateTimeOffset.UtcNow);
            journal.Begin(shifted.ForPair("case02"));
            journal.Record("1", collision.Key, "abcd");
            journal.Begin(pending.ForPair("case03"));
            journal.Record("1", first.Key, "abcd");
            Check(journal.Pairs().Counts == new Agreement(1, 0, 1, 0) && journal.Pairs().Incomplete == 1 &&
                journal.Pairs().Failures.Single().Contains("CASE02"),
                "two completed rounds, one incomplete and a named counterexample, no extra cross-products");
            journal.Begin(pending.ForPair("CASE03"));
            journal.Record("1", first.Key, "d111");
            Check(journal.Pairs().Counts == new Agreement(1, 1, 1, 0) && journal.Pairs().Incomplete == 0 &&
                journal.Pairs().Failures.Any(s => s.Contains("漏报") && s.Contains("CASE03")),
                "log a missed difference even when both inputs have identical keys");
            Check(EnvironmentToken.Parse(EnvironmentToken.Encode("1", first.Key).ToLowerInvariant()) == ("1", first.Key),
                "the comparable value is independent of typed hex case");
            Refuse("ignore a game checksum in place of the tool value", () => EnvironmentToken.Parse("9281"));
            Refuse("different algorithm revisions are not a game mismatch", () => EnvironmentToken.Parse("0.1." + first.Key));
            // Reproduce the menu experiment without shipping any game files.
            var rulesGame = New("minimal");
            Write(rulesGame, "checksum_manifest.txt", "directory\nname = common\nsub_directories = yes\nfile_extension = .txt");
            Write(rulesGame, "common/x.txt", "base");
            var pack = New("pack"); var left = New("left"); var right = New("right");
            foreach (var root in new[] { pack, left, right }) Write(root, "descriptor.mod", "name=\"Lab\"");
            const string pathA = "common/scripted_triggers/zz_concord_a.txt";
            const string pathB = "common/scripted_triggers/zz_concord_b.txt";
            foreach (var root in new[] { pack, left }) Write(root, pathA, "cc_lab_a = { always = yes }\n");
            foreach (var root in new[] { pack, right }) Write(root, pathB, "cc_lab_b = { always = no }\n");
            string Key(params string[] paths) => EnvironmentFingerprint.Measure(rulesGame, "1", paths).Key;
            Check(Key(pack) == Key(left, right), "4.6.2 menu a64a: split packages, same virtual files");
            Write(left, pathB, "cc_lab_b = { always = yes }\n");
            Check(Key(pack) == Key(left, right), "4.6.2 menu a64a: earlier overlapping content is hidden");
            Check(Key(pack) != Key(right, left), "4.6.2 menu 8fc3: reversing competing files changes the result");
            Check(Key(right, left) == Key(left), "4.6.2 LAB01 (8fc3): removing the overridden file preserves the result");
            const string ruleC = "cc_lab_c = { always = yes }\n";
            Write(left, pathA, "cc_lab_a = { always = yes }\n" + ruleC);
            var beforeRuleChange = Key(left);
            Write(left, pathA, "cc_lab_a = { always = no }\n" + ruleC);
            Check(beforeRuleChange != Key(left), "4.6.2 LAB02 (b07e to ed7d): changing one active rule changes the result");
        }
        finally { tmp.Delete(true); }
    }
}
