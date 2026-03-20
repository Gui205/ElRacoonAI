using System.IO;
using System.Text.Json;

namespace ElRacoonAI.Services;

/// <summary>
/// Gère la configuration persistée dans appsettings.json
/// situé à côté de l'exe. Rechargeable à chaud sans redémarrage.
/// </summary>
public class ConfigService
{
    private static readonly string ConfigPath = Path.Combine(
        AppContext.BaseDirectory, "appsettings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private AppConfig _config;

    public ConfigService()
    {
        _config = Load();
    }

    // ── Accesseurs rapides ─────────────────────────────────────────────

    public string OllamaUrl    => _config.OllamaUrl;
    public string QdrantUrl    => _config.QdrantUrl;
    public string SearxngUrl   => _config.SearxngUrl;
    public string ActiveNetwork => _config.ActiveNetwork;
    public AppConfig Config    => _config;

    /// <summary>Raccourci vers la config des modèles.</summary>
    public ModelConfig Models => _config.Models;

    // ── Mise à jour ────────────────────────────────────────────────────

    public void SetActiveNetwork(string profile)
    {
        _config = _config with { ActiveNetwork = profile };
        UpdateUrls();
        Save();
    }

    public void UpdateConfig(AppConfig updated)
    {
        _config = updated;
        Save();
    }

    // ── Persistance ────────────────────────────────────────────────────

    private AppConfig Load()
    {
        if (!File.Exists(ConfigPath))
        {
            var defaults = AppConfig.Defaults();
            Save(defaults);
            return defaults;
        }

        try
        {
            var json = File.ReadAllText(ConfigPath);
            return JsonSerializer.Deserialize<AppConfig>(json, JsonOptions)
                   ?? AppConfig.Defaults();
        }
        catch
        {
            return AppConfig.Defaults();
        }
    }

    private void Save() => Save(_config);

    private void Save(AppConfig config)
    {
        var json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(ConfigPath, json);
    }

    private void UpdateUrls()
    {
        var isLocal = _config.ActiveNetwork == "local";
        _config = _config with
        {
            OllamaUrl  = isLocal ? _config.LocalOllamaUrl  : _config.TailscaleOllamaUrl,
            QdrantUrl  = isLocal ? _config.LocalQdrantUrl  : _config.TailscaleQdrantUrl,
            SearxngUrl = isLocal ? _config.LocalSearxngUrl : _config.TailscaleSearxngUrl
        };
    }
}

// ── Modèle de configuration ────────────────────────────────────────────

public record AppConfig(
    string ActiveNetwork,
    string OllamaUrl,
    string QdrantUrl,
    string SearxngUrl,
    string LocalOllamaUrl,
    string LocalQdrantUrl,
    string LocalSearxngUrl,
    string TailscaleOllamaUrl,
    string TailscaleQdrantUrl,
    string TailscaleSearxngUrl,
    ModelConfig Models,
    Dictionary<string, IReadOnlyList<string>>? ModelOverrides = null
)
{
    public static AppConfig Defaults() => new(
        ActiveNetwork:        "local",
        OllamaUrl:            "http://192.168.1.26:11434",
        QdrantUrl:            "http://192.168.1.26:6333",
        SearxngUrl:           "http://192.168.1.26:8080",
        LocalOllamaUrl:       "http://192.168.1.26:11434",
        LocalQdrantUrl:       "http://192.168.1.26:6333",
        LocalSearxngUrl:      "http://192.168.1.26:8080",
        TailscaleOllamaUrl:   "http://100.x.x.x:11434",
        TailscaleQdrantUrl:   "http://100.x.x.x:6333",
        TailscaleSearxngUrl:  "http://100.x.x.x:8080",
        Models:               ModelConfig.Defaults(),
        ModelOverrides:       null
    );
}

/// <summary>
/// Noms exacts des modèles tels qu'ils apparaissent dans Ollama.
/// À modifier directement dans appsettings.json selon ton installation.
/// </summary>
public record ModelConfig(
    /// <summary>Modèle router + Discussion (HOT permanent)</summary>
    string Router,

    /// <summary>Modèle embeddings RAG (HOT permanent)</summary>
    string Embedding,

    /// <summary>Modèle Game Concept (chargé à la demande)</summary>
    string GameConcept,

    /// <summary>Modèle Fast Coding (chargé à la demande)</summary>
    string FastCoding,

    /// <summary>Modèle The Big One (chargé à la demande)</summary>
    string BigOne
)
{
    /// <summary>
    /// Valeurs par défaut — à adapter selon tes noms Ollama exacts.
    /// Ex: "qwen3:8b", "qwen3:8b-ft", "my-custom-model:latest"
    /// </summary>
    public static ModelConfig Defaults() => new(
        Router:      "qwen3:8b",
        Embedding:   "qwen3:embedding",
        GameConcept: "qwen3:14b",
        FastCoding:  "qwen3:14b",
        BigOne:      "qwen3:30b"
    );
}
