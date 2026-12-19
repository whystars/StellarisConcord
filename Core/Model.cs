// SPDX-License-Identifier: GPL-3.0-only
namespace Concord;

public sealed record Mod(string Id, string Name)
{
    public string Version { get; init; } = "";
    public string Supports { get; init; } = "";
    public string Batch { get; init; } = "";
    public long Updated { get; init; }
    public string Warning { get; init; } = "";
    public string Hash { get; init; } = "";
    public string Algorithm { get; init; } = "";
    public int Files { get; init; }
    public long Bytes { get; init; }
    public int Reused { get; init; }
    public bool Local => Id.StartsWith("local:");
}

public sealed record Snapshot(string Player, string Playset, string Build, Mod[] Mods)
{
    public string Format { get; init; } = "StellarisConcord/1";
    public DateTimeOffset Time { get; init; } = DateTimeOffset.UtcNow;
    public string Source { get; init; } = "";
    public string Warning { get; init; } = "";
    public bool OrderKnown { get; init; } = true;
    public bool CompleteList { get; init; } = true;
}

public record Advice(string Player, string Action);
public record Issue(string Id, string Name, string Reason, Advice[] Actions, string Detail = "");
