using System.IO;
using System.Text.Json;

namespace ElRacoonAI.Services;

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

    public string OllamaUrl     => _config.OllamaUrl;
    public string QdrantUrl     => _config.QdrantUrl;
    public string SearxngUrl    => _config.SearxngUrl;
    public string ActiveNetwork => _config.ActiveNetwork;
    public AppConfig Config     => _config;
    public ModelConfig Models   => _config.Models;
    public RagConfig Rag        => _config.Rag;
    public WebConfig Web        => _config.Web;
    public SystemConfig System  => _config.System;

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
            var json   = File.ReadAllText(ConfigPath);
            var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions)
                         ?? AppConfig.Defaults();

            // Migrations
            if (config.Models is null)
                config = config with { Models = ModelConfig.Defaults() };
            if (config.Rag is null)
                config = config with { Rag = RagConfig.Defaults() };
            if (config.Web is null)
                config = config with { Web = WebConfig.Defaults() };
            if (config.System is null)
                config = config with { System = SystemConfig.Defaults() };
            // Migration : si TriggerKeywords absent dans l'ancien JSON
            if (config.Web.TriggerKeywords is null || config.Web.TriggerKeywords.Count == 0)
                config = config with { Web = config.Web with
                    { TriggerKeywords = WebConfig.DefaultTriggerKeywords() } };

            return config;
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

// ── AppConfig ──────────────────────────────────────────────────────────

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
    RagConfig Rag,
    WebConfig Web,
    SystemConfig System,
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
        Rag:                  RagConfig.Defaults(),
        Web:                  WebConfig.Defaults(),
        System:               SystemConfig.Defaults(),
        ModelOverrides:       null
    );
}

// ── ModelConfig ────────────────────────────────────────────────────────

public record ModelConfig(
    string Router,
    string Embedding,
    string GameConcept,
    string FastCoding,
    string BigOne
)
{
    public static ModelConfig Defaults() => new(
        Router:      "qwen3:8b",
        Embedding:   "qwen3:embedding",
        GameConcept: "qwen3:14b",
        FastCoding:  "qwen3:14b",
        BigOne:      "qwen3:30b"
    );
}

// ── RagConfig ──────────────────────────────────────────────────────────

public record RagConfig(
    int EmbeddingDimension,
    int TopK,
    float ScoreThreshold,
    IReadOnlyList<string> AvailableCollections,
    int MinMessagesBeforeSave,
    int SaveEveryNMessages
)
{
    public static RagConfig Defaults() => new(
        EmbeddingDimension:    2560,
        TopK:                  5,
        ScoreThreshold:        0.65f,
        AvailableCollections:
        [
            "unity_knowledge",
            "unreal_knowledge",
            "conversations",
            "documents",
            "web_cache",
            "game_design",
            "stargate"
        ],
        MinMessagesBeforeSave: 5,
        SaveEveryNMessages:    5
    );
}

// ── SystemConfig ───────────────────────────────────────────────────────

/// <summary>
/// Configuration du comportement général du système.
/// </summary>
public record SystemConfig(
    /// <summary>
    /// Densité d'emojis dans les réponses AI.
    /// "none"     = aucun emoji
    /// "subtle"   = 1-2 emojis par section (défaut)
    /// "moderate" = comme ChatGPT / Open-WebUI
    /// "free"     = le modèle décide librement
    /// </summary>
    string EmojiDensity
)
{
    public static SystemConfig Defaults() => new(
        EmojiDensity: "subtle"
    );
}

public record WebConfig(
    /// <summary>Nombre de résultats SearXNG retournés</summary>
    int MaxResults,

    /// <summary>Nombre de pages SearXNG à parcourir</summary>
    int MaxPages,

    /// <summary>
    /// Seuil en caractères au-delà duquel les résultats sont résumés.
    /// 500 = favorise l'injection brute (plus fidèle).
    /// </summary>
    int SummarizeThreshold,

    /// <summary>Langue de recherche SearXNG</summary>
    string Language,

    /// <summary>Cache TTL en minutes</summary>
    int CacheTtlMinutes,

    /// <summary>
    /// Mots-clés déclencheurs pour le mode "Internet mots-clés".
    /// Modifiables directement dans appsettings.json sans recompilation.
    /// La détection est insensible à la casse.
    /// </summary>
    IReadOnlyList<string> TriggerKeywords
)
{
    public static WebConfig Defaults() => new(
        MaxResults:         5,
        MaxPages:           1,
        SummarizeThreshold: 500,
        Language:           "fr",
        CacheTtlMinutes:    120,
        TriggerKeywords:    DefaultTriggerKeywords()
    );

    public static IReadOnlyList<string> DefaultTriggerKeywords() =>
    [
        "cherche sur internet",
        "recherche sur internet",
        "à l'aide d'internet",
        "a l'aide d'internet",
        "sur le web",
        "sur internet",
        "cherche sur le net",
        "sur le net",
        "en ligne",
        "actualité",
        "actualités",
        "dernières nouvelles",
        "derniers news",
        "récemment",
        "dernièrement",
        "cette semaine",
        "news",
        "recherche web",
        "trouve sur internet",
        "vérifie sur internet",
        "vérifie en ligne",
        "infos récentes",
        "derniers articles"
    ];
}
