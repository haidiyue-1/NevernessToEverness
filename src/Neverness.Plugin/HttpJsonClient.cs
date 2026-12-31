using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Neverness.Plugin;

public static class HttpJsonClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public static string UserAgentValue { get; } =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    public static async Task<JsonElement> Json(string url, JsonObject? body, CancellationToken ct)
    {
        Exception? last = null;
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, url);
                request.Headers.TryAddWithoutValidation("User-Agent", UserAgentValue);
                request.Headers.TryAddWithoutValidation("Accept", "application/json");
                if (body is not null)
                {
                    request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
                }
                using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
                string text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode && string.IsNullOrWhiteSpace(text))
                {
                    last = new HttpRequestException($"HTTP {(int)response.StatusCode}");
                }
                else
                {
                    return JsonDocument.Parse(text).RootElement.Clone();
                }
            }
            catch (Exception ex)
            {
                last = ex;
            }
            if (attempt < 3)
            {
                await Task.Delay(400 + Random.Shared.Next(500), ct).ConfigureAwait(false);
            }
        }
        throw new ProviderFailure(ProviderFailure.Network, ProviderData.T("common.error.network", last?.Message ?? "unknown"));
    }

    public static async Task<JsonElement> Form(string url, IEnumerable<KeyValuePair<string, string>> form,
        Dictionary<string, string>? headers, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgentValue);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");
        if (headers is not null)
        {
            foreach (var kv in headers) request.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
        }
        request.Content = new FormUrlEncodedContent(form);
        using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
        string text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        try { return JsonDocument.Parse(text).RootElement.Clone(); }
        catch (Exception ex)
        {
            throw new ProviderFailure(ProviderFailure.Network, ProviderData.T("common.error.network", ex.Message));
        }
    }

    public static async Task<JsonElement> Get(string url, Dictionary<string, string>? headers, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgentValue);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");
        if (headers is not null)
        {
            foreach (var kv in headers) request.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
        }
        using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
        string text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        try { return JsonDocument.Parse(text).RootElement.Clone(); }
        catch (Exception ex)
        {
            throw new ProviderFailure(ProviderFailure.Network, ProviderData.T("common.error.network", ex.Message));
        }
    }
}
