// SPDX-License-Identifier: GPL-3.0-only
namespace SMT;

// Scope covers the relative paths that survived load-order overrides.
// Digest covers those same paths plus their contents. No paths leave this machine.
public sealed record EffectiveFiles(int Count, string Scope, string Digest);

public sealed record Mod(string Id, string Name)
{
    public string Version { get; init; } = "";
    public string Supports { get; init; } = "";
    public string Batch { get; init; } = "";
    public long Updated { get; init; }
    public string Warning { get; init; } = "";
    public EffectiveFiles? Effective { get; init; }
    public string Hash { get; init; } = "";
    public string Algorithm { get; init; } = "";
    public int Files { get; init; }
    public long Bytes { get; init; }
    public int Reused { get; init; }
    public bool Local => Id.StartsWith("local:");
}

public sealed record Snapshot(string Player, string Playset, string Build, Mod[] Mods)
{
    public const string CurrentFormat = "SMT/1";
    public string Format { get; init; } = CurrentFormat;
    public DateTimeOffset Time { get; init; } = DateTimeOffset.UtcNow;
    public string Source { get; init; } = "";
    public string Warning { get; init; } = "";
    public string? EnvironmentToken { get; init; }
    public EffectiveFiles? GameFiles { get; init; }
    public string? ManifestHash { get; init; }

    public Snapshot WithoutEnvironment() => this with
    {
        EnvironmentToken = null, GameFiles = null, ManifestHash = null,
        Mods = Mods.Select(m => m with { Effective = null }).ToArray()
    };

    public bool OrderKnown { get; init; } = true;
    public bool CompleteList { get; init; } = true;
}

public record Advice(string Player, string Action);
public record FileGroup(string[] Players, EffectiveFiles Files);
public record Issue(string Id, string Name, string Reason, Advice[] Actions, string Detail = "")
{
    public FileGroup[] Evidence { get; init; } = [];
}
