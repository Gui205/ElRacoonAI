using ElRacoonAI.Services;

namespace ElRacoonAI.Models.Profiles;

public class FastCodingProfile : IProfile
{
    private readonly ModelConfig _models;

    public FastCodingProfile(ModelConfig models) => _models = models;

    public string Name => "Fast Coding";
    public string ModelId => _models.FastCoding;
    public bool ThinkingEnabled => false;
    public int ContextTokens => 16384;
    public IReadOnlyList<string> RequiredModels => [_models.FastCoding];
    public IReadOnlyList<string> DefaultRagCollections =>
        ["unity_knowledge", "unreal_knowledge"];

    public string BuildSystemPrompt(RagContext? rag, WebContext? web)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("""
            Tu es un expert en programmation de jeux vidéo spécialisé C#, C++ et Blueprint.
            Tu maîtrises Unity (MonoBehaviour, DOTS, URP) et Unreal Engine (GAS, PCG, Materials).
            Fournis du code propre, compilable, commenté. Pas de blabla — va droit au but.
            Réponds en français sauf pour le code.
            """);

        if (rag is { Chunks.Count: > 0 })
        {
            sb.AppendLine("\n## Référence technique");
            foreach (var chunk in rag.Chunks)
                sb.AppendLine($"```\n{chunk.Text}\n```");
        }

        if (web is { Results.Count: > 0 })
        {
            sb.AppendLine("\n## Documentation en ligne");
            foreach (var result in web.Results)
                sb.AppendLine($"- {result.Title}: {result.Snippet}");
        }

        return sb.ToString();
    }
}
