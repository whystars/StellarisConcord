// SPDX-License-Identifier: GPL-3.0-only
using System.Text.Json;

namespace Concord;

public static class WorkshopUpdate
{
    static readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 8 * 1024 * 1024 };
    public static Dictionary<string, long> Parse(string text)
    {
        using var doc = JsonDocument.Parse(text);
        var result = new Dictionary<string, long>();
        foreach (var item in doc.RootElement.GetProperty("response").GetProperty("publishedfiledetails").EnumerateArray())
        {
            if (item.TryGetProperty("result", out var state) && state.ToString() == "1" &&
               item.TryGetProperty("consumer_app_id", out var app) && app.ToString() == "281990" &&
               item.TryGetProperty("publishedfileid", out var id) && Exchange.SteamId(id.ToString()) &&
               item.TryGetProperty("time_updated", out var stamp) && long.TryParse(stamp.ToString(), out var t)
               && t > 0 && t <= DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 600)
                result[id.ToString()] = t;
        }
        return result;
    }
    public static async Task<Dictionary<string, long>> Query(Snapshot snapshot, CancellationToken token)
    {
        var result = new Dictionary<string, long>();
        foreach (var ids in snapshot.Mods.Select(m => m.Id).Where(Exchange.SteamId).Distinct().Chunk(40))
        {
            var pairs = ids.Select((id, i) => new KeyValuePair<string, string>($"publishedfileids[{i}]", id)).ToList();
            pairs.Add(new("itemcount", ids.Length.ToString()));
            using var form = new FormUrlEncodedContent(pairs);
            using var response = await client.PostAsync("https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/", form, token);
            response.EnsureSuccessStatusCode();
            foreach (var (id, time) in Parse(await response.Content.ReadAsStringAsync(token)))
                if (ids.Contains(id)) result[id] = time;
        }
        return result;
    }
}
