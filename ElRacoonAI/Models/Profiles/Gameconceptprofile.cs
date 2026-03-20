using ElRacoonAI.Services;

namespace ElRacoonAI.Models.Profiles;

public class GameConceptProfile : IProfile
{
    private readonly ModelConfig _models;

    public GameConceptProfile(ModelConfig models) => _models = models;

    public string Name => "Game Concept";
    public string ModelId => _models.GameConcept;
    public bool ThinkingEnabled => true;
    public int ContextTokens => 32768;
    public IReadOnlyList<string> RequiredModels => [_models.GameConcept];
    public IReadOnlyList<string> DefaultRagCollections =>
        ["unity_knowledge", "unreal_knowledge", "documents"];

    public string BuildSystemPrompt(RagContext? rag, WebContext? web)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("""
            Tu es un expert en game design et architecture de jeux vidéo.
            Tu maîtrises Unity, Unreal Engine, les patterns de gameplay,
            la conception de GDD, et l'architecture technique des jeux.
            Réponds en français. Sois précis, structuré, et actionnable.
            """);

        if (rag is { Chunks.Count: > 0 })
        {
            sb.AppendLine("\n## Contexte de la base de connaissances");
            foreach (var chunk in rag.Chunks)
                sb.AppendLine($"- [{rag.Collection}] {chunk.Text}");
        }

        if (web is { Results.Count: > 0 })
        {
            sb.AppendLine("\n## Résultats web récents");
            foreach (var result in web.Results)
                sb.AppendLine($"- {result.Title}: {result.Snippet}");
        }

        return sb.ToString();
    }
}
