using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using ElRacoonAI.Models;
using ElRacoonAI.Models.Profiles;

namespace ElRacoonAI.Services;

/// <summary>
/// Orchestre les appels à Ollama :
///   1. Construit le payload avec le system prompt du profil
///   2. Injecte la date/heure courante en tête du system prompt
///   3. Stream les tokens via OllamaHttpClient
/// </summary>
public class OllamaService
{
    private readonly OllamaHttpClient _http;
    private readonly ModelManager     _modelManager;
    private readonly ConfigService    _config;

    public OllamaService(
        OllamaHttpClient http,
        ModelManager modelManager,
        ConfigService config)
    {
        _http         = http;
        _modelManager = modelManager;
        _config       = config;
    }

    // ── Streaming principal ────────────────────────────────────────────

    public async IAsyncEnumerable<StreamToken> StreamAsync(
        IProfile profile,
        IReadOnlyList<Message> history,
        RagContext? rag = null,
        WebContext? web = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var messages = BuildMessages(profile, history, rag, web);

        var payload = new
        {
            model    = profile.ModelId,
            messages = messages.Select(m => new { role = m.Role, content = m.Content }),
            stream   = true,
            options  = new
            {
                num_ctx     = profile.ContextTokens,
                temperature = 0.7f
            }
        };

        HttpResponseMessage? response = null;
        string? connectionError = null;

        try
        {
            response = await _http.PostStreamAsync("/api/chat", payload, ct);
        }
        catch (Exception ex)
        {
            connectionError = ex.Message;
        }

        if (connectionError is not null)
        {
            yield return new StreamToken(
                $"⚠️ Connexion échouée : {connectionError}", TokenType.Content);
            yield break;
        }

        using (response!)
        {
            var inThinkBlock = false;

            await foreach (var chunk in OllamaHttpClient.ReadNdJsonAsync<OllamaChatChunk>(response, ct))
            {
                var content = chunk.Message?.Content;
                if (string.IsNullOrEmpty(content))
                {
                    if (chunk.Done) yield break;
                    continue;
                }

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

                if (chunk.Done) yield break;
            }
        }
    }

    // ── Résumé glissant ────────────────────────────────────────────────

    public async Task<string> SummarizeAsync(
        IReadOnlyList<Message> history,
        CancellationToken ct = default)
    {
        var payload = new
        {
            model    = _config.Models.Router,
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

        try
        {
            using var response = await _http.PostStreamAsync("/api/chat", payload, ct);
            var sb = new System.Text.StringBuilder();
            await foreach (var chunk in OllamaHttpClient.ReadNdJsonAsync<OllamaChatChunk>(response, ct))
            {
                if (chunk.Message?.Content is { } text) sb.Append(text);
                if (chunk.Done) break;
            }
            return sb.ToString();
        }
        catch
        {
            return string.Empty;
        }
    }

    // ── Helpers ────────────────────────────────────────────────────────

    private List<Message> BuildMessages(
        IProfile profile,
        IReadOnlyList<Message> history,
        RagContext? rag,
        WebContext? web)
    {
        var datePrefix =
            $"Date et heure actuelles : " +
            $"{DateTime.Now.ToString("dddd d MMMM yyyy", new System.Globalization.CultureInfo("fr-FR"))}" +
            $", {DateTime.Now:HH:mm}.\n\n";

        var formatDirective = BuildFormatDirective();

        var messages = new List<Message>
        {
            Message.System(datePrefix + formatDirective + profile.BuildSystemPrompt(rag, web))
        };

        if (history.Count > 20)
            messages.AddRange(history.TakeLast(10));
        else
            messages.AddRange(history);

        return messages;
    }

    private string BuildFormatDirective()
    {
        var emojiInstruction = _config.System.EmojiDensity switch
        {
            "none"     => "N'utilise aucun emoji dans tes réponses.",
            "subtle"   => "Utilise des emojis avec parcimonie : 1 emoji par titre de section maximum, jamais dans les phrases.",
            "moderate" => "Utilise des emojis de façon modérée sur les titres et points clés, comme ChatGPT.",
            "free"     => "Tu peux utiliser des emojis librement selon le contexte.",
            _          => "Utilise des emojis avec parcimonie."
        };

        return $"""
            ## Instructions de formatage (obligatoire)
            - Structure tes réponses avec des titres Markdown : # pour titre principal, ## pour sections, ### pour sous-sections.
            - Ne commence JAMAIS un titre par ** — utilise toujours # ## ### à la place.
            - Réserve **texte** uniquement pour mettre en gras 1 à 4 mots importants dans une phrase.
            - Utilise - ou 1. 2. 3. pour les listes.
            - Pour tout code, utilise toujours ```langage ... ``` avec le nom du langage (csharp, python, shader, json...).
            - {emojiInstruction}

            """;
    }
}

// ── DTOs ───────────────────────────────────────────────────────────────

internal record OllamaChatChunk(OllamaChatMessage? Message, bool Done);
internal record OllamaChatMessage(string Role, string Content);
