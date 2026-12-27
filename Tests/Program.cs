// SPDX-License-Identifier: GPL-3.0-only
using Concord;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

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
if (args.Contains("--local"))
{
    var local = Scanner.Read("自检");
    Console.WriteLine($"Real {local.Data.Source} {local.Data.Mods.Length} enabled, {local.Data.Mods.Count(m => m.Batch != "")} batches, {local.Data.Mods.Count(m => m.Warning != "")} issues, {local.Data.Warning}");
    var shared = Exchange.FileText(local.Data);
    Check(local.Data.Mods.Length > 0 && local.Data.Mods.All(m => m.Batch != "") && local.Data.Build != "" && !local.Conflict, "Steam and official launcher");
    Check(!shared.Contains(@":\") && !shared.Contains("SteamLibrary") && !shared.Contains("subscribedby"), "no paths or accounts");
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
bool Reject(string raw) { try { Exchange.Decode(raw); return false; } catch { return true; } }
Check(Reject("""{"Format":"unsupported","Items":[]}"""), "unrecognized exchange schema rejected");
using (var signer = ECDsa.Create(ECCurve.CreateFromFriendlyName("nistP256")))
{
    var publicKey = signer.ExportSubjectPublicKeyInfoPem();
    byte[] payload = Encoding.UTF8.GetBytes("""{"schema":1,"version":"0.1.0-beta.2","tag":"v0.1.0-beta.2","notes":"Preview","portable":{"name":"StellarisConcord-Portable-x64.exe","size":1234,"sha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"},"installer":{"name":"StellarisConcord-Setup-x64.exe","size":5678,"sha256":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"}}""");
    byte[] signature = signer.SignData(payload, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
    var verified = UpdateManifest.Verify(payload, signature, publicKey);
    Check(verified?.Version == "0.1.0-beta.2" && verified.Portable.Size == 1234, "signed update manifest accepted");
    payload[15] ^= 1;
    Check(UpdateManifest.Verify(payload, signature, publicKey) == null, "tampered update manifest rejected");
    Check(UpdateManifest.IsNewer("0.1.0-beta.2", "0.1.0-beta.1"), "newer preview found");
    Check(UpdateManifest.IsNewer("0.1.0", "0.1.0-beta.2"), "stable release supersedes preview");
    Check(!UpdateManifest.IsNewer("0.1.0-beta.1", "0.1.0-beta.2"), "older preview rejected");
    Check(UpdateManifest.VerifyAsset(Encoding.ASCII.GetBytes("abc"),
        new("StellarisConcord-Portable-x64.exe", 3, "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")), "download asset hash verified");

    var packageBytes = Encoding.UTF8.GetBytes("signed package sample");
    var badPackageBytes = Encoding.UTF8.GetBytes("altered package sample");
    var packageHash = Convert.ToHexStringLower(SHA256.HashData(packageBytes));
    byte[] CreateFeed(string version) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        schema = 1,
        version,
        tag = "v" + version,
        notes = "Preview",
        portable = new { name = "StellarisConcord-Portable-x64.exe", size = packageBytes.Length, sha256 = packageHash },
        installer = new { name = "StellarisConcord-Setup-x64.exe", size = packageBytes.Length, sha256 = packageHash }
    });
    byte[] Sign(byte[] data) => Encoding.ASCII.GetBytes(Convert.ToBase64String(
        signer.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation)));
    var latestFeed = CreateFeed("0.1.0-beta.3");
    var olderFeed = CreateFeed("0.1.0-beta.2");
    var latestSignature = Sign(latestFeed);
    var olderSignature = Sign(olderFeed);
    var githubRoute = new UpdateRoute("GitHub", new("https://unit.test/github/update.json"),
        new("https://unit.test/github/update.sig"), new("https://unit.test/github/download/"));
    var proxyRoute = new UpdateRoute("gh-proxy.com", new("https://unit.test/proxy/update.json"),
        new("https://unit.test/proxy/update.sig"), new("https://unit.test/proxy/download/"));
    var limitedRoute = new UpdateRoute("ghproxy.net", new("https://unit.test/limited/update.json"),
        new("https://unit.test/limited/update.sig"), new("https://unit.test/limited/download/"));
    var routes = new[] { githubRoute, proxyRoute, limitedRoute };
    using var updateClient = new HttpClient(new TestHandler(uri => uri.AbsoluteUri switch
    {
        "https://unit.test/github/update.json" => latestFeed,
        "https://unit.test/github/update.sig" => latestSignature,
        "https://unit.test/proxy/update.json" => olderFeed,
        "https://unit.test/proxy/update.sig" => olderSignature,
        "https://unit.test/limited/update.json" => throw new HttpResponseException(System.Net.HttpStatusCode.Forbidden),
        "https://unit.test/custom/latest/update.json" => latestFeed,
        "https://unit.test/custom/latest/update.sig" => latestSignature,
        "https://unit.test/github/download/v0.1.0-beta.3/StellarisConcord-Portable-x64.exe" => badPackageBytes,
        "https://unit.test/proxy/download/v0.1.0-beta.3/StellarisConcord-Portable-x64.exe" => packageBytes,
        "https://unit.test/limited/download/v0.1.0-beta.3/StellarisConcord-Portable-x64.exe" => packageBytes,
        "https://unit.test/custom/v0.1.0-beta.3/StellarisConcord-Portable-x64.exe" => packageBytes,
        _ => throw new HttpRequestException("synthetic offline route")
    }));
    var updates = new ReleaseUpdates(updateClient, publicKey, routes);
    var automaticOffer = await updates.CheckAsync(UpdateSourceChoice.Automatic, "", false);
    Check(automaticOffer.Release.Version == "0.1.0-beta.3" && automaticOffer.SourceName == "GitHub",
        "automatic update selects newest valid signed feed");
    Check(automaticOffer.RouteSummary.Contains("ghproxy.net") && automaticOffer.RouteSummary.Contains("403") && automaticOffer.Packages.Count == 3,
        "all built-in routes are checked and HTTP failures are reported");
    var proxyOnly = await updates.CheckAsync(UpdateSourceChoice.GhProxy, "", false);
    Check(proxyOnly.SourceName == "gh-proxy.com" && proxyOnly.Release.Version == "0.1.0-beta.2" && proxyOnly.Packages.Count == 1,
        "manual mirror choice uses only the selected provider");
    var customOffer = await updates.CheckAsync(UpdateSourceChoice.CustomMirror, "https://unit.test/custom", false);
    Check(customOffer.SourceName == "自定义镜像" && customOffer.Release.Version == "0.1.0-beta.3",
        "custom HTTPS mirror remains available");
    try
    {
        await updates.CheckAsync(UpdateSourceChoice.CustomMirror, "http://unit.test/custom", false);
        Check(false, "insecure custom update mirror rejected");
    }
    catch (InvalidDataException) { Check(true, "insecure custom update mirror rejected"); }
    var downloadFolder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "update-" + Guid.NewGuid()));
    try
    {
        var downloaded = await updates.DownloadVerifiedAsync(automaticOffer, automaticOffer.Release.Portable,
            Path.Combine(downloadFolder.FullName, "package.exe"));
        Check(File.ReadAllBytes(downloaded).SequenceEqual(packageBytes), "download falls back after a package hash mismatch");
        using var badClient = new HttpClient(new TestHandler(uri => uri.AbsoluteUri switch
        {
            "https://unit.test/github/update.json" => latestFeed,
            "https://unit.test/github/update.sig" => latestSignature,
            "https://unit.test/github/download/v0.1.0-beta.3/StellarisConcord-Portable-x64.exe" => badPackageBytes,
            _ => throw new HttpRequestException("missing")
        }));
        var singleRouteUpdates = new ReleaseUpdates(badClient, publicKey, [githubRoute]);
        var singleOffer = await singleRouteUpdates.CheckAsync(UpdateSourceChoice.Automatic, "", false);
        try
        {
            await singleRouteUpdates.DownloadVerifiedAsync(singleOffer, singleOffer.Release.Portable,
                Path.Combine(downloadFolder.FullName, "bad.exe"));
            Check(false, "tampered update package rejected");
        }
        catch (InvalidDataException) { Check(!File.Exists(Path.Combine(downloadFolder.FullName, "bad.exe")), "tampered update package rejected"); }
    }
    finally { downloadFolder.Delete(true); }
}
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

sealed class TestHandler(Func<Uri, byte[]> response) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            var bytes = response(request.RequestUri ?? throw new InvalidOperationException("Missing request URI."));
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        }
        catch (HttpResponseException error)
        { return Task.FromResult(new HttpResponseMessage(error.Status) { Content = new StringContent("synthetic failure") }); }
    }
}

sealed class HttpResponseException(System.Net.HttpStatusCode status) : Exception
{
    public System.Net.HttpStatusCode Status { get; } = status;
}
