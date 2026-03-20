using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace ElRacoonAI.Services;

/// <summary>
/// Wrapper bas niveau vers l'API Ollama sur GB10.
/// L'URL de base est fournie par ConfigService — switchable local/Tailscale à chaud.
/// </summary>
public class OllamaHttpClient
{
    private readonly ConfigService _config;
    private HttpClient _http;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public OllamaHttpClient(ConfigService config)
    {
        _config = config;
        _http = BuildClient();
    }

    /// <summary>
    /// Recrée le HttpClient avec la nouvelle URL.
    /// À appeler après un changement de profil réseau dans les paramètres.
    /// </summary>
    public void Refresh()
    {
        _http.Dispose();
        _http = BuildClient();
    }

    private HttpClient BuildClient() => new()
    {
        BaseAddress = new Uri(_config.OllamaUrl),
        Timeout = TimeSpan.FromMinutes(10)
    };

    // ── Requêtes ───────────────────────────────────────────────────────

    /// <summary>POST avec streaming — retourne la réponse brute pour lecture NDJSON.</summary>
    public async Task<HttpResponseMessage> PostStreamAsync(
        string endpoint,
        object payload,
        CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(payload);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = content
        };

        var response = await _http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            ct);

        response.EnsureSuccessStatusCode();
        return response;
    }

    /// <summary>
    /// POST simple sans streaming — pour ModelManager (keep_alive).
    /// Retourne default silencieusement si le serveur est inaccessible.
    /// </summary>
    public async Task<T?> PostAsync<T>(
        string endpoint,
        object payload,
        CancellationToken ct = default)
    {
        try
        {
            var json = JsonSerializer.Serialize(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _http.PostAsync(endpoint, content, ct);

            if (!response.IsSuccessStatusCode)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[OllamaHttpClient] {endpoint} → {(int)response.StatusCode}");
                return default;
            }

            var responseJson = await response.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<T>(responseJson, JsonOptions);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[OllamaHttpClient] PostAsync error: {ex.Message}");
            return default;
        }
    }

    /// <summary>
    /// Lit un stream NDJSON ligne par ligne et désérialise chaque chunk.
    /// </summary>
    public static async IAsyncEnumerable<T> ReadNdJsonAsync<T>(
        HttpResponseMessage response,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new System.IO.StreamReader(stream, Encoding.UTF8);

        while (!reader.EndOfStream && !ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct);
            if (string.IsNullOrWhiteSpace(line)) continue;

            T? chunk;
            try
            {
                chunk = JsonSerializer.Deserialize<T>(line, JsonOptions);
            }
            catch (JsonException)
            {
                continue;
            }

            if (chunk is not null)
                yield return chunk;
        }
    }
}
