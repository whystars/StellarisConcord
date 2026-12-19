// SPDX-License-Identifier: GPL-3.0-only
using Concord;

int checks = 0;
void Check(bool ok, string label)
{
    if (!ok) throw new Exception("FAIL " + label);
    Console.WriteLine("PASS " + label);
    checks++;
}

var old = new Mod("100", "A") { Version = "1", Batch = "9821491441000024493", Updated = 100 };
var newer = old with { Batch = "1111777777333333170", Updated = 200 };
var b = new Mod("200", "B") { Batch = "22" };
var c = new Mod("300", "C") { Batch = "33" };
Snapshot Player(string name, params Mod[] mods) => new(name, "Test", "1", mods);
var party = new[] { Player("甲", old, b, c), Player("乙", old, c), Player("丙", old, b, c), Player("丁", newer, b, c) };
var diff = Comparison.Run(party);
Check(diff.Count == 2 && diff.Single(x => x.Id == "100").Actions.Select(a => a.Player).Order().SequenceEqual(new[] { "甲", "乙", "丙" }.Order())
    && diff.Single(x => x.Id == "200").Actions.Single().Player == "乙", "four players, majority is older, insertion does not shift common order");
Check(Comparison.Run([Player("甲", b, c), Player("乙", c, b)]).Single().Id == "@order", "real swap detected");
var identical = old with { Algorithm = "tree1", Hash = "abc" };
Check(Comparison.Run([Player("A", identical), Player("B", identical with { Batch = "2", Updated = 300 })]).Single().Actions.Length == 0, "identical complete fingerprints suppress stale advice");
Check(Comparison.Run([Player("a", old), Player("b", newer with { Updated = 0 })]).Single().Actions.Length == 0, "unknown time no guess");
Check(Comparison.Run([Player("a", b), Player("b", b), Player("c"), Player("d")]).Single().Actions.Length == 0, "tied vote");
Check(Comparison.Run([Player("a", b), Player("b", b), Player("c") with { CompleteList = false }]).Count == 0, "unknown is not disabled");
Check(Comparison.Run([Player("a", identical), Player("b", identical with { Hash = "other" })]).Single().Reason.Contains("内容不同"), "local edit");
Check(Comparison.Run([Player("a", identical), Player("b", old)]).Single().Reason.Contains("未核实"), "partial check");
var resolved = Player("乙", newer, b, c) with { Time = party[1].Time.AddSeconds(30) };
Check(Comparison.Run([Player("甲", newer, b, c), resolved, Player("丙", newer, b, c), party[3]]).Count == 0, "clean recheck");
Check(Exchange.Decode(Exchange.Encode(party[0])).Mods[0].Batch == old.Batch, "lossless clipboard");
var legacyFile = Path.Combine("..", "playsets", "PVP Reborn.environment.json");
if (args.Contains("--local") && File.Exists(legacyFile))
{
    var imported = Exchange.Decode(Exchange.ReadFile(legacyFile));
    var roundTrip = Exchange.Decode(Exchange.Encode(imported));
    Check(roundTrip.Mods.Count(m => m.Warning != "") == 3 && !roundTrip.OrderKnown &&
        roundTrip.Mods.Count(m => ulong.TryParse(m.Batch, out var v) && v > 9007199254740991) == 77, "real v2 legacy evidence");
}
if (args.Contains("--local"))
{
    var local = Scanner.Read("自检");
    Console.WriteLine($"Real {local.Data.Source} {local.Data.Mods.Length} enabled, {local.Data.Mods.Count(m => m.Batch != "")} batches, {local.Data.Mods.Count(m => m.Warning != "")} issues, {local.Data.Warning}");
    var shared = Exchange.FileText(local.Data);
    Check(local.Data.Mods.Length > 0 && local.Data.Mods.All(m => m.Batch != "") && local.Data.Build != "" && !local.Conflict, "Steam and official launcher");
    Check(!shared.Contains(@":\") && !shared.Contains("SteamLibrary") && !shared.Contains("subscribedby"), "no paths or accounts");
    var aPath = Path.Combine("..", "playsets", "PVP Reborn.4.6-DWOF.json");
    var bPath = Path.Combine("..", "playsets", "PVP Reborn.4.6-DWOF-BPV.json");
    if (File.Exists(aPath) && File.Exists(bPath))
    {
        var first = Scanner.Read("A", export: aPath).Data;
        var second = Scanner.Read("B", export: bPath).Data;
        var changes = Comparison.Run([first, second]);
        Check(changes.All(x => x.Id != "@order") && changes.Single(x => x.Reason.Contains("启用状态不同")).Id == "3556222090", "real BPV insertion without cascading order alerts");
    }
    Console.WriteLine($"Exchange: {Exchange.Encode(local.Data).Length} characters");
}
var roster = new Roster();
Check(roster.Add(party[1]) == Admission.Added && roster.Add(party[1]) == Admission.Duplicate
    && roster.Add(resolved) == Admission.Confirm && roster.Add(resolved, true) == Admission.Replaced
    && roster.Add(party[1]) == Admission.Older && roster.Items.Count == 1, "one current record per player");
var temp = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "concord-" + Guid.NewGuid()));
try
{
    var store = new History(temp.FullName);
    store.Save(resolved); store.Save(resolved with { Time = resolved.Time.AddSeconds(2) });
    Check(store.List().Count == 1, "history merges unchanged environment");
    store.Save(party[0]);
    Check(store.List().Count == 2, "history retains changes");
}
finally { temp.Delete(true); }
var demo = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "concord-" + Guid.NewGuid()));
try
{
    var sub = demo.CreateSubdirectory("mod");
    var file = Path.Combine(sub.FullName, "a.txt");
    File.WriteAllText(file, "abc");
    var sample = new Scan(Player("甲", old), new() { { old.Id, sub.FullName } }, "", "");
    Scan Hash(bool force = false) => Fingerprint.Run(sample, demo.FullName, null, force, null, default);
    var hash = Hash().Data.Mods[0].Hash;
    Check(hash.Length == 64 && Hash().Data.Mods[0].Reused == 1, "incremental reuse");
    var t = File.GetLastWriteTimeUtc(file);
    File.WriteAllText(file, "def"); File.SetLastWriteTimeUtc(file, t);
    using var stop = new CancellationTokenSource(); stop.Cancel();
    try { Fingerprint.Run(sample, demo.FullName, null, true, null, stop.Token); Check(false, "cancel"); }
    catch (OperationCanceledException) { Check(sample.Data.Mods[0].Hash == "", "cancel leaves original unchanged"); }
    Check(Hash(true).Data.Mods[0].Hash != hash, "forced check detects same length and timestamp change");
}
finally { demo.Delete(true); }
if (args.Contains("--measure"))
{
    var sw = System.Diagnostics.Stopwatch.StartNew();
    var scan = Scanner.Read("实测");
    Console.WriteLine($"Quick {sw.ElapsedMilliseconds}ms");
    Check(scan.Directories.Values.All(p => Directory.GetParent(p)?.Name == "281990"), "limited to Workshop folders");
    var cacheFolder = Path.Combine(AppContext.BaseDirectory, "bench");
    foreach (bool full in new[] { true, false })
    {
        sw.Restart();
        var result = Fingerprint.Run(scan, cacheFolder, null, full, null, default).Data;
        Console.WriteLine($"{(full ? "Full" : "Warm")} {sw.ElapsedMilliseconds}ms {result.Mods.Sum(m => m.Files)} files {result.Mods.Sum(m => m.Bytes)} bytes {result.Mods.Sum(m => m.Reused)} reused {result.Mods.Count(m => m.Hash == "")} incomplete");
    }
    var hundred = Enumerable.Range(0, 10).Select(i => Player($"Player{i}", Enumerable.Range(1, 100).Select(k => old with { Id = k.ToString() }).ToArray())).ToArray();
    sw.Restart();
    Check(Comparison.Run(hundred).Count == 0, "10 x 100");
    Console.WriteLine($"Compare {sw.ElapsedMilliseconds}ms");
}
var pub = WorkshopUpdate.Parse("""{"response":{"publishedfiledetails":[{"result":1,"publishedfileid":"100","consumer_app_id":281990,"time_updated":600},{"result":1,"publishedfileid":"200","consumer_app_id":11,"time_updated":300}]}}""");
Check(pub.Count == 1 && pub["100"] == 600, "online lookup ignores unrelated game; leaves offline records intact");
var legacyBrowser = Exchange.Decode("""{"Format":"stellaris-playset-environment/v3","GeneratedAtUtc":"2026-12-20T00:00:00Z","EnabledMods":[{"SteamId":"100","Position":0,"DisplayName":"A","LocalDescriptor":{"Exists":true},"LocalWorkshopManifest":{"Manifest":"1256707777777777777"}}]}""");
Check(!legacyBrowser.CompleteList && !legacyBrowser.OrderKnown && legacyBrowser.Mods.Single().Batch == "1256707777777777777", "v3 imports partial evidence");
bool Reject(string raw) { try { Exchange.Decode(raw); return false; } catch { return true; } }
Check(Reject(Exchange.Encode(party[0])[..^4]), "truncated clipboard");
Check(Reject(Exchange.FileText(Player("甲", old, old))), "duplicate IDs rejected");
Check(Comparison.Run([Player("A", b, c), Player("B", c, b), Player("C", b, c), Player("D", old)]).Any(x => x.Id == "@order"), "subgroup order is not lost");
Check(Comparison.Run([Player("A", b, c), Player("B", c, b), Player("C", b, c)]).Single(x => x.Id == "@order").Actions.Single().Player == "B", "order majority uses actual whole sequence");
Check(Comparison.Run([Player("A", b, c, old), Player("B", c, b, old), Player("C", b, c, old), Player("D", old, c, b)]).Single(x => x.Id == "@order").Actions.Length == 0, "2:1:1 no fabricated majority");
Check(Comparison.Run([Player("A", newer), Player("B", old), Player("C", old with { Updated = 99 })]).Single().Actions.Length == 0, "conflicting timestamps suppress advice");
Check(Comparison.Run([Player("A", b with { Warning = "missing" }), Player("B", b with { Warning = "missing" })]).Single().Actions.Length == 2, "shared missing descriptor is not clean");
Check(Comparison.Run([Player("A", old), Player("B", old with { Name = "new label" })]).Count == 0, "display name only");
Check(Comparison.Run([Player("A", old), Player("B", old) with { Build = "2" }]).Single().Id == "@game", "game builds");
Check(Reject("""{"Format":"StellarisConcord/1","Player":"X","Playset":"demo","Build":"1","Mods":[]}"""), "new snapshot must include time and scope");
Console.WriteLine($"{checks} checks passed");
