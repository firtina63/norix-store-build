using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Norix.Store.Android.Sync;

public sealed record AccountSyncPayload(
    [property: JsonPropertyName("accountCode359")] string AccountCode359,
    [property: JsonPropertyName("versionDisplay")] string VersionDisplay,
    [property: JsonPropertyName("deviceId")] string DeviceId
);

public sealed class NorixLanSyncClient
{
    private readonly HttpClient _http;

    public NorixLanSyncClient(TimeSpan? timeout = null)
    {
        _http = new HttpClient { Timeout = timeout ?? TimeSpan.FromSeconds(5) };
    }

    public async Task<bool> PairAndSyncAsync(
        string pcHost,
        int port,
        AccountSyncPayload payload,
        CancellationToken ct = default)
    {
        var baseUri = $"http://{pcHost.Trim()}:{port}";
        using var ping = await _http.GetAsync($"{baseUri}/api/norix/ping", ct);
        if (!ping.IsSuccessStatusCode)
            return false;

        using var res = await _http.PostAsJsonAsync($"{baseUri}/api/norix/account/sync", payload, ct);
        return res.IsSuccessStatusCode;
    }
}
