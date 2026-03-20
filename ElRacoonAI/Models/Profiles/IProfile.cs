namespace ElRacoonAI.Models.Profiles;

public interface IProfile
{
    string Name { get; }
    string ModelId { get; }
    IReadOnlyList<string> RequiredModels { get; }
    bool ThinkingEnabled { get; }
    int ContextTokens { get; }
    IReadOnlyList<string> DefaultRagCollections { get; }
    string BuildSystemPrompt(RagContext? rag, WebContext? web);
}
