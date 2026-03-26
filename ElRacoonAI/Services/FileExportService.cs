using Microsoft.Win32;
using System.IO;
using System.Windows;

namespace ElRacoonAI.Services;

/// <summary>
/// Gère la sauvegarde de fichiers via le dialogue Windows natif.
/// Tous les dialogues sont forcés sur le thread UI via Dispatcher.Invoke.
/// </summary>
public class FileExportService
{
    /// <summary>
    /// Ouvre un SaveFileDialog et sauvegarde le contenu.
    /// Retourne le chemin sauvegardé ou null si annulé.
    /// </summary>
    public string? SaveFile(
        string content,
        string suggestedName,
        string extension,
        string? filter = null)
    {
        string? result = null;

        // SaveFileDialog DOIT être sur le thread UI
        Application.Current.Dispatcher.Invoke(() =>
        {
            var dialog = new SaveFileDialog
            {
                FileName        = SanitizeFileName(suggestedName) + extension,
                DefaultExt      = extension,
                Filter          = filter ?? BuildFilter(extension),
                Title           = "Sauvegarder le fichier",
                OverwritePrompt = true
            };

            if (dialog.ShowDialog() != true) return;

            try
            {
                File.WriteAllText(dialog.FileName, content, System.Text.Encoding.UTF8);
                System.Diagnostics.Debug.WriteLine(
                    $"[FileExport] Sauvegardé : {dialog.FileName}");
                result = dialog.FileName;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[FileExport] Erreur écriture : {ex.Message}");
            }
        });

        return result;
    }

    /// <summary>
    /// Sauvegarde plusieurs blocs de code — ouvre un dialogue par bloc.
    /// </summary>
    public List<string> SaveCodeBlocks(
        IReadOnlyList<CodeBlock> blocks,
        string conversationTitle)
    {
        var saved = new List<string>();
        foreach (var block in blocks)
        {
            var path = SaveFile(
                content:       block.Code,
                suggestedName: BuildCodeFileName(conversationTitle, block.Language),
                extension:     block.Extension,
                filter: ContentDetectorService.FileFilters
                    .TryGetValue(block.Extension, out var f) ? f : null);

            if (path is not null)
                saved.Add(path);
        }
        return saved;
    }

    // ── Helpers ────────────────────────────────────────────────────────

    private static string BuildFilter(string extension) => extension switch
    {
        ".cs"     => "C# Script|*.cs|Tous les fichiers|*.*",
        ".py"     => "Python Script|*.py|Tous les fichiers|*.*",
        ".shader" => "Shader File|*.shader|Tous les fichiers|*.*",
        ".json"   => "JSON File|*.json|Tous les fichiers|*.*",
        ".yaml"   => "YAML File|*.yaml|Tous les fichiers|*.*",
        ".md"     => "Markdown File|*.md|Tous les fichiers|*.*",
        ".pdf"    => "PDF Document|*.pdf|Tous les fichiers|*.*",
        _         => "Tous les fichiers|*.*"
    };

    private static string BuildCodeFileName(string title, string lang)
    {
        var baseName = SanitizeFileName(title);
        return lang.ToLower() switch
        {
            "shader" => $"{baseName}_shader",
            "json"   => $"{baseName}_data",
            _        => baseName
        };
    }

    public static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var clean   = new string(name
            .Where(c => !invalid.Contains(c))
            .ToArray())
            .Trim()
            .Replace(' ', '_');
        return string.IsNullOrEmpty(clean)
            ? "export"
            : clean[..Math.Min(clean.Length, 50)];
    }
}
