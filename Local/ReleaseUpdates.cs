// SPDX-License-Identifier: GPL-3.0-only
using System.Net.Http.Headers;
using System.Text;
using System.Diagnostics;
using System.Security.Cryptography;

namespace SMT;

public enum UpdateSourceChoice { Automatic, GitHub, GhProxy, GhProxyNet, CustomMirror }

public sealed record UpdateRoute(string Name, Uri Manifest, Uri Signature, Uri PackageRoot)
{
    public Uri Package(VerifiedUpdate release, UpdateAsset asset) =>
        new(PackageRoot.AbsoluteUri.TrimEnd('/') + "/" + Uri.EscapeDataString(release.Tag) + "/" + Uri.EscapeDataString(asset.Name));
}

public sealed record UpdateOffer(VerifiedUpdate Release, IReadOnlyList<Uri> Packages, string SourceName, string RouteSummary);

public enum RouteState { Verified, Missing, Error }
public sealed record RouteResult(UpdateRoute Route, VerifiedUpdate? Release, RouteState State, string Message, long Milliseconds);
public sealed record UpdateCheck(UpdateOffer? Offer, RouteResult[] Results, string Message);
public sealed record Transfer(string Host, long Received, long Total, int Attempt);
public sealed class ReleaseUpdates
{
    static readonly UpdateRoute GitHub = new("GitHub",
        new("https://raw.githubusercontent.com/whystars/StellarisMultiplayerToolkit/main/updates/smt/update.json"),
        new("https://raw.githubusercontent.com/whystars/StellarisMultiplayerToolkit/main/updates/smt/update.sig"),
        new("https://github.com/whystars/StellarisMultiplayerToolkit/releases/download/"));
    static readonly UpdateRoute GhProxy = new("gh-proxy.com",
        new("https://gh-proxy.com/https://raw.githubusercontent.com/whystars/StellarisMultiplayerToolkit/main/updates/smt/update.json"),
        new("https://gh-proxy.com/https://raw.githubusercontent.com/whystars/StellarisMultiplayerToolkit/main/updates/smt/update.sig"),
        new("https://gh-proxy.com/https://github.com/whystars/StellarisMultiplayerToolkit/releases/download/"));
    static readonly UpdateRoute GhProxyNet = new("ghproxy.net",
        new("https://ghproxy.net/https://raw.githubusercontent.com/whystars/StellarisMultiplayerToolkit/main/updates/smt/update.json"),
        new("https://ghproxy.net/https://raw.githubusercontent.com/whystars/StellarisMultiplayerToolkit/main/updates/smt/update.sig"),
        new("https://ghproxy.net/https://github.com/whystars/StellarisMultiplayerToolkit/releases/download/"));
    static readonly UpdateRoute[] DefaultRoutes = [GitHub, GhProxy, GhProxyNet];

    public static IReadOnlyList<UpdateRoute> BuiltIns { get; } = Array.AsReadOnly(DefaultRoutes);
    static readonly HttpClient SharedClient = CreateClient();
    readonly HttpClient client;
    readonly string publicKey;
    readonly IReadOnlyList<UpdateRoute> routes;

    public ReleaseUpdates(HttpClient? client = null, string? publicKey = null, IReadOnlyList<UpdateRoute>? routes = null)
    {
        this.client = client ?? SharedClient;
        this.publicKey = publicKey ?? UpdateManifest.TrustedPublicKey;
        this.routes = routes ?? DefaultRoutes;
    }

    static HttpClient CreateClient()
    {
        var client = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SMT/1.0");
        client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };
        return client;
    }

    public async Task<UpdateOffer> CheckAsync(UpdateSourceChoice choice, string mirror, bool installed, CancellationToken token = default)
    {
        var check = await ProbeAsync(choice, mirror, installed, token);
        return check.Offer ?? throw new InvalidDataException(check.Message);
    }

    public async Task<UpdateCheck> ProbeAsync(UpdateSourceChoice choice, string mirror, bool installed, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var selected = SelectRoutes(choice, mirror);
        if (selected.Count == 0) throw new InvalidDataException("请填写有效的 HTTPS 镜像地址，不含账号、查询参数或片段。");
        var results = await Task.WhenAll(selected.Select(route => ReadRouteAsync(route, token)));
        token.ThrowIfCancellationRequested();
        var valid = results.Where(r => r.Release != null).OrderByDescending(r => r.Release!.Version,
            Comparer<string>.Create((a, b) => UpdateManifest.IsNewer(a, b) ? 1 : UpdateManifest.IsNewer(b, a) ? -1 : 0))
            .ThenBy(r => r.Milliseconds).ToArray();
        if (valid.Length == 0)
        {
            string message = results.All(r => r.State == RouteState.Missing)
                ? "所选线路未找到 SMT 发布清单。请稍后重试或切换线路。"
                : "没有取得可验证的发布清单。请查看线路详情，稍后重试。";
            return new(null, results, message);
        }
        var latest = valid[0];
        var release = latest.Release!;
        if (valid.Any(r => r.Release!.Version == release.Version && r.Release != release))
            return new(null, results, "同一版本的签名清单内容冲突，已停止更新。");
        var asset = installed ? release.Installer : release.Portable;
        // All fallback URLs use the chosen signed tag, filename and digest, even on a stale mirror.
        var packages = valid.Concat(results.Where(r => r.Release == null))
            .Select(r => r.Route.Package(release, asset)).Distinct().ToArray();
        string summary = string.Join("；", results.Select(r => $"{r.Route.Name} {r.Message}"));
        return new(new(release, packages, latest.Route.Name, summary), results, summary);
    }

    IReadOnlyList<UpdateRoute> SelectRoutes(UpdateSourceChoice choice, string mirror)
    {
        if (choice == UpdateSourceChoice.Automatic) return routes;
        if (choice == UpdateSourceChoice.GitHub) return [routes.FirstOrDefault(route => route.Name == GitHub.Name) ?? GitHub];
        if (choice == UpdateSourceChoice.GhProxy) return [routes.FirstOrDefault(route => route.Name == GhProxy.Name) ?? GhProxy];
        if (choice == UpdateSourceChoice.GhProxyNet) return [routes.FirstOrDefault(route => route.Name == GhProxyNet.Name) ?? GhProxyNet];
        return TryCustomMirror(mirror, out var custom) ? [custom!] : [];
    }

    async Task<RouteResult> ReadRouteAsync(UpdateRoute route, CancellationToken token)
    {
        var clock = Stopwatch.StartNew();
        RouteResult Fail(string message, RouteState state = RouteState.Error) =>
            new(route, null, state, message, clock.ElapsedMilliseconds);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(7));
        bool haveManifest = false;
        try
        {
            var payload = await ReadBytesAsync(route.Manifest, 64 * 1024, timeout.Token);
            haveManifest = true;
            var signature = await ReadBytesAsync(route.Signature, 256, timeout.Token);
            var verified = Verify(payload, signature);
            return verified == null ? Fail("清单或签名无效") :
                new(route, verified, RouteState.Verified, $"v{verified.Version}", clock.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return Fail("连接超时"); }
        catch (HttpRequestException e) when (e.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return haveManifest ? Fail("缺少签名文件") : Fail("未找到清单", RouteState.Missing);
        }
        catch (HttpRequestException e) { return Fail(e.StatusCode == null ? "无法连接" : $"HTTP {(int)e.StatusCode}"); }
        catch (IOException) { return Fail("连接中断"); }
        catch (Exception e) when (e is InvalidDataException or FormatException or ArgumentException)
        { return Fail(e.Message); }
    }

    async Task<byte[]> ReadBytesAsync(Uri uri, int maximumBytes, CancellationToken token)
    {
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(null, null, response.StatusCode);
        if (response.Content.Headers.ContentLength is long length && length > maximumBytes)
            throw new InvalidDataException("更新清单超过允许大小。");
        await using var input = await response.Content.ReadAsStreamAsync(token);
        using var output = new MemoryStream(Math.Min(maximumBytes, 4096));
        var block = new byte[4096];
        while (true)
        {
            int read = await input.ReadAsync(block, token);
            if (read == 0) break;
            if (output.Length + read > maximumBytes) throw new InvalidDataException("更新清单超过允许大小。");
            output.Write(block, 0, read);
        }
        return output.ToArray();
    }

    VerifiedUpdate? Verify(byte[] payload, byte[] signatureText)
    {
        if (payload.Length is 0 or > 64 * 1024 || signatureText.Length > 256) return null;
        byte[] signature;
        try { signature = Convert.FromBase64String(Encoding.ASCII.GetString(signatureText).Trim()); }
        catch (FormatException) { return null; }
        return UpdateManifest.Verify(payload, signature, publicKey);
    }

    public static bool TryCustomMirror(string value, out UpdateRoute? route)
    {
        route = null;
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var root) || root.Scheme != "https" ||
            root.Host.Length == 0 || !string.IsNullOrEmpty(root.UserInfo) || !string.IsNullOrEmpty(root.Query) || !string.IsNullOrEmpty(root.Fragment)) return false;
        string baseUrl = root.AbsoluteUri.TrimEnd('/') + "/";
        route = new("自定义镜像", new(baseUrl + "latest/update.json"), new(baseUrl + "latest/update.sig"), root);
        return true;
    }

    public async Task<string> DownloadVerifiedAsync(UpdateOffer offer, UpdateAsset asset, string destination,
        CancellationToken token = default, IProgress<Transfer>? progress = null)
    {
        if (asset != offer.Release.Portable && asset != offer.Release.Installer)
            throw new InvalidDataException("下载目标与发布清单不一致。");
        var errors = new List<string>();
        foreach (var source in offer.Packages)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                await DownloadAsync(source, asset, destination, token, progress, errors.Count + 1);
                return destination;
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { errors.Add($"{source.Host} 连接超时"); }
            catch (HttpRequestException e)
            {
                errors.Add(e.StatusCode == null ? $"{source.Host} 连接中断" : $"{source.Host} HTTP {(int)e.StatusCode}");
            }
            catch (InvalidDataException e) { errors.Add($"{source.Host} {e.Message}"); }
        }
        token.ThrowIfCancellationRequested();
        throw new InvalidDataException("下载未完成。" + string.Join("；", errors));
    }

    async Task DownloadAsync(Uri source, UpdateAsset asset, string destination, CancellationToken token,
        IProgress<Transfer>? progress, int attempt)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(token);
        idle.CancelAfter(TimeSpan.FromSeconds(15));
        progress?.Report(new(source.Host, 0, asset.Size, attempt));
        using var response = await client.GetAsync(source, HttpCompletionOption.ResponseHeadersRead, idle.Token);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long length && length != asset.Size)
            throw new InvalidDataException("文件大小不符");
        await using var input = await response.Content.ReadAsStreamAsync(idle.Token);
        var temp = destination + "." + Guid.NewGuid().ToString("N") + ".download";
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var block = new byte[64 * 1024];
            long total = 0;
            var clock = Stopwatch.StartNew();
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, block.Length, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                while (true)
                {
                    idle.CancelAfter(TimeSpan.FromSeconds(15));
                    int n;
                    try { n = await input.ReadAsync(block, idle.Token); }
                    catch (IOException e) { throw new HttpRequestException("连接中断", e); }
                    if (n == 0) break;
                    total += n;
                    if (total > asset.Size) throw new InvalidDataException("文件超过清单大小");
                    hash.AppendData(block, 0, n);
                    await output.WriteAsync(block.AsMemory(0, n), token);
                    if (clock.ElapsedMilliseconds >= 100 || total == asset.Size)
                    {
                        progress?.Report(new(source.Host, total, asset.Size, attempt));
                        clock.Restart();
                    }
                }
                if (total != asset.Size || Convert.ToHexStringLower(hash.GetHashAndReset()) != asset.Sha256)
                    throw new InvalidDataException("下载不完整或 SHA-256 不符");
                await output.FlushAsync(token);
            }
            token.ThrowIfCancellationRequested();
            File.Move(temp, destination, true);
        }
        finally { File.Delete(temp); }
    }
}
