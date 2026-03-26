using System.Windows;
using ElRacoonAI.Services;
using ElRacoonAI.ViewModels;
using QuestPDF.Infrastructure;

namespace ElRacoonAI;

public partial class App : Application
{
    public static ConfigService Config { get; private set; } = null!;
    public static OllamaHttpClient OllamaHttp { get; private set; } = null!;
    public static QdrantHttpClient QdrantHttp { get; private set; } = null!;
    public static ModelManager ModelManager { get; private set; } = null!;
    public static OllamaService OllamaService { get; private set; } = null!;
    public static RagService RagService { get; private set; } = null!;
    public static WebSearchService WebSearch { get; private set; } = null!;
    public static ConversationService ConversationService { get; private set; } = null!;
    public static ConnectionStatusService ConnectionStatus { get; private set; } = null!;

    // Services export Sprint 3
    public static ContentDetectorService ContentDetector { get; private set; } = null!;
    public static FileExportService FileExport { get; private set; } = null!;
    public static MarkdownExportService MarkdownExport { get; private set; } = null!;
    public static PdfExportService PdfExport { get; private set; } = null!;

    public static ChatViewModel ChatViewModel { get; private set; } = null!;
    public static SettingsViewModel SettingsViewModel { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Licence QuestPDF communautaire
        QuestPDF.Settings.License = LicenseType.Community;

        // 1. Infrastructure
        Config     = new ConfigService();
        OllamaHttp = new OllamaHttpClient(Config);
        QdrantHttp = new QdrantHttpClient(Config);

        // 2. Services core
        ModelManager        = new ModelManager(OllamaHttp, Config);
        OllamaService       = new OllamaService(OllamaHttp, ModelManager, Config);
        RagService          = new RagService(OllamaHttp, QdrantHttp, Config);
        WebSearch           = new WebSearchService(Config, OllamaHttp);
        ConversationService = new ConversationService();
        ConnectionStatus    = new ConnectionStatusService(Config);

        // 3. Services export
        ContentDetector = new ContentDetectorService();
        FileExport      = new FileExportService();
        MarkdownExport  = new MarkdownExportService(FileExport);
        PdfExport       = new PdfExportService();

        // 4. ViewModels
        var modelConfig = Config.Models ?? ModelConfig.Defaults();
        ChatViewModel     = new ChatViewModel(
            OllamaService, ModelManager, ConversationService,
            RagService, WebSearch, modelConfig);
        SettingsViewModel = new SettingsViewModel(Config, OllamaHttp, ConnectionStatus);

        // 5. Fenêtre principale
        var mainWindow = new MainWindow();
        mainWindow.Show();

        // 6. Warmup
        _ = Task.Run(async () =>
        {
            try
            {
                await ModelManager.WarmUpPermanentModelsAsync();
                await ModelManager.SwitchProfileAsync(ChatViewModel.ActiveProfile);
                await QdrantHttp.DetectVersionAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[App] Startup error: {ex.Message}");
            }
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ConnectionStatus?.Dispose();
        base.OnExit(e);
    }
}
