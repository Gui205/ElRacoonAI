using System.Text;

namespace ElRacoonAI.Services;

/// <summary>
/// Génère un fichier Markdown propre depuis une réponse AI ou une conversation.
/// Inclut les métadonnées (profil, date, modèle) en front matter YAML.
/// </summary>
public class MarkdownExportService
{
    private readonly FileExportService _fileExport;

    public MarkdownExportService(FileExportService fileExport)
    {
        _fileExport = fileExport;
    }

    /// <summary>
    /// Exporte une réponse AI unique en .md avec front matter.
    /// </summary>
    public string? ExportResponse(
        string content,
        string conversationTitle,
        string profileName,
        string modelId)
    {
        var md = BuildMarkdown(content, conversationTitle, profileName, modelId);
        return _fileExport.SaveFile(
            content:       md,
            suggestedName: conversationTitle,
            extension:     ".md",
            filter:        "Markdown File|*.md|Tous les fichiers|*.*");
    }

    /// <summary>
    /// Exporte une conversation complète en .md.
    /// </summary>
    public string? ExportConversation(
        IReadOnlyList<ElRacoonAI.Models.Message> messages,
        string conversationTitle,
        string profileName,
        string modelId)
    {
        var sb = new StringBuilder();

        // Front matter YAML
        sb.AppendLine("---");
        sb.AppendLine($"title: \"{EscapeYaml(conversationTitle)}\"");
        sb.AppendLine($"profile: \"{profileName}\"");
        sb.AppendLine($"model: \"{modelId}\"");
        sb.AppendLine($"date: \"{DateTime.Now:yyyy-MM-dd HH:mm}\"");
        sb.AppendLine($"exported_by: ElRacoonAI");
        sb.AppendLine("---");
        sb.AppendLine();

        sb.AppendLine($"# {conversationTitle}");
        sb.AppendLine();

        foreach (var msg in messages.Where(m => m.Role != "system"))
        {
            if (msg.Role == "user")
            {
                sb.AppendLine("---");
                sb.AppendLine();
                sb.AppendLine("**👤 Utilisateur**");
                sb.AppendLine();
                sb.AppendLine(msg.Content);
                sb.AppendLine();
            }
            else if (msg.Role == "assistant")
            {
                sb.AppendLine("**🤖 Assistant**");
                sb.AppendLine();
                sb.AppendLine(msg.Content);
                sb.AppendLine();
            }
        }

        return _fileExport.SaveFile(
            content:       sb.ToString(),
            suggestedName: conversationTitle,
            extension:     ".md",
            filter:        "Markdown File|*.md|Tous les fichiers|*.*");
    }

    // ── Builder ────────────────────────────────────────────────────────

    private static string BuildMarkdown(
        string content,
        string title,
        string profileName,
        string modelId)
    {
        var sb = new StringBuilder();

        // Front matter YAML
        sb.AppendLine("---");
        sb.AppendLine($"title: \"{EscapeYaml(title)}\"");
        sb.AppendLine($"profile: \"{profileName}\"");
        sb.AppendLine($"model: \"{modelId}\"");
        sb.AppendLine($"date: \"{DateTime.Now:yyyy-MM-dd HH:mm}\"");
        sb.AppendLine($"exported_by: ElRacoonAI");
        sb.AppendLine("---");
        sb.AppendLine();

        // Titre
        sb.AppendLine($"# {title}");
        sb.AppendLine();

        // Contenu
        sb.AppendLine(content);
        sb.AppendLine();

        // Footer
        sb.AppendLine("---");
        sb.AppendLine($"*Généré par ElRacoonAI — {profileName} — {DateTime.Now:dd MMMM yyyy}*");

        return sb.ToString();
    }

    private static string EscapeYaml(string value) =>
        value.Replace("\"", "\\\"");
}
