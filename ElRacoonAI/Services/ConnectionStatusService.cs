using System.Net.Http;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ElRacoonAI.Services;

/// <summary>
/// Surveille la connectivité vers Ollama et Qdrant.
/// Se rafraîchit automatiquement toutes les 30 secondes.
/// </summary>
public partial class ConnectionStatusService : ObservableObject, IDisposable
{
    private readonly ConfigService _config;
    private readonly HttpClient _http;
    private Timer? _timer;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OllamaStatusText))]
    [NotifyPropertyChangedFor(nameof(OllamaStatusColor))]
    private bool _ollamaConnected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(QdrantStatusText))]
    [NotifyPropertyChangedFor(nameof(QdrantStatusColor))]
    private bool _qdrantConnected;

    [ObservableProperty]
    private bool _isChecking;

    public string OllamaStatusText => OllamaConnected
        ? $"● Ollama connecté"
        : $"● Ollama non connecté";

    public string QdrantStatusText => QdrantConnected
        ? $"● Qdrant connecté"
        : $"● Qdrant non connecté";

    public string OllamaStatusColor => OllamaConnected ? "#1D9E75" : "#C42B1C";
    public string QdrantStatusColor => QdrantConnected ? "#1D9E75" : "#C42B1C";

    public ConnectionStatusService(ConfigService config)
    {
        _config = config;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };

        // Vérifie toutes les 30 secondes
        _timer = new Timer(
            async _ => await CheckAllAsync(),
            null,
            TimeSpan.Zero,
            TimeSpan.FromSeconds(30));
    }

    /// <summary>Test manuel déclenché par le bouton "Reconnecter".</summary>
    public async Task CheckAllAsync(CancellationToken ct = default)
    {
        IsChecking = true;
        try
        {
            await Task.WhenAll(
                CheckOllamaAsync(ct),
                CheckQdrantAsync(ct));
        }
        finally
        {
            IsChecking = false;
        }
    }

    private async Task CheckOllamaAsync(CancellationToken ct)
    {
        try
        {
            var url = _config.OllamaUrl.TrimEnd('/') + "/api/tags";
            var response = await _http.GetAsync(url, ct);
            OllamaConnected = response.IsSuccessStatusCode;
        }
        catch
        {
            OllamaConnected = false;
        }
    }

    private async Task CheckQdrantAsync(CancellationToken ct)
    {
        try
        {
            var url = _config.QdrantUrl.TrimEnd('/') + "/healthz";
            var response = await _http.GetAsync(url, ct);
            QdrantConnected = response.IsSuccessStatusCode;
        }
        catch
        {
            QdrantConnected = false;
        }
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _http.Dispose();
    }
}
