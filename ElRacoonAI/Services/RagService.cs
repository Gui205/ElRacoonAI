using System.Text.Json;
using System.Threading;
using ElRacoonAI.Models;

namespace ElRacoonAI.Services;

/// <summary>
/// Orchestre le pipeline RAG :
///   1. Génère les embeddings via qwen3-embedding (/api/embed)
///   2. Recherche sémantique dans Qdrant
///   3. Sauvegarde automatique des conversations
/// </summary>
public class RagService
{
    private readonly OllamaHttpClient _ollama;
    private readonly QdrantHttpClient _qdrant;
    private readonly ConfigService    _config;

    public RagService(
        OllamaHttpClient ollama,
        QdrantHttpClient qdrant,
        ConfigService config)
    {
        _ollama = ollama;
        _qdrant = qdrant;
        _config = config;
    }

    // ── Recherche sémantique ───────────────────────────────────────────

    public async Task<RagContext?> SearchAsync(
        string query,
        IReadOnlyList<string> collections,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;

        try
        {
            var vector = await EmbedAsync(query, ct);
            if (vector is null) return null;

            var allChunks = new List<RagChunk>();

            foreach (var collection in collections)
            {
                try
                {
                    var results = await _qdrant.SearchAsync(
                        collection, vector,
                        _config.Rag.TopK,
                        _config.Rag.ScoreThreshold,
                        ct);

                    foreach (var r in results)
                        allChunks.Add(new RagChunk(r.Text, r.Score, r.Source));
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[RagService] Search error in {collection}: {ex.Message}");
                }
            }

            if (allChunks.Count == 0) return null;

            var best = allChunks
                .OrderByDescending(c => c.Score)
                .Take(_config.Rag.TopK)
                .ToList();

            var label = collections.Count == 1 ? collections[0] : "multi";
            return new RagContext(label, best);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[RagService] SearchAsync error: {ex.Message}");
            return null;
        }
    }

    // ── Sauvegarde échange ─────────────────────────────────────────────

    public async Task SaveExchangeAsync(
        string conversationId,
        string userMessage,
        string assistantResponse,
        string profileName,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userMessage)) return;

        try
        {
            var text   = $"[{profileName}] Q: {userMessage}\nA: {assistantResponse}";
            var vector = await EmbedAsync(text, ct);
            if (vector is null) return;

            var point = new QdrantPoint(
                Id: Guid.NewGuid().ToString(),
                Vector: vector,
                Payload: new Dictionary<string, object>
                {
                    ["text"]            = text,
                    ["user_message"]    = userMessage,
                    ["assistant_reply"] = assistantResponse,
                    ["profile"]         = profileName,
                    ["conversation_id"] = conversationId,
                    ["timestamp"]       = DateTime.UtcNow.ToString("O"),
                    ["source"]          = "conversation"
                });

            await _qdrant.EnsureCollectionExistsAsync(
                "conversations", _config.Rag.EmbeddingDimension, ct);

            await _qdrant.UpsertAsync("conversations", [point], ct);

            System.Diagnostics.Debug.WriteLine(
                $"[RagService] Exchange saved — conv: {conversationId}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[RagService] SaveExchange error: {ex.Message}");
        }
    }

    // ── Sauvegarde résumé ──────────────────────────────────────────────

    public async Task SaveSummaryAsync(
        string conversationId,
        string summary,
        string profileName,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(summary)) return;

        try
        {
            var vector = await EmbedAsync(summary, ct);
            if (vector is null) return;

            var point = new QdrantPoint(
                Id: Guid.NewGuid().ToString(),
                Vector: vector,
                Payload: new Dictionary<string, object>
                {
                    ["text"]            = summary,
                    ["profile"]         = profileName,
                    ["conversation_id"] = conversationId,
                    ["timestamp"]       = DateTime.UtcNow.ToString("O"),
                    ["source"]          = "summary"
                });

            await _qdrant.EnsureCollectionExistsAsync(
                "conversations", _config.Rag.EmbeddingDimension, ct);

            await _qdrant.UpsertAsync("conversations", [point], ct);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[RagService] SaveSummary error: {ex.Message}");
        }
    }

    // ── Embeddings ─────────────────────────────────────────────────────

    /// <summary>
    /// Génère un vecteur d'embedding.
    /// Endpoint correct depuis Ollama 0.3+ : /api/embed (pas /api/embeddings)
    /// </summary>
    public async Task<float[]?> EmbedAsync(
        string text,
        CancellationToken ct = default)
    {
        try
        {
            var payload = new
            {
                model = _config.Models.Embedding,
                input = text   // /api/embed utilise "input", pas "prompt"
            };

            var response = await _ollama.PostAsync<OllamaEmbedResponse>(
                "/api/embed", payload, ct);

            // /api/embed retourne { "embeddings": [[...]] }
            return response?.Embeddings?[0];
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[RagService] EmbedAsync error: {ex.Message}");
            return null;
        }
    }

    public IReadOnlyList<string> AvailableCollections =>
        _config.Rag.AvailableCollections;
}

// ── DTOs ───────────────────────────────────────────────────────────────

internal record OllamaEmbedResponse(float[][]? Embeddings);
