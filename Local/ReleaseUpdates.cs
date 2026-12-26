// SPDX-License-Identifier: GPL-3.0-only
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Concord;

namespace Concord;

public enum UpdateSourceChoice { Automatic, GitHub, Mirror }
public sealed record UpdateOffer(VerifiedUpdate Release, Uri Package, string SourceName);

public sealed class ReleaseUpdates
{
    const string Api = "https://api.github.com/repos/whystars/StellarisConcord/releases?per_page=20";
    readonly HttpClient client;
    readonly Uri githubApi;
    readonly string publicKey;
    public ReleaseUpdates(HttpClient? client = null, Uri? githubApi = null, string? publicKey = null)
    {
        this.client = client ?? CreateClient();
        this.githubApi = githubApi ?? new Uri(Api);
        this.publicKey = publicKey ?? UpdateManifest.TrustedPublicKey;
    }
    static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("StellarisConcord/1.0");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public async Task<UpdateOffer> CheckAsync(UpdateSourceChoice choice, string mirror, bool installed, CancellationToken token = default)
    {
        Exception? first = null;
        if (choice is UpdateSourceChoice.Automatic or UpdateSourceChoice.GitHub)
        {
            try { return await GitHubAsync(installed, token); }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidDataException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or ArgumentException)
            {
                first = e;
                if (choice == UpdateSourceChoice.GitHub) throw new InvalidDataException("无法从 GitHub 读取已签名的更新信息。", e);
            }
        }
        if (choice is UpdateSourceChoice.Automatic or UpdateSourceChoice.Mirror)
        {
            if (!TryMirror(mirror, out var baseUri))
                throw new InvalidDataException(choice == UpdateSourceChoice.Automatic && first != null
                    ? "GitHub 暂不可用。请在设置里填写镜像地址后重试。"
                    : "请在设置里填写以 http:// 或 https:// 开头的镜像地址。", first);
            try { return await MirrorAsync(baseUri!, installed, token); }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidDataException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or ArgumentException)
            { throw new InvalidDataException("镜像不可用或更新签名无效。", e); }
        }
        throw new InvalidDataException("更新源不可用。", first);
    }

    async Task<UpdateOffer> GitHubAsync(bool installed, CancellationToken token)
    {
        using var response = await client.GetAsync(githubApi, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        foreach (var release in doc.RootElement.EnumerateArray())
        {
            if (release.GetProperty("draft").GetBoolean()) continue;
            string tag = release.GetProperty("tag_name").GetString() ?? "";
            var files = release.GetProperty("assets").EnumerateArray()
                .Where(a => a.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
                .ToDictionary(a => a.GetProperty("name").GetString()!, a => new Uri(a.GetProperty("browser_download_url").GetString()!));
            if (!files.TryGetValue("update.json", out var payloadUri) || !files.TryGetValue("update.sig", out var signatureUri)) continue;
            var candidate = await VerifyAsync(await client.GetByteArrayAsync(payloadUri, token),
                await client.GetByteArrayAsync(signatureUri, token), tag);
            if (candidate == null) continue;
            var asset = installed ? candidate.Installer : candidate.Portable;
            if (!files.TryGetValue(asset.Name, out var package)) continue;
            return new(candidate, package, "GitHub");
        }
        throw new InvalidDataException("没有可验证的预览版或正式版更新。");
    }

    async Task<UpdateOffer> MirrorAsync(Uri baseUri, bool installed, CancellationToken token)
    {
        string root = baseUri.AbsoluteUri.TrimEnd('/') + "/";
        var manifest = await VerifyAsync(
            await client.GetByteArrayAsync(new Uri(root + "latest/update.json"), token),
            await client.GetByteArrayAsync(new Uri(root + "latest/update.sig"), token), null)
            ?? throw new InvalidDataException("镜像中的更新签名或内容无效。");
        var asset = installed ? manifest.Installer : manifest.Portable;
        return new(manifest, new Uri(root + Uri.EscapeDataString(manifest.Tag) + "/" + Uri.EscapeDataString(asset.Name)), "镜像");
    }

    async Task<VerifiedUpdate?> VerifyAsync(byte[] payload, byte[] signatureText, string? expectedTag)
    {
        if (signatureText.Length > 256) return null;
        byte[] signature;
        try { signature = Convert.FromBase64String(System.Text.Encoding.ASCII.GetString(signatureText).Trim()); }
        catch (FormatException) { return null; }
        var parsed = UpdateManifest.Verify(payload, signature, publicKey);
        return parsed != null && (expectedTag == null || expectedTag == parsed.Tag) ? parsed : null;
    }

    static bool TryMirror(string value, out Uri? uri)
    {
        uri = null;
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var parsed) ||
            parsed.Scheme is not ("https" or "http") || !string.IsNullOrEmpty(parsed.UserInfo) ||
            !string.IsNullOrEmpty(parsed.Query) || !string.IsNullOrEmpty(parsed.Fragment)) return false;
        uri = parsed;
        return true;
    }

    public async Task<string> DownloadVerifiedAsync(Uri source, UpdateAsset asset, string destination, CancellationToken token = default)
    {
        using var response = await client.GetAsync(source, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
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
}
