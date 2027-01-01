// SPDX-License-Identifier: GPL-3.0-only
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SMT;

public sealed record UpdateAsset(string Name, long Size, string Sha256);
public sealed record VerifiedUpdate(string Version, string Tag, string Notes, UpdateAsset Portable, UpdateAsset Installer);

public static class UpdateManifest
{
    public const string TrustedPublicKey = """
-----BEGIN PUBLIC KEY-----
MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEznlMDEKLlQEAEBB3M0sl80CIVH10
k5CTNywSqZLIES3Z5ZpvilkvvVNEg4XliZYDf7cWePrjCiqXKgPtLB7n/g==
-----END PUBLIC KEY-----
""";
    const long MaximumAssetSize = 512L * 1024 * 1024;
    static readonly Regex VersionPattern = new(@"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(?:-([0-9A-Za-z.-]+))?$", RegexOptions.CultureInvariant);
    static readonly Regex HashPattern = new("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);

    public static VerifiedUpdate? Verify(ReadOnlySpan<byte> payload, ReadOnlySpan<byte> signature) =>
        Verify(payload, signature, TrustedPublicKey);

    public static VerifiedUpdate? Verify(ReadOnlySpan<byte> payload, ReadOnlySpan<byte> signature, string publicKey)
    {
        if (payload.Length is 0 or > 64 * 1024 || signature.Length != 64) return null;
        try
        {
            using var verifier = ECDsa.Create();
            verifier.ImportFromPem(publicKey);
            if (verifier.KeySize != 256 || !verifier.VerifyData(payload, signature, HashAlgorithmName.SHA256,
                    DSASignatureFormat.IeeeP1363FixedFieldConcatenation)) return null;
            using var doc = JsonDocument.Parse(payload.ToArray(), new JsonDocumentOptions { MaxDepth = 6 });
            var root = doc.RootElement;
            if (root.GetProperty("schema").GetInt32() != 1) return null;
            string version = root.GetProperty("version").GetString() ?? "";
            string tag = root.GetProperty("tag").GetString() ?? "";
            string notes = root.GetProperty("notes").GetString() ?? "";
            if (version.Length > 80 || tag != "v" + version || notes.Length > 4000) return null;
            _ = Parse(version);
            var portable = ReadAsset(root.GetProperty("portable"), "SMT-Portable-x64.exe");
            var installer = ReadAsset(root.GetProperty("installer"), "SMT-Setup-x64.exe");
            return portable == null || installer == null ? null : new(version, tag, notes, portable, installer);
        }
        catch (Exception e) when (e is CryptographicException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or ArgumentException or OverflowException)
        {
            return null;
        }
    }

    static UpdateAsset? ReadAsset(JsonElement value, string expectedName)
    {
        string name = value.GetProperty("name").GetString() ?? "";
        long size = value.GetProperty("size").GetInt64();
        string hash = value.GetProperty("sha256").GetString() ?? "";
        return name == expectedName && size is > 0 and <= MaximumAssetSize && HashPattern.IsMatch(hash)
            ? new(name, size, hash)
            : null;
    }

    public static bool VerifyAsset(ReadOnlySpan<byte> contents, UpdateAsset asset) =>
        contents.Length == asset.Size && Convert.ToHexStringLower(SHA256.HashData(contents)) == asset.Sha256;

    public static bool IsNewer(string candidate, string current)
    {
        var a = Parse(candidate);
        var b = Parse(current);
        int core = a.Major.CompareTo(b.Major);
        if (core == 0) core = a.Minor.CompareTo(b.Minor);
        if (core == 0) core = a.Patch.CompareTo(b.Patch);
        if (core != 0) return core > 0;
        if (a.Pre is null) return b.Pre is not null;
        if (b.Pre is null) return false;
        string[] ap = a.Pre.Split('.'), bp = b.Pre.Split('.');
        for (int i = 0; i < Math.Min(ap.Length, bp.Length); i++)
        {
            bool an = uint.TryParse(ap[i], NumberStyles.None, CultureInfo.InvariantCulture, out var ai);
            bool bn = uint.TryParse(bp[i], NumberStyles.None, CultureInfo.InvariantCulture, out var bi);
            int cmp = an && bn ? ai.CompareTo(bi) : an ? -1 : bn ? 1 : StringComparer.Ordinal.Compare(ap[i], bp[i]);
            if (cmp != 0) return cmp > 0;
        }
        return ap.Length > bp.Length;
    }

    static (int Major, int Minor, int Patch, string? Pre) Parse(string input)
    {
        var m = VersionPattern.Match(input);
        if (!m.Success || m.Length != input.Length ||
            (m.Groups[4].Success && m.Groups[4].Value.Split('.').Any(part => part.Length == 0)))
            throw new ArgumentException("版本号无效", nameof(input));
        return (int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
            int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
            int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture),
            m.Groups[4].Success ? m.Groups[4].Value : null);
    }
}
