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
        _http   = BuildClient();
    }

    public void Refresh()
    {
        _http.Dispose();
        _http = BuildClient();
    }

    private HttpClient BuildClient() => new()
    {
        BaseAddress = new Uri(_config.OllamaUrl),
        Timeout     = TimeSpan.FromMinutes(10)
    };

    // ── Requêtes ───────────────────────────────────────────────────────

    /// <summary>POST avec streaming — retourne la réponse brute pour lecture NDJSON.</summary>
    public async Task<HttpResponseMessage> PostStreamAsync(
        string endpoint,
        object payload,
        CancellationToken ct = default)
    {
        var json    = JsonSerializer.Serialize(payload);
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

    /// <summary>POST simple sans streaming — silencieux si inaccessible.</summary>
    public async Task<T?> PostAsync<T>(
        string endpoint,
        object payload,
        CancellationToken ct = default)
    {
        try
        {
            var json    = JsonSerializer.Serialize(payload);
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
    /// Lit un stream NDJSON caractère par caractère et yield chaque chunk dès réception.
    /// Lecture char par char au lieu de ReadLineAsync pour éviter le buffering .NET 8
    /// qui retardait l'affichage des tokens en WPF.
    /// </summary>
    public static async IAsyncEnumerable<T> ReadNdJsonAsync<T>(
     HttpResponseMessage response,
     [EnumeratorCancellation] CancellationToken ct = default)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var decoder = Encoding.UTF8.GetDecoder();
        var byteBuffer = new byte[256];
        var charBuffer = new char[256];
        var lineBuffer = new StringBuilder();

        while (!ct.IsCancellationRequested)
        {
            var bytesRead = await stream.ReadAsync(byteBuffer, 0, byteBuffer.Length, ct);
            if (bytesRead == 0) break;

            var charsDecoded = decoder.GetChars(byteBuffer, 0, bytesRead, charBuffer, 0);

            for (int i = 0; i < charsDecoded; i++)
            {
                var c = charBuffer[i];

                if (c == '\n')
                {
                    var line = lineBuffer.ToString().Trim();
                    lineBuffer.Clear();

                    if (string.IsNullOrWhiteSpace(line)) continue;

                    T? chunk = default;
                    try { chunk = JsonSerializer.Deserialize<T>(line, JsonOptions); }
                    catch { }

                    if (chunk is not null)
                        yield return chunk;
                }
                else
                {
                    lineBuffer.Append(c);
                }
            }
        }

        // Dernier chunk sans \n final
        if (lineBuffer.Length > 0)
        {
            var line = lineBuffer.ToString().Trim();
            T? chunk = default;
            try { chunk = JsonSerializer.Deserialize<T>(line, JsonOptions); }
            catch { }
            if (chunk is not null)
                yield return chunk;
        }
    }
}
