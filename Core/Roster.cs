// SPDX-License-Identifier: GPL-3.0-only
namespace Concord;

public enum Admission { Added, Duplicate, Older, Confirm, Replaced }
public sealed class Roster
{
    readonly List<Snapshot> players = [];
    public IReadOnlyList<Snapshot> Items => players;
    public void Remove(Snapshot record) => players.Remove(record);
    public void Clear() => players.Clear();
    public Admission Add(Snapshot next, bool replace = false)
    {
        int i = players.FindIndex(p => string.Equals(p.Player, next.Player, StringComparison.OrdinalIgnoreCase));
        if (i < 0) { players.Add(next); return Admission.Added; }
        if (Exchange.FileText(players[i]) == Exchange.FileText(next)) return Admission.Duplicate;
        if (players[i].Time > next.Time) return Admission.Older;
        if (!replace) return Admission.Confirm;
        players[i] = next;
        return Admission.Replaced;
    }
}
