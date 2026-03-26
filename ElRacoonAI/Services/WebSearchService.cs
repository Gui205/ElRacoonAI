using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using ElRacoonAI.Models;

namespace ElRacoonAI.Services;

/// <summary>
/// Service de recherche web via SearXNG.
///
/// Deux modes :
///   - Forcé  : RAG + Web à chaque message (sans mot-clé)
///   - Trigger: Web uniquement sur mots-clés (sans RAG)
///              Les mots-clés sont configurables dans appsettings.json
///              sous Web.TriggerKeywords — modifiables sans recompilation.
///
/// Injection adaptative :
///   - snippets courts (< SummarizeThreshold chars) → bruts (fidèles)
///   - snippets longs                               → résumé via Router
/// </summary>
public class WebSearchService
{
    private readonly ConfigService    _config;
    private readonly OllamaHttpClient _ollama;
    private readonly HttpClient       _http;

    // Formulations conversationnelles à retirer de la query
    // (non configurables — purement syntaxiques)
    private static readonly string[] ConversationalPhrases =
    [
        "dis moi", "dis-moi", "peux tu", "peux-tu",
        "pourrais tu", "pourrais-tu", "j'aimerais savoir",
        "je voudrais savoir", "est ce que", "est-ce que",
        "s'il te plait", "s'il vous plait", "svp", "stp",
        "pourriez vous", "pourriez-vous", "dites moi", "dites-moi"
    ];

    public WebSearchService(ConfigService config, OllamaHttpClient ollama)
    {
        _config = config;
        _ollama = ollama;
        _http   = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
    }

    // ── Détection de déclencheur ───────────────────────────────────────

    /// <summary>
    /// Retourne true si le message contient un mot-clé déclencheur.
    /// Les mots-clés sont lus depuis appsettings.json (Web.TriggerKeywords).
    /// Insensible à la casse.
    /// </summary>
    public bool ContainsTrigger(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return false;
        var lower    = message.ToLowerInvariant();
        var keywords = _config.Web.TriggerKeywords;
        return keywords.Any(kw => lower.Contains(kw.ToLowerInvariant()));
    }

    // ── Recherche principale ───────────────────────────────────────────

    public async Task<WebContext?> SearchAsync(
        string query,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;

        try
        {
            var cleanedQuery = CleanQuery(query);
            if (string.IsNullOrWhiteSpace(cleanedQuery))
                cleanedQuery = query;

            System.Diagnostics.Debug.WriteLine(
                $"[WebSearch] Query nettoyée : \"{cleanedQuery}\"");

            var results = await FetchResultsAsync(cleanedQuery, ct);
            if (results.Count == 0)
            {
                System.Diagnostics.Debug.WriteLine("[WebSearch] Aucun résultat.");
                return null;
            }

            var shouldSummarize = ShouldSummarize(results);
            if (shouldSummarize)
                results = await SummarizeResultsAsync(cleanedQuery, results, ct);

            System.Diagnostics.Debug.WriteLine(
                $"[WebSearch] {results.Count} résultats pour : {cleanedQuery}" +
                (shouldSummarize ? " (résumés)" : " (bruts)"));

            return new WebContext(cleanedQuery, results);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[WebSearch] SearchAsync error: {ex.Message}");
            return null;
        }
    }

    // ── Nettoyage de la query ──────────────────────────────────────────

    /// <summary>
    /// Retire les mots-clés déclencheurs (depuis la config) et les
    /// formulations conversationnelles de la query avant envoi à SearXNG.
    /// Ex: "Cherche sur internet dernières news Unity 6"
    ///  → "dernières news Unity 6"
    /// </summary>
    private string CleanQuery(string message)
    {
        var cleaned = message;

        // Retire les triggers configurables (du plus long au plus court)
        var keywords = _config.Web.TriggerKeywords
            .OrderByDescending(k => k.Length);

        foreach (var kw in keywords)
            cleaned = Regex.Replace(cleaned, Regex.Escape(kw), " ",
                RegexOptions.IgnoreCase);

        // Retire les formulations conversationnelles
        foreach (var phrase in ConversationalPhrases.OrderByDescending(p => p.Length))
            cleaned = Regex.Replace(cleaned, Regex.Escape(phrase), " ",
                RegexOptions.IgnoreCase);

        // Supprime les espaces multiples
        cleaned = Regex.Replace(cleaned, @"\s+", " ");

        return cleaned.Trim(' ', ',', '.', '!', '?', '-', ':', ';');
    }

    // ── Appel SearXNG ──────────────────────────────────────────────────

    private async Task<List<WebResult>> FetchResultsAsync(
        string query,
        CancellationToken ct)
    {
        var baseUrl    = _config.SearxngUrl.TrimEnd('/');
        var maxResults = _config.Web.MaxResults;
        var maxPages   = _config.Web.MaxPages;
        var allResults = new List<WebResult>();

        for (int page = 1; page <= maxPages; page++)
        {
            var url = $"{baseUrl}/search?q={Uri.EscapeDataString(query)}" +
                      $"&format=json&language={_config.Web.Language}&pageno={page}";

            System.Diagnostics.Debug.WriteLine($"[WebSearch] GET {url}");

            var response = await _http.GetAsync(url, ct);

            System.Diagnostics.Debug.WriteLine(
                $"[WebSearch] Status: {(int)response.StatusCode}");

            if (!response.IsSuccessStatusCode) break;

            var json = await response.Content.ReadAsStringAsync(ct);

            System.Diagnostics.Debug.WriteLine(
                $"[WebSearch] Response: {json.Length} chars");

            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("results", out var resultsEl)) break;

            foreach (var item in resultsEl.EnumerateArray())
            {
                var title   = item.TryGetProperty("title",   out var t) ? t.GetString() ?? "" : "";
                var url2    = item.TryGetProperty("url",     out var u) ? u.GetString() ?? "" : "";
                var snippet = item.TryGetProperty("content", out var c) ? c.GetString() ?? "" : "";

                if (!string.IsNullOrWhiteSpace(title) || !string.IsNullOrWhiteSpace(snippet))
                    allResults.Add(new WebResult(title, url2, snippet));
            }

            if (allResults.Count >= maxResults) break;
        }

        System.Diagnostics.Debug.WriteLine(
            $"[WebSearch] Total trouvés: {allResults.Count}");

        return allResults.Take(maxResults).ToList();
    }

    // ── Injection adaptative ───────────────────────────────────────────

    private bool ShouldSummarize(List<WebResult> results)
    {
        var totalChars = results.Sum(r => r.Snippet.Length);
        return totalChars > _config.Web.SummarizeThreshold;
    }

    private async Task<List<WebResult>> SummarizeResultsAsync(
        string query,
        List<WebResult> results,
        CancellationToken ct)
    {
        try
        {
            var rawContent = string.Join("\n\n",
                results.Select((r, i) =>
                    $"[{i+1}] {r.Title}\n{r.Snippet}\n{r.Url}"));

            var payload = new
            {
                model    = _config.Models.Router,
                messages = new[]
                {
                    new { role = "system", content =
                        "Résume ces résultats de recherche web en 3-5 points clés pertinents " +
                        "pour répondre à la question. Sois concis et factuel. Réponds en français." },
                    new { role = "user", content =
                        $"Question : {query}\n\nRésultats :\n{rawContent}" }
                },
                stream  = false,
                options = new { num_ctx = 4096 }
            };

            var response = await _ollama.PostAsync<OllamaSummaryResponse>(
                "/api/chat", payload, ct);

            var summary = response?.Message?.Content?.Trim();

            if (!string.IsNullOrEmpty(summary))
            {
                return [new WebResult(
                    $"Synthèse web — {query}",
                    string.Join(", ", results.Take(3).Select(r => r.Url)),
                    summary)];
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[WebSearch] SummarizeResults error: {ex.Message}");
        }

        // Fallback : résultats bruts tronqués
        return results.Select(r => r with
        {
            Snippet = r.Snippet.Length > 400
                ? r.Snippet[..400] + "…"
                : r.Snippet
        }).ToList();
    }
}

internal record OllamaSummaryResponse(OllamaSummaryMessage? Message);
internal record OllamaSummaryMessage(string Content);
