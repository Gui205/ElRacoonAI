using ElRacoonAI.Services;

namespace ElRacoonAI.Models.Profiles;

public class BigOneProfile : IProfile
{
    private readonly ModelConfig _models;

    public BigOneProfile(ModelConfig models) => _models = models;

    public string Name => "The Big One";
    public string ModelId => _models.BigOne;
    public bool ThinkingEnabled => true;
    public int ContextTokens => 131072;
    public IReadOnlyList<string> RequiredModels => [_models.BigOne];
    public IReadOnlyList<string> DefaultRagCollections =>
        ["unity_knowledge", "unreal_knowledge", "conversations", "documents", "web_cache"];

    public string BuildSystemPrompt(RagContext? rag, WebContext? web)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("""
            Tu es un expert senior en développement de jeux vidéo avec une expertise profonde
            en architecture logicielle, Unity, Unreal Engine, game design, et IA de jeu.
            Tu excelles dans l'analyse de problèmes complexes, la conception d'architectures
            robustes, et la planification de projets ambitieux.
            Prends le temps de bien analyser avant de répondre. Sois exhaustif et précis.
            Réponds en français.
            """);

        if (rag is { Chunks.Count: > 0 })
        {
            sb.AppendLine("\n## Base de connaissances complète");
            foreach (var chunk in rag.Chunks)
            {
                sb.AppendLine($"### Source : {chunk.Source ?? "inconnu"} (score: {chunk.Score:F2})");
                sb.AppendLine(chunk.Text);
                sb.AppendLine();
            }
        }

        if (web is { Results.Count: > 0 })
        {
            sb.AppendLine("\n## Recherches web");
            foreach (var result in web.Results)
            {
                sb.AppendLine($"### {result.Title}");
                sb.AppendLine($"URL: {result.Url}");
                sb.AppendLine(result.Snippet);
                sb.AppendLine();
            }
        }

        return sb.ToString();
    }
}
