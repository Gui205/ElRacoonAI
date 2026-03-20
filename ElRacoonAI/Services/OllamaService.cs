using System.Runtime.CompilerServices;
using System.Threading;
using ElRacoonAI.Models;
using ElRacoonAI.Models.Profiles;

namespace ElRacoonAI.Services;

/// <summary>
/// Orchestre les appels à Ollama :
///   1. S'assure que le modèle est chargé via ModelManager
///   2. Construit le payload avec le system prompt du profil
///   3. Stream les tokens via OllamaHttpClient
/// </summary>
public class OllamaService
{
    private readonly OllamaHttpClient _http;
    private readonly ModelManager _modelManager;

    public OllamaService(OllamaHttpClient http, ModelManager modelManager)
    {
        _http = http;
        _modelManager = modelManager;
    }

    // ── Streaming principal ────────────────────────────────────────────

    /// <summary>
    /// Stream une réponse token par token pour le profil actif.
    /// Gère automatiquement le thinking block (balises &lt;think&gt;).
    /// </summary>
    public async IAsyncEnumerable<StreamToken> StreamAsync(
        IProfile profile,
        IReadOnlyList<Message> history,
        RagContext? rag = null,
        WebContext? web = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        // Construit la liste complète des messages avec system prompt
        var messages = BuildMessages(profile, history, rag, web);

        var payload = new
        {
            model   = profile.ModelId,
            messages = messages.Select(m => new { role = m.Role, content = m.Content }),
            stream  = true,
            options = new
            {
                num_ctx     = profile.ContextTokens,
                temperature = 0.7f
            }
        };

        using var response = await _http.PostStreamAsync("/api/chat", payload, ct);

        var inThinkBlock = false;

        await foreach (var chunk in OllamaHttpClient.ReadNdJsonAsync<OllamaChatChunk>(response, ct))
        {
            var content = chunk.Message?.Content;
            if (string.IsNullOrEmpty(content)) continue;

            // Détection du bloc thinking (<think>...</think>)
            if (profile.ThinkingEnabled)
            {
                if (content.Contains("<think>"))
                {
                    inThinkBlock = true;
                    yield return new StreamToken(content, TokenType.ThinkingStart);
                    continue;
                }
                if (content.Contains("</think>"))
                {
                    inThinkBlock = false;
                    yield return new StreamToken(content, TokenType.ThinkingEnd);
                    continue;
                }
                if (inThinkBlock)
                {
                    yield return new StreamToken(content, TokenType.Thinking);
                    continue;
                }
            }

            yield return new StreamToken(content, TokenType.Content);

            // Fin du stream
            if (chunk.Done) yield break;
        }
    }

    /// <summary>
    /// Génère un résumé glissant de la conversation via qwen3-8b-ft (router).
    /// Appelé automatiquement tous les 20 messages par le ChatViewModel.
    /// </summary>
    public async Task<string> SummarizeAsync(
        IReadOnlyList<Message> history,
        CancellationToken ct = default)
    {
        var payload = new
        {
            model  = "qwen3-8b-ft",
            messages = new[]
            {
                new { role = "system", content = """
                    Résume cette conversation en 3-5 points clés en français.
                    Sois concis. Conserve les informations techniques importantes.
                    """ },
                new { role = "user", content =
                    string.Join("\n", history.Select(m => $"[{m.Role}] {m.Content}")) }
            },
            stream  = false,
            options = new { num_ctx = 8192 }
        };

        using var response = await _http.PostStreamAsync("/api/chat", payload, ct);

        var sb = new System.Text.StringBuilder();
        await foreach (var chunk in OllamaHttpClient.ReadNdJsonAsync<OllamaChatChunk>(response, ct))
        {
            if (chunk.Message?.Content is { } text)
                sb.Append(text);
            if (chunk.Done) break;
        }

        return sb.ToString();
    }

    // ── Helpers ────────────────────────────────────────────────────────

    private static List<Message> BuildMessages(
        IProfile profile,
        IReadOnlyList<Message> history,
        RagContext? rag,
        WebContext? web)
    {
        var messages = new List<Message>
        {
            Message.System(profile.BuildSystemPrompt(rag, web))
        };

        // Compression : si > 20 messages, on garde le résumé + les 10 derniers
        if (history.Count > 20)
        {
            var recent = history.TakeLast(10).ToList();
            messages.AddRange(recent);
        }
        else
        {
            messages.AddRange(history);
        }

        return messages;
    }
}

// ── DTOs internes ──────────────────────────────────────────────────────

/// <summary>Token streamé avec son type (contenu normal vs thinking).</summary>
public record StreamToken(string Content, TokenType Type);

public enum TokenType
{
    Content,       // texte normal de la réponse
    Thinking,      // contenu du bloc <think>
    ThinkingStart, // ouverture <think>
    ThinkingEnd    // fermeture </think>
}

/// <summary>Chunk NDJSON retourné par /api/chat en mode streaming.</summary>
internal record OllamaChatChunk(
    OllamaChatMessage? Message,
    bool Done
);

internal record OllamaChatMessage(
    string Role,
    string Content
);
