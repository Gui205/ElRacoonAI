using System.Windows;
using ElRacoonAI.Services;
using ElRacoonAI.ViewModels;

namespace ElRacoonAI;

public partial class App : Application
{
    public static ConfigService Config { get; private set; } = null!;
    public static OllamaHttpClient OllamaHttp { get; private set; } = null!;
    public static ModelManager ModelManager { get; private set; } = null!;
    public static OllamaService OllamaService { get; private set; } = null!;
    public static ConversationService ConversationService { get; private set; } = null!;
    public static ConnectionStatusService ConnectionStatus { get; private set; } = null!;

    public static ChatViewModel ChatViewModel { get; private set; } = null!;
    public static SettingsViewModel SettingsViewModel { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 1. Infrastructure
        Config     = new ConfigService();
        OllamaHttp = new OllamaHttpClient(Config);

        // 2. Services
        ModelManager        = new ModelManager(OllamaHttp, Config);
        OllamaService       = new OllamaService(OllamaHttp, ModelManager);
        ConversationService = new ConversationService();
        ConnectionStatus    = new ConnectionStatusService(Config);

        // 3. ViewModels — ModelConfig passée aux profils
        ChatViewModel     = new ChatViewModel(
            OllamaService, ModelManager, ConversationService, Config.Models);
        SettingsViewModel = new SettingsViewModel(Config, OllamaHttp);

        // 4. Fenêtre principale
        var mainWindow = new MainWindow();
        mainWindow.Show();

        // 5. Warmup en arrière-plan
        _ = Task.Run(async () =>
        {
            try
            {
                await ModelManager.WarmUpPermanentModelsAsync();
                await ModelManager.SwitchProfileAsync(ChatViewModel.ActiveProfile);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[App] Warmup error: {ex.Message}");
            }
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ConnectionStatus?.Dispose();
        base.OnExit(e);
    }
}
