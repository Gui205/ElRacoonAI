using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ElRacoonAI.Services;

namespace ElRacoonAI.ViewModels;

/// <summary>
/// ViewModel du panneau de paramètres.
/// Gère : basculement réseau local/Tailscale, édition des URLs, sauvegarde.
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly ConfigService _config;
    private readonly OllamaHttpClient _ollamaHttp;
    private readonly ConnectionStatusService _status;

    // ── Réseau ─────────────────────────────────────────────────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLocal))]
    [NotifyPropertyChangedFor(nameof(IsTailscale))]
    private string _activeNetwork = "local";

    public bool IsLocal => ActiveNetwork == "local";
    public bool IsTailscale => ActiveNetwork == "tailscale";

    // ── URLs locales ───────────────────────────────────────────────────

    [ObservableProperty]
    private string _localOllamaUrl = string.Empty;

    [ObservableProperty]
    private string _localQdrantUrl = string.Empty;

    [ObservableProperty]
    private string _localSearxngUrl = string.Empty;

    // ── URLs Tailscale ─────────────────────────────────────────────────

    [ObservableProperty]
    private string _tailscaleOllamaUrl = string.Empty;

    [ObservableProperty]
    private string _tailscaleQdrantUrl = string.Empty;

    [ObservableProperty]
    private string _tailscaleSearxngUrl = string.Empty;

    // ── État ───────────────────────────────────────────────────────────

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _isTestingConnection;

    // ── Constructeur ───────────────────────────────────────────────────

    public SettingsViewModel(ConfigService config,OllamaHttpClient ollamaHttp,ConnectionStatusService status)
    {
        _config = config;
        _ollamaHttp = ollamaHttp;
        _status = status;
        LoadFromConfig();
    }

    // ── Chargement depuis la config ────────────────────────────────────

    private void LoadFromConfig()
    {
        var c = _config.Config;
        ActiveNetwork      = c.ActiveNetwork;
        LocalOllamaUrl     = c.LocalOllamaUrl;
        LocalQdrantUrl     = c.LocalQdrantUrl;
        LocalSearxngUrl    = c.LocalSearxngUrl;
        TailscaleOllamaUrl  = c.TailscaleOllamaUrl;
        TailscaleQdrantUrl  = c.TailscaleQdrantUrl;
        TailscaleSearxngUrl = c.TailscaleSearxngUrl;
    }

    // ── Basculement réseau ─────────────────────────────────────────────

    /// <summary>
    /// Bascule entre local et Tailscale.
    /// Met à jour les URLs actives et recrée le HttpClient immédiatement.
    /// </summary>
    [RelayCommand]
    private void SwitchNetwork(string profile)
    {
        _config.SetActiveNetwork(profile);
        _ollamaHttp.Refresh();
        ActiveNetwork = profile;
        StatusMessage = $"Réseau actif : {profile} — {_config.OllamaUrl}";
    }

    // ── Sauvegarde manuelle ────────────────────────────────────────────

    /// <summary>
    /// Sauvegarde toutes les URLs modifiées dans appsettings.json.
    /// Recrée le HttpClient si le profil actif est impacté.
    /// </summary>
    [RelayCommand]
    private void SaveSettings()
    {
        var updated = _config.Config with
        {
            LocalOllamaUrl      = LocalOllamaUrl.Trim(),
            LocalQdrantUrl      = LocalQdrantUrl.Trim(),
            LocalSearxngUrl     = LocalSearxngUrl.Trim(),
            TailscaleOllamaUrl  = TailscaleOllamaUrl.Trim(),
            TailscaleQdrantUrl  = TailscaleQdrantUrl.Trim(),
            TailscaleSearxngUrl = TailscaleSearxngUrl.Trim(),
        };

        _config.UpdateConfig(updated);

        // Recalcule les URLs actives et recrée le HttpClient
        _config.SetActiveNetwork(ActiveNetwork);
        _ollamaHttp.Refresh();

        StatusMessage = "Paramètres sauvegardés.";
    }

    // ── Test de connexion ──────────────────────────────────────────────

    /// <summary>
    /// Teste la connexion vers Ollama en appelant /api/tags.
    /// Affiche le résultat dans StatusMessage.
    /// </summary>
    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        IsTestingConnection = true;
        StatusMessage = "Test en cours…";

        try
        {
            var result = await _ollamaHttp.PostAsync<object>(
                "/api/tags", new { }, CancellationToken.None);

            StatusMessage = result is not null
                ? $"Connexion OK — {_config.OllamaUrl}"
                : $"Réponse vide — {_config.OllamaUrl}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Échec : {ex.Message}";
        }
        finally
        {
            IsTestingConnection = false;
        }
    }

    // ── Reset aux valeurs par défaut ───────────────────────────────────

    [RelayCommand]
    private void ResetToDefaults()
    {
        var defaults = AppConfig.Defaults();
        _config.UpdateConfig(defaults);
        LoadFromConfig();
        _ollamaHttp.Refresh();
        StatusMessage = "Valeurs par défaut restaurées.";
    }
}
