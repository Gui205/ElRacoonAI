using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace ElRacoonAI.Services;

/// <summary>
/// Wrapper HTTP bas niveau vers Qdrant sur GB10.
/// Gère automatiquement le fix PUT vs POST selon la version détectée.
///
/// Fix Qdrant 1.17 : l'endpoint upsert utilise PUT au lieu de POST.
/// On détecte la version au premier appel et on adapte.
/// </summary>
public class QdrantHttpClient
{
    private readonly ConfigService _config;
    private HttpClient _http;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    /// <summary>True si Qdrant >= 1.17 (utilise PUT pour upsert)</summary>
    private bool _usePutForUpsert = true; // PUT par défaut (safe)
    private bool _versionDetected = false;

    public QdrantHttpClient(ConfigService config)
    {
        _config = config;
        _http   = BuildClient();
    }

    public void Refresh()
    {
        _http.Dispose();
        _http = BuildClient();
        _versionDetected = false; // re-détecte après changement d'IP
    }

    private HttpClient BuildClient() => new()
    {
        BaseAddress = new Uri(_config.QdrantUrl),
        Timeout     = TimeSpan.FromSeconds(30)
    };

    // ── Version detection ──────────────────────────────────────────────

    /// <summary>
    /// Détecte la version Qdrant et adapte la méthode HTTP pour upsert.
    /// Appelé automatiquement au premier upsert.
    /// </summary>
    public async Task DetectVersionAsync(CancellationToken ct = default)
    {
        if (_versionDetected) return;

        try
        {
            var response = await _http.GetAsync("/", ct);
            if (!response.IsSuccessStatusCode) return;

            var json = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);

            if (doc.RootElement.TryGetProperty("version", out var versionEl))
            {
                var version = versionEl.GetString() ?? "";
                _usePutForUpsert = IsVersion117OrHigher(version);
                System.Diagnostics.Debug.WriteLine(
                    $"[Qdrant] Version: {version} — upsert via {(_usePutForUpsert ? "PUT" : "POST")}");
            }

            _versionDetected = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[Qdrant] Version detection failed: {ex.Message} — using PUT (default)");
            _versionDetected = true;
        }
    }

    private static bool IsVersion117OrHigher(string version)
    {
        var parts = version.Split('.');
        if (parts.Length < 2) return true;
        if (!int.TryParse(parts[0], out var major)) return true;
        if (!int.TryParse(parts[1], out var minor)) return true;
        return major > 1 || (major == 1 && minor >= 17);
    }

    // ── Collections ────────────────────────────────────────────────────

    /// <summary>Crée une collection si elle n'existe pas déjà.</summary>
    public async Task EnsureCollectionExistsAsync(
        string collectionName,
        int vectorSize,
        CancellationToken ct = default)
    {
        // Vérifie si la collection existe
        var checkResponse = await _http.GetAsync(
            $"/collections/{collectionName}", ct);

        if (checkResponse.IsSuccessStatusCode) return;

        // Crée la collection
        var payload = new
        {
            vectors = new
            {
                size     = vectorSize,
                distance = "Cosine"
            }
        };

        var json    = JsonSerializer.Serialize(payload, JsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        await _http.PutAsync($"/collections/{collectionName}", content, ct);

        System.Diagnostics.Debug.WriteLine(
            $"[Qdrant] Collection créée : {collectionName}");
    }

    // ── Upsert (PUT fix 1.17) ──────────────────────────────────────────

    /// <summary>
    /// Insère ou met à jour des points dans une collection.
    /// Utilise PUT (>= 1.17) ou POST (< 1.17) selon la version détectée.
    /// </summary>
    public async Task<bool> UpsertAsync(
        string collectionName,
        IReadOnlyList<QdrantPoint> points,
        CancellationToken ct = default)
    {
        await DetectVersionAsync(ct);

        var payload = new { points = points };
        var json    = JsonSerializer.Serialize(payload, JsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var url = $"/collections/{collectionName}/points";

        HttpResponseMessage response;
        if (_usePutForUpsert)
            response = await _http.PutAsync(url, content, ct);
        else
            response = await _http.PostAsync(url, content, ct);

        if (!response.IsSuccessStatusCode)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[Qdrant] Upsert failed: {(int)response.StatusCode}");
            return false;
        }

        return true;
    }

    // ── Search ─────────────────────────────────────────────────────────

    /// <summary>
    /// Recherche sémantique dans une collection.
    /// </summary>
    public async Task<IReadOnlyList<QdrantSearchResult>> SearchAsync(
        string collectionName,
        float[] vector,
        int topK             = 5,
        float scoreThreshold = 0.65f,
        CancellationToken ct = default)
    {
        var payload = new
        {
            vector          = vector,
            limit           = topK,
            score_threshold = scoreThreshold,
            with_payload    = true
        };

        var json     = JsonSerializer.Serialize(payload, JsonOptions);
        var content  = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _http.PostAsync(
            $"/collections/{collectionName}/points/search", content, ct);

        if (!response.IsSuccessStatusCode) return [];

        var responseJson = await response.Content.ReadAsStringAsync(ct);
        using var doc    = JsonDocument.Parse(responseJson);

        if (!doc.RootElement.TryGetProperty("result", out var resultEl))
            return [];

        var results = new List<QdrantSearchResult>();
        foreach (var item in resultEl.EnumerateArray())
        {
            var score = item.TryGetProperty("score", out var s)
                ? s.GetSingle() : 0f;

            string text   = string.Empty;
            string source = string.Empty;

            if (item.TryGetProperty("payload", out var payload2))
            {
                if (payload2.TryGetProperty("text", out var t))
                    text = t.GetString() ?? string.Empty;
                if (payload2.TryGetProperty("source", out var src))
                    source = src.GetString() ?? string.Empty;
            }

            results.Add(new QdrantSearchResult(text, score, source));
        }

        return results;
    }

    // ── Health check ───────────────────────────────────────────────────

    public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await _http.GetAsync("/healthz", ct);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }
}

// ── DTOs ───────────────────────────────────────────────────────────────

public record QdrantPoint(
    string Id,
    float[] Vector,
    Dictionary<string, object> Payload
);

public record QdrantSearchResult(
    string Text,
    float Score,
    string Source
);
