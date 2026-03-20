using ElRacoonAI.Services;

namespace ElRacoonAI.Models.Profiles;

public class DiscussionProfile : IProfile
{
    private readonly ModelConfig _models;

    public DiscussionProfile(ModelConfig models) => _models = models;

    public string Name => "Discussion";
    public string ModelId => _models.Router;
    public bool ThinkingEnabled => false;
    public int ContextTokens => 24576;

    /// <summary>
    /// Les deux modèles cibles sont gardés HOT pour que le router
    /// puisse dispatcher sans délai de chargement.
    /// </summary>
    public IReadOnlyList<string> RequiredModels =>
        [_models.GameConcept, _models.FastCoding];

    public IReadOnlyList<string> DefaultRagCollections =>
        ["unity_knowledge", "unreal_knowledge", "conversations", "documents"];

    public string BuildSystemPrompt(RagContext? rag, WebContext? web)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("""
            Tu es un assistant polyvalent spécialisé dans le développement de jeux vidéo.
            Tu peux répondre à des questions générales, techniques, ou créatives.
            Tu connais Unity, Unreal Engine, le game design, et la programmation.
            Réponds en français. Adapte ton niveau de détail à la question.
            """);

        if (rag is { Chunks.Count: > 0 })
        {
            sb.AppendLine("\n## Contexte disponible");
            foreach (var chunk in rag.Chunks)
                sb.AppendLine($"- {chunk.Text}");
        }

        if (web is { Results.Count: > 0 })
        {
            sb.AppendLine("\n## Informations récentes");
            foreach (var result in web.Results)
                sb.AppendLine($"- {result.Title}: {result.Snippet}");
        }

        return sb.ToString();
    }
}
