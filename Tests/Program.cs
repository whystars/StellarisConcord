// SPDX-License-Identifier: GPL-3.0-only
using SMT;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

// Make a fresh synthetic profile once, then verify byte preservation in each native update case.
if (args is ["--create-update-fixture", var sampleProfile])
{
    if (!Path.IsPathFullyQualified(sampleProfile) || Path.Exists(sampleProfile))
        throw new IOException("Test profile requires a fresh directory.");
    var db = new History(sampleProfile);
    var scan = new Snapshot("测试玩家", "模拟播放集", "120", [new Mod("100", "归航")]);
    db.SetPinned(db.Save(scan), true, scan.Time);
    File.WriteAllText(Path.Combine(sampleProfile, "settings.json"), """{"Player":"测试玩家","Theme":"夜间"}""");
    var backup = Directory.CreateDirectory(Path.Combine(sampleProfile, "NameBackups"));
    File.WriteAllText(Path.Combine(backup.FullName, "20261201-100000-0000000.txt"), "name=\"Noob\"");
    return;
}

if (args is ["--symbols", var desktopAssembly])
{
    PackageChecks.VerifySymbols(desktopAssembly);
    return;
}

if (args is ["--package", var version, var fileName, ..] && args.Length is 3 or 4)
{
    PackageChecks.Verify(version, fileName, args.Length == 4 ? args[3] : null);
    return;
}

if (args is ["--verify-release", var expectedVersion, var destination, var routeName])
{
    var source = Enum.Parse<UpdateSourceChoice>(routeName);
    if (!Enum.IsDefined(source) || source == UpdateSourceChoice.CustomMirror) throw new ArgumentException("Expected a built-in route.");
    if (Directory.Exists(destination)) throw new IOException("Choose a fresh output folder.");
    Directory.CreateDirectory(destination);
    var updater = new ReleaseUpdates();
    foreach (bool installed in new[] { false, true })
    {
        var offer = await updater.CheckAsync(source, "", installed);
        if (offer.Release.Version != expectedVersion) throw new InvalidDataException("Unexpected signed version " + offer.Release.Version);
        var asset = installed ? offer.Release.Installer : offer.Release.Portable;
        string target = Path.Combine(destination, asset.Name);
        await updater.DownloadVerifiedAsync(offer, asset, target);
        Console.WriteLine($"PASS {source} signed v{expectedVersion} {asset.Name} {asset.Size} bytes {asset.Sha256}");
    }
    return;
}

if (args is ["--probe-updates"])
{
    var report = await new ReleaseUpdates().ProbeAsync(UpdateSourceChoice.Automatic, "", false);
    foreach (var line in report.Results)
        Console.WriteLine($"{line.Route.Name} {line.State} {line.Message} {line.Milliseconds}ms");
    Console.WriteLine(report.Message);
    return;
}

int checks = 0;
void Check(bool ok, string label)
{
    if (!ok) throw new Exception("FAIL " + label);
    Console.WriteLine("PASS " + label);
    checks++;
}

EvidenceChecks.Run(Check);
ProfileChecks.Run(Check);
HistoryChecks.Run(Check);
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
var storage = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "smt-storage-" + Guid.NewGuid()));
try
{
    var app = storage.CreateSubdirectory("测试 Portable").FullName;
    var profile = storage.CreateSubdirectory("Local").FullName;
    var data = Path.Combine(app, "Data", "SMT");
    var oldData = Path.Combine(app, "Data");
    Directory.CreateDirectory(oldData);
    File.WriteAllText(Path.Combine(oldData, "settings.json"), "untouched");
    Check(AppStorage.Resolve(app, profile, null) == (true, data), "plain desktop output isolates portable data");
    var nested = Path.Combine(data, "App", "0.2.0-beta.0");
    Directory.CreateDirectory(nested);
    Check(AppStorage.Resolve(nested, profile, data) == (true, data), "native launcher shares version-independent data");
    Check(AppStorage.Resolve(app, profile, oldData) == (true, data), "ignore unrelated portable environment variable");
    File.WriteAllText(Path.Combine(app, "installed.mode"), "SMT installed edition");
    Check(AppStorage.Resolve(app, profile, data) == (false, Path.Combine(profile, "SMT")), "installed app always uses local application data");
    Check(File.ReadAllText(Path.Combine(oldData, "settings.json")) == "untouched", "legacy settings remain untouched");
}
finally { storage.Delete(true); }

var roster = new Roster();
Check(roster.Add(party[1]) == Admission.Added && roster.Add(party[1]) == Admission.Duplicate
    && roster.Add(resolved) == Admission.Confirm && roster.Add(resolved, true) == Admission.Replaced
    && roster.Add(party[1]) == Admission.Older && roster.Items.Count == 1, "one current record per player");
var temp = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "smt-" + Guid.NewGuid()));
try
{
    var store = new History(temp.FullName);
    store.Save(resolved); store.Save(resolved with { Time = resolved.Time.AddSeconds(2) });
    Check(store.List().Count == 1, "history merges unchanged environment");
    store.Save(party[0]);
    Check(store.List().Count == 2, "history retains changes");
}
finally { temp.Delete(true); }
var demo = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "smt-" + Guid.NewGuid()));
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
    var env = EnvironmentFingerprint.Measure(Path.Combine(scan.Library, "steamapps", "common", "Stellaris"),
        scan.Data.Build, scan.Data.Mods.Select(m => scan.Directories[m.Id]).ToArray());
    var report = env.AttachTo(scan.Data);
    var sent = Exchange.Encode(report);
    Check(Exchange.Decode(sent).Mods.Select(m => m.Effective).SequenceEqual(report.Mods.Select(m => m.Effective)),
        "real mod evidence preserved in exchange");
    Console.WriteLine($"Full report {Encoding.UTF8.GetByteCount(Exchange.FileText(report))} bytes, clipboard {sent.Length} characters");
    Snapshot? previous = null;
    foreach (bool full in new[] { true, false })
    {
        sw.Restart();
        var result = Fingerprint.Run(scan with { Data = report }, cacheFolder, null, full, null, default).Data;
        Console.WriteLine($"{(full ? "Full" : "Warm")} {sw.ElapsedMilliseconds}ms {result.Mods.Sum(m => m.Files)} files {result.Mods.Sum(m => m.Bytes)} bytes {result.Mods.Sum(m => m.Reused)} reused {result.Mods.Count(m => m.Hash == "")} incomplete");
        Check(result.Mods.All(m => m.Hash.Length == 64), "complete file coverage");
        if (previous != null)
            Check(previous.Mods.Select(m => m.Hash).SequenceEqual(result.Mods.Select(m => m.Hash)) &&
                result.Mods.All(m => m.Files == m.Reused), "all cached files match forced scan");
        previous = result;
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
var token = EnvironmentToken.Encode("1", new string('A', 64));
var measured = party[0] with { EnvironmentToken = token };
var encoded = Exchange.Encode(measured);
Check(encoded.StartsWith("SMT1:") && Exchange.Decode(encoded).EnvironmentToken == token &&
    Exchange.Decode(Exchange.FileText(measured)).EnvironmentToken == token, "SMT token preserved via clipboard and file");
Check(Reject(Exchange.FileText(measured with { Format = "StellarisConcord/1" })) &&
    Reject("SC1:" + encoded[5..]), "legacy files and clipboard rejected");
Check(Reject(Exchange.FileText(measured with { Build = "2" })) &&
    Reject(Exchange.FileText(measured with { CompleteList = false })) &&
    Reject(Exchange.FileText(measured with { OrderKnown = false })), "invalid environment scope refused");
Check(Reject(Exchange.FileText(measured with { EnvironmentToken = "2.1." + new string('A', 64) })) &&
    Reject(Exchange.FileText(measured with { EnvironmentToken = token[..^1] })), "old and partial fingerprints refused");
var newerMeasured = Player("B", newer, b, c) with { EnvironmentToken = token };
var batchOnly = Comparison.Run([measured, newerMeasured]).Single();
Check(batchOnly.Actions.Length == 0 && batchOnly.Detail.Contains("环境指纹一致"),
    "matching fingerprints retain batch evidence without recommending a reinstall");
Check(Comparison.Run([measured, newerMeasured with { EnvironmentToken = null }]).Single().Actions.Length == 1,
    "unmeasured environment does not suppress update advice");
Check(EnvironmentToken.Summarize([measured, newerMeasured with { Build = "2" }]).Match == null &&
    EnvironmentToken.Summarize([measured, newerMeasured with { EnvironmentToken = token[..^1] + "F" }]).Match == false,
    "different builds are inconclusive and matching short prefixes are not enough");
using (var signer = ECDsa.Create(ECCurve.CreateFromFriendlyName("nistP256")))
{
    var publicKey = signer.ExportSubjectPublicKeyInfoPem();
    byte[] payload = Encoding.UTF8.GetBytes("""{"schema":1,"version":"0.2.0-beta.2","tag":"v0.2.0-beta.2","notes":"Preview","portable":{"name":"SMT-Portable-x64.exe","size":1234,"sha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"},"installer":{"name":"SMT-Setup-x64.exe","size":5678,"sha256":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"}}""");
    byte[] signature = signer.SignData(payload, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
    var verified = UpdateManifest.Verify(payload, signature, publicKey);
    Check(verified?.Version == "0.2.0-beta.2" && verified.Portable.Size == 1234, "signed update manifest accepted");
    payload[15] ^= 1;
    Check(UpdateManifest.Verify(payload, signature, publicKey) == null, "tampered update manifest rejected");
    Check(UpdateManifest.IsNewer("0.2.0-beta.2", "0.2.0-beta.1"), "newer preview found");
    Check(UpdateManifest.IsNewer("0.2.0", "0.2.0-beta.2"), "stable release supersedes preview");
    Check(!UpdateManifest.IsNewer("0.2.0-beta.1", "0.2.0-beta.2"), "older preview rejected");
    Check(UpdateManifest.VerifyAsset(Encoding.ASCII.GetBytes("abc"),
        new("SMT-Portable-x64.exe", 3, "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")), "download asset hash verified");

    var packageBytes = Encoding.UTF8.GetBytes("signed package sample");
    var badPackageBytes = Encoding.UTF8.GetBytes("altered package sample");
    var packageHash = Convert.ToHexStringLower(SHA256.HashData(packageBytes));
    byte[] CreateFeed(string version) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        schema = 1,
        version,
        tag = "v" + version,
        notes = "Preview",
        portable = new { name = "SMT-Portable-x64.exe", size = packageBytes.Length, sha256 = packageHash },
        installer = new { name = "SMT-Setup-x64.exe", size = packageBytes.Length, sha256 = packageHash }
    });
    byte[] Sign(byte[] data) => Encoding.ASCII.GetBytes(Convert.ToBase64String(
        signer.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation)));
    var latestFeed = CreateFeed("0.2.0-beta.3");
    var olderFeed = CreateFeed("0.2.0-beta.2");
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
        "https://unit.test/github/download/v0.2.0-beta.3/SMT-Portable-x64.exe" => badPackageBytes,
        "https://unit.test/proxy/download/v0.2.0-beta.3/SMT-Portable-x64.exe" => packageBytes,
        "https://unit.test/limited/download/v0.2.0-beta.3/SMT-Portable-x64.exe" => packageBytes,
        "https://unit.test/custom/v0.2.0-beta.3/SMT-Portable-x64.exe" => packageBytes,
        _ => throw new HttpRequestException("synthetic offline route")
    }));
    var updates = new ReleaseUpdates(updateClient, publicKey, routes);
    var automaticOffer = await updates.CheckAsync(UpdateSourceChoice.Automatic, "", false);
    Check(automaticOffer.Release.Version == "0.2.0-beta.3" && automaticOffer.SourceName == "GitHub",
        "automatic update selects newest valid signed feed");
    Check(automaticOffer.RouteSummary.Contains("ghproxy.net") && automaticOffer.RouteSummary.Contains("403") && automaticOffer.Packages.Count == 3,
        "all built-in routes are checked and HTTP failures are reported");
    var proxyOnly = await updates.CheckAsync(UpdateSourceChoice.GhProxy, "", false);
    Check(proxyOnly.SourceName == "gh-proxy.com" && proxyOnly.Release.Version == "0.2.0-beta.2" && proxyOnly.Packages.Count == 1,
        "manual mirror choice uses only the selected provider");
    var customOffer = await updates.CheckAsync(UpdateSourceChoice.CustomMirror, "https://unit.test/custom", false);
    Check(customOffer.SourceName == "自定义镜像" && customOffer.Release.Version == "0.2.0-beta.3",
        "custom HTTPS mirror remains available");
    try
    {
        await updates.CheckAsync(UpdateSourceChoice.CustomMirror, "http://unit.test/custom", false);
        Check(false, "insecure custom update mirror rejected");
    }
    catch (InvalidDataException) { Check(true, "insecure custom update mirror rejected"); }
    Check(UpdateManifest.IsNewer("0.2.0-beta.1", "0.2.0-beta.0.2"), "development build upgrades to public preview");
    var installedOffer = await updates.CheckAsync(UpdateSourceChoice.GitHub, "", true);
    Check(installedOffer.Packages.Single().AbsolutePath.EndsWith("/SMT-Setup-x64.exe"), "installer uses setup only");
    using var noManifest = new HttpClient(new TestHandler(_ => throw new HttpResponseException(System.Net.HttpStatusCode.NotFound)));
    var absent = await new ReleaseUpdates(noManifest, publicKey, routes).ProbeAsync(UpdateSourceChoice.Automatic,"",false);
    Check(absent.Offer == null && absent.Results.Length == 3 && absent.Results.All(r => r.State == RouteState.Missing),
        "missing SMT manifests are distinct from a successful current version check");
    using var failures = new HttpClient(new TestHandler(uri => uri.AbsolutePath switch
    {
        "/github/update.json" => latestFeed,
        "/github/update.sig" => throw new HttpResponseException(System.Net.HttpStatusCode.NotFound),
        "/proxy/update.json" => latestFeed,
        "/proxy/update.sig" => olderSignature,
        _ => throw new TaskCanceledException("timeout")
    }));
    var invalid = await new ReleaseUpdates(failures, publicKey, routes).ProbeAsync(UpdateSourceChoice.Automatic,"",false);
    Check(invalid.Offer == null && invalid.Results.All(r => r.State == RouteState.Error)
        && invalid.Results.Select(r => r.Message).Distinct().Count() == 3, "absent signature, invalid signature and timeout identified separately");
    var conflicting = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(latestFeed).Replace("Preview","Different"));
    using var inconsistent = new HttpClient(new TestHandler(uri => uri.AbsolutePath switch
    {
        "/github/update.json" => latestFeed, "/github/update.sig" => latestSignature,
        "/proxy/update.json" => conflicting, "/proxy/update.sig" => Sign(conflicting),
        _ => throw new HttpRequestException()
    }));
    var conflict = await new ReleaseUpdates(inconsistent, publicKey, routes).ProbeAsync(UpdateSourceChoice.Automatic,"",false);
    Check(conflict.Offer == null && conflict.Results.Count(r => r.State == RouteState.Verified) == 2 &&
        conflict.Message.Contains("冲突"), "different signed contents for the latest version stop the update");
    using var delayed = new HttpClient(new DelayedFeed(latestFeed, latestSignature));
    var fastest = await new ReleaseUpdates(delayed, publicKey, routes).ProbeAsync(UpdateSourceChoice.Automatic,"",false);
    Check(fastest.Offer?.SourceName == proxyRoute.Name && fastest.Offer.Packages[0].AbsolutePath.StartsWith("/proxy/"),
        "fastest verified equal-version source goes first");
    using var stopProbe = new CancellationTokenSource();
    var probing = new ReleaseUpdates(delayed, publicKey, routes).ProbeAsync(UpdateSourceChoice.Automatic,"",false,stopProbe.Token);
    stopProbe.Cancel();
    try { await probing; Check(false,"cancelled probe"); }
    catch (OperationCanceledException) { Check(true,"cancelled probe is not reported as network failure"); }
    Check(!ReleaseUpdates.TryCustomMirror("https://a:b@example.org", out _) &&
        !ReleaseUpdates.TryCustomMirror("https://example.org/?v=1", out _) &&
        !ReleaseUpdates.TryCustomMirror("https://example.org/#x", out _), "mirror rejects credentials, queries and fragments");
    var downloadFolder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "update-" + Guid.NewGuid()));
    try
    {
        var downloaded = await updates.DownloadVerifiedAsync(automaticOffer, automaticOffer.Release.Portable,
            Path.Combine(downloadFolder.FullName, "package.exe"));
        Check(File.ReadAllBytes(downloaded).SequenceEqual(packageBytes), "download falls back after a package hash mismatch");
        var unchanged = new byte[]{1,2,3};
        File.WriteAllBytes(downloaded, unchanged);
        var events = new List<Transfer>();
        using var stopTransfer = new CancellationTokenSource();
        var callback = new InlineProgress(t =>
        {
            events.Add(t);
            if (t.Received > 0) stopTransfer.Cancel();
        });
        try
        {
            await updates.DownloadVerifiedAsync(customOffer, customOffer.Release.Portable, downloaded, stopTransfer.Token, callback);
            Check(false,"cancelled download");
        }
        catch (OperationCanceledException)
        {
            Check(events.Count >= 2 && events.Last().Received > 0 && File.ReadAllBytes(downloaded).SequenceEqual(unchanged)
                && !downloadFolder.EnumerateFiles("*.download").Any(), "cancel after receiving bytes preserves target and removes partial file");
        }
        events.Clear();
        using var brokenStream = new HttpClient(new InterruptedTransfer(packageBytes));
        await new ReleaseUpdates(brokenStream, publicKey, routes).DownloadVerifiedAsync(automaticOffer,
            automaticOffer.Release.Portable, downloaded, progress: new InlineProgress(events.Add));
        Check(events.Count(t => t.Received == 0) == 2 && events.Last().Attempt == 2 && events.Last().Received == packageBytes.Length
            && File.ReadAllBytes(downloaded).SequenceEqual(packageBytes) && !downloadFolder.EnumerateFiles("*.download").Any(),
            "interrupted stream retries on next route and reports verified file size");
        using var badClient = new HttpClient(new TestHandler(uri => uri.AbsoluteUri switch
        {
            "https://unit.test/github/update.json" => latestFeed,
            "https://unit.test/github/update.sig" => latestSignature,
            "https://unit.test/github/download/v0.2.0-beta.3/SMT-Portable-x64.exe" => badPackageBytes,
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
Check(Reject("""{"Format":"SMT/1","Player":"X","Playset":"demo","Build":"1","Mods":[]}"""), "new snapshot must include time and scope");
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
