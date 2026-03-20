using System.IO;
using System.Text.Json;
using ElRacoonAI.Models;

namespace ElRacoonAI.Services;

/// <summary>
/// Gère la persistance des conversations en JSON local.
/// Dossier : %AppData%\ElRacoonAI\conversations\
/// Un fichier JSON par conversation : {id}.json
/// </summary>
public class ConversationService
{
    private static readonly string ConversationsDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ElRacoonAI", "conversations");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public ConversationService()
    {
        Directory.CreateDirectory(ConversationsDir);
    }

    // ── Chargement ─────────────────────────────────────────────────────

    /// <summary>
    /// Charge toutes les conversations triées par date de mise à jour (plus récente en premier).
    /// </summary>
    public List<Conversation> LoadAll()
    {
        var conversations = new List<Conversation>();

        foreach (var file in Directory.GetFiles(ConversationsDir, "*.json"))
        {
            try
            {
                var json = File.ReadAllText(file);
                var conv = JsonSerializer.Deserialize<Conversation>(json, JsonOptions);
                if (conv is not null)
                    conversations.Add(conv);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[ConversationService] Load error {file}: {ex.Message}");
            }
        }

        return conversations
            .OrderByDescending(c => c.UpdatedAt)
            .ToList();
    }

    /// <summary>Charge une conversation par son ID.</summary>
    public Conversation? LoadById(string id)
    {
        var path = GetPath(id);
        if (!File.Exists(path)) return null;

        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<Conversation>(json, JsonOptions);
        }
        catch { return null; }
    }

    // ── Sauvegarde ─────────────────────────────────────────────────────

    /// <summary>
    /// Sauvegarde ou met à jour une conversation.
    /// Appelé automatiquement après chaque réponse du modèle.
    /// </summary>
    public void Save(Conversation conversation)
    {
        conversation.UpdatedAt = DateTime.Now;
        var json = JsonSerializer.Serialize(conversation, JsonOptions);
        File.WriteAllText(GetPath(conversation.Id), json);
    }

    // ── Suppression ────────────────────────────────────────────────────

    /// <summary>Supprime une conversation par son ID.</summary>
    public void Delete(string id)
    {
        var path = GetPath(id);
        if (File.Exists(path))
            File.Delete(path);
    }

    // ── Renommage ──────────────────────────────────────────────────────

    /// <summary>Renomme une conversation et sauvegarde.</summary>
    public void Rename(string id, string newTitle)
    {
        var conv = LoadById(id);
        if (conv is null) return;
        conv.Title = newTitle.Trim();
        Save(conv);
    }

    // ── Helper ─────────────────────────────────────────────────────────

    private static string GetPath(string id) =>
        Path.Combine(ConversationsDir, $"{id}.json");
}
