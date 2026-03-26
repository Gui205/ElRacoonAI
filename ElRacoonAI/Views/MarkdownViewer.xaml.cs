using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace ElRacoonAI.Views;

public partial class MarkdownViewer : UserControl
{
    // ── Document ───────────────────────────────────────────────────────

    public static readonly DependencyProperty DocumentProperty =
        DependencyProperty.Register(
            nameof(Document), typeof(FlowDocument),
            typeof(MarkdownViewer), new PropertyMetadata(null));

    public FlowDocument? Document
    {
        get => (FlowDocument?)GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    // ── Événement TextSelected ─────────────────────────────────────────

    public static readonly RoutedEvent TextSelectedEvent =
        EventManager.RegisterRoutedEvent(
            nameof(TextSelected), RoutingStrategy.Bubble,
            typeof(TextSelectedEventHandler), typeof(MarkdownViewer));

    public event TextSelectedEventHandler TextSelected
    {
        add    => AddHandler(TextSelectedEvent, value);
        remove => RemoveHandler(TextSelectedEvent, value);
    }

    // ── Constructeur ───────────────────────────────────────────────────

    public MarkdownViewer()
    {
        InitializeComponent();
        Viewer.MouseUp += OnViewerMouseUp;
        Viewer.KeyUp   += OnViewerKeyUp;
    }

    // ── Détection sélection ────────────────────────────────────────────

    private void OnViewerMouseUp(object sender, MouseButtonEventArgs e)
    {
        // Position relative à la MainWindow pour positionner le popup
        var pos = e.GetPosition(Application.Current.MainWindow);
        NotifySelection(pos);
    }

    private void OnViewerKeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down
                  or Key.A or Key.Home or Key.End)
            NotifySelection(new Point(0, 0));
    }

    private void NotifySelection(Point mousePos)
    {
        var text = Viewer.Selection?.Text?.Trim() ?? string.Empty;
        RaiseEvent(new TextSelectedEventArgs(TextSelectedEvent, this, text, mousePos));
    }
}

// ── DTOs ───────────────────────────────────────────────────────────────

public delegate void TextSelectedEventHandler(
    object sender, TextSelectedEventArgs e);

public class TextSelectedEventArgs : RoutedEventArgs
{
    public string SelectedText  { get; }
    public Point  MousePosition { get; }

    public TextSelectedEventArgs(
        RoutedEvent routedEvent, object source,
        string selectedText, Point mousePosition)
        : base(routedEvent, source)
    {
        SelectedText  = selectedText;
        MousePosition = mousePosition;
    }
}
