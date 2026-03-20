using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ElRacoonAI.Services;

namespace ElRacoonAI;

public partial class MainWindow : Window
{
    private ConnectionStatusService Status => App.ConnectionStatus;

    public MainWindow()
    {
        InitializeComponent();
        ChatViewInstance.DataContext = App.ChatViewModel;

        // Barre de statut
        Status.PropertyChanged += (_, _) =>
            Dispatcher.InvokeAsync(UpdateStatusBar);

        UpdateStatusBar();

        // Icône maximize selon l'état
        StateChanged += (_, _) =>
            MaximizeBtn.Content = WindowState == WindowState.Maximized ? "❐" : "□";
    }

    // ── Barre de statut ───────────────────────────────────────────────

    private void UpdateStatusBar()
    {
        OllamaStatusText.Text = Status.OllamaStatusText;
        OllamaStatusText.Foreground = new SolidColorBrush(
            (Color)ColorConverter.ConvertFromString(Status.OllamaStatusColor));

        QdrantStatusText.Text = Status.QdrantStatusText;
        QdrantStatusText.Foreground = new SolidColorBrush(
            (Color)ColorConverter.ConvertFromString(Status.QdrantStatusColor));

        NetworkText.Text = App.Config.ActiveNetwork == "local"
            ? "🏠 Local" : "🌐 Tailscale";
    }

    private async void ReconnectButton_Click(object sender, RoutedEventArgs e)
    {
        ReconnectButton.IsEnabled = false;
        ReconnectButton.Content   = "↺ Vérification…";
        await Status.CheckAllAsync();
        UpdateStatusBar();
        ReconnectButton.IsEnabled = true;
        ReconnectButton.Content   = "↺ Reconnecter";
    }

    // ── Barre de titre custom ─────────────────────────────────────────

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
            ToggleMaximize();
        else
            DragMove();
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState.Minimized;

    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
        => ToggleMaximize();

    private void CloseButton_Click(object sender, RoutedEventArgs e)
        => Close();

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }
}
