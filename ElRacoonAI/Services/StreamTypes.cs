namespace ElRacoonAI.Services;

/// <summary>Token streamé avec son type.</summary>
public record StreamToken(string Content, TokenType Type);

public enum TokenType
{
    Content,
    Thinking,
    ThinkingStart,
    ThinkingEnd
}
