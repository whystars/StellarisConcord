// SPDX-License-Identifier: GPL-3.0-only
using System.Net.Http.Headers;
using System.Text;
using Concord;

namespace Concord;

public enum UpdateSourceChoice { Automatic, GitHub, GhProxy, GhProxyNet, CustomMirror }

public sealed record UpdateRoute(string Name, Uri Manifest, Uri Signature, Uri PackageRoot)
{
    public Uri Package(VerifiedUpdate release, UpdateAsset asset) =>
        new(PackageRoot.AbsoluteUri.TrimEnd('/') + "/" + Uri.EscapeDataString(release.Tag) + "/" + Uri.EscapeDataString(asset.Name));
}

public sealed record UpdateOffer(VerifiedUpdate Release, IReadOnlyList<Uri> Packages, string SourceName, string RouteSummary);

public sealed class ReleaseUpdates
{
    static readonly UpdateRoute GitHub = new("GitHub",
        new("https://raw.githubusercontent.com/whystars/StellarisConcord/main/updates/latest/update.json"),
        new("https://raw.githubusercontent.com/whystars/StellarisConcord/main/updates/latest/update.sig"),
        new("https://github.com/whystars/StellarisConcord/releases/download/"));
    static readonly UpdateRoute GhProxy = new("gh-proxy.com",
        new("https://gh-proxy.com/https://raw.githubusercontent.com/whystars/StellarisConcord/main/updates/latest/update.json"),
        new("https://gh-proxy.com/https://raw.githubusercontent.com/whystars/StellarisConcord/main/updates/latest/update.sig"),
        new("https://gh-proxy.com/https://github.com/whystars/StellarisConcord/releases/download/"));
    static readonly UpdateRoute GhProxyNet = new("ghproxy.net",
        new("https://ghproxy.net/https://raw.githubusercontent.com/whystars/StellarisConcord/main/updates/latest/update.json"),
        new("https://ghproxy.net/https://raw.githubusercontent.com/whystars/StellarisConcord/main/updates/latest/update.sig"),
        new("https://ghproxy.net/https://github.com/whystars/StellarisConcord/releases/download/"));
    static readonly UpdateRoute[] DefaultRoutes = [GitHub, GhProxy, GhProxyNet];

    readonly HttpClient client;
    readonly string publicKey;
    readonly IReadOnlyList<UpdateRoute> routes;

    public ReleaseUpdates(HttpClient? client = null, string? publicKey = null, IReadOnlyList<UpdateRoute>? routes = null)
    {
        this.client = client ?? CreateClient();
        this.publicKey = publicKey ?? UpdateManifest.TrustedPublicKey;
        this.routes = routes ?? DefaultRoutes;
    }

    static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(7) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("StellarisConcord/1.0");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    public async Task<UpdateOffer> CheckAsync(UpdateSourceChoice choice, string mirror, bool installed, CancellationToken token = default)
    {
        var selectedRoutes = SelectRoutes(choice, mirror);
        if (selectedRoutes.Count == 0) throw new InvalidDataException("请填写有效的 HTTPS 自定义镜像地址。");

        var results = await Task.WhenAll(selectedRoutes.Select(route => ReadRouteAsync(route, token)));
        var valid = results.Where(result => result.Release != null).ToArray();
        if (valid.Length == 0)
        {
            string errors = string.Join("；", results.Select(result => result.Error == null
                ? $"{result.Route.Name} 未返回有效更新清单" : $"{result.Route.Name}：{result.Error}"));
            throw new InvalidDataException("未能检查更新。已尝试 " + errors);
        }

        var latest = valid.OrderByDescending(result => result.Release!.Version, Comparer<string>.Create(
            (a, b) => UpdateManifest.IsNewer(a, b) ? 1 : UpdateManifest.IsNewer(b, a) ? -1 : 0)).First();
        var release = latest.Release!;
        var asset = installed ? release.Installer : release.Portable;
        var packageRoutes = choice == UpdateSourceChoice.Automatic ? routes : selectedRoutes;
        var packages = packageRoutes.Select(route => route.Package(release, asset)).Distinct().ToArray();
        var unavailable = results.Where(result => result.Release == null)
            .Select(result => $"{result.Route.Name} {result.Error ?? "未验证"}").ToArray();
        string summary = unavailable.Length == 0
            ? $"{valid.Length} 条线路签名验证通过"
            : $"{valid.Length} 条线路验证通过，{string.Join("；", unavailable)}";
        return new(release, packages, latest.Route.Name, summary);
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
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            byte[] payload = await ReadBytesAsync(route.Manifest, 64 * 1024, timeout.Token);
            byte[] signatureText = await ReadBytesAsync(route.Signature, 256, timeout.Token);
            var release = Verify(payload, signatureText);
            return release == null
                ? new(route, null, "更新清单签名无效")
                : new(route, release, null);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        { return new(route, null, "连接超时"); }
        catch (Exception e) when (e is HttpRequestException or InvalidDataException or FormatException or ArgumentException)
        { return new(route, null, e.Message); }
    }

    async Task<byte[]> ReadBytesAsync(Uri uri, int maximumBytes, CancellationToken token)
    {
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
        if (!response.IsSuccessStatusCode)
            throw new InvalidDataException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}");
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

    static bool TryCustomMirror(string value, out UpdateRoute? route)
    {
        route = null;
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var root) || root.Scheme != "https" ||
            !string.IsNullOrEmpty(root.UserInfo) || !string.IsNullOrEmpty(root.Query) || !string.IsNullOrEmpty(root.Fragment)) return false;
        string baseUrl = root.AbsoluteUri.TrimEnd('/') + "/";
        route = new("自定义镜像", new(baseUrl + "latest/update.json"), new(baseUrl + "latest/update.sig"), root);
        return true;
    }

    public async Task<string> DownloadVerifiedAsync(UpdateOffer offer, UpdateAsset asset, string destination, CancellationToken token = default)
    {
        var errors = new List<string>();
        foreach (var source in offer.Packages)
        {
            try { return await DownloadVerifiedAsync(source, asset, destination, token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidDataException)
            { errors.Add($"{source.Host}：{e.Message}"); }
        }
        throw new InvalidDataException("下载失败或所有线路的文件校验都未通过。" +
            (errors.Count == 0 ? "" : " " + string.Join("；", errors)));
    }

    public async Task<string> DownloadVerifiedAsync(Uri source, UpdateAsset asset, string destination, CancellationToken token = default)
    {
        using var response = await client.GetAsync(source, HttpCompletionOption.ResponseHeadersRead, token);
        if (!response.IsSuccessStatusCode) throw new InvalidDataException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}");
        if (response.Content.Headers.ContentLength is long length && length != asset.Size)
            throw new InvalidDataException("更新文件大小与签名清单不符。");
        await using var input = await response.Content.ReadAsStreamAsync(token);
        using var buffer = new MemoryStream((int)Math.Min(asset.Size, 32 * 1024 * 1024));
        var block = new byte[64 * 1024];
        while (true)
        {
            int read = await input.ReadAsync(block, token);
            if (read == 0) break;
            if (buffer.Length + read > asset.Size) throw new InvalidDataException("更新文件超过清单大小。");
            buffer.Write(block, 0, read);
        }
        byte[] bytes = buffer.ToArray();
        if (!UpdateManifest.VerifyAsset(bytes, asset)) throw new InvalidDataException("更新文件 SHA-256 校验失败。");
        string stage = destination + ".download";
        await File.WriteAllBytesAsync(stage, bytes, token);
        File.Move(stage, destination, true);
        return destination;
    }

    sealed record RouteResult(UpdateRoute Route, VerifiedUpdate? Release, string? Error);
}
