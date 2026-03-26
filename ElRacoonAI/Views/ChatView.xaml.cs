using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ElRacoonAI.Services;
using ElRacoonAI.ViewModels;

namespace ElRacoonAI.Views;

public partial class ChatView : UserControl
{
    private ChatViewModel Vm => (ChatViewModel)DataContext;

    public ChatView()
    {
        InitializeComponent();

        Loaded += (_, _) =>
        {
            if (DataContext is ChatViewModel vm)
                vm.Messages.CollectionChanged += (_, _) => ScrollToBottom();
        };
    }

    // ── Sélection de texte → Popup flottant ──────────────────────────

    // Stocke le dernier texte sélectionné et le VM associé
    private string _pendingSelectedText = string.Empty;

    private void MessageTextBox_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox tb) return;
        if (tb.Tag is not MessageViewModel msgVm) return;

        var text = tb.SelectedText.Trim();
        msgVm.SelectedText = text;

        if (!string.IsNullOrWhiteSpace(text))
        {
            _pendingSelectedText = text;
            // Positionne le popup à la position actuelle de la souris
            var mousePos = System.Windows.Input.Mouse.GetPosition(
                Application.Current.MainWindow);
            ShowReplyPopup(mousePos);
        }
        else
        {
            ReplyPopup.IsOpen = false;
        }
    }

    private void MarkdownViewer_TextSelected(object sender, TextSelectedEventArgs e)
    {
        if (sender is not MarkdownViewer viewer) return;
        if (viewer.Tag is not MessageViewModel msgVm) return;

        // Nettoie le texte des artefacts de FlowDocument
        var cleanText = CleanFlowDocumentText(e.SelectedText);
        msgVm.SelectedText = cleanText;

        if (!string.IsNullOrWhiteSpace(cleanText))
        {
            _pendingSelectedText = cleanText;
            ShowReplyPopup(e.MousePosition);
        }
        else
        {
            ReplyPopup.IsOpen = false;
        }
    }

    private void ShowReplyPopup(System.Windows.Point mousePos)
    {
        // Positionne légèrement au-dessus de la souris
        ReplyPopup.HorizontalOffset = mousePos.X - 10;
        ReplyPopup.VerticalOffset   = mousePos.Y - 40;
        ReplyPopup.IsOpen           = true;
    }

    private void ReplyPopupButton_Click(object sender, RoutedEventArgs e)
    {
        ReplyPopup.IsOpen = false;

        if (!string.IsNullOrWhiteSpace(_pendingSelectedText))
        {
            Vm.QuoteFragmentCommand.Execute(_pendingSelectedText);
            _pendingSelectedText = string.Empty;
            InputTextBox.Focus();
        }
    }

    /// <summary>
    /// Nettoie le texte extrait du FlowDocument — retire les caractères
    /// parasites introduits par la sérialisation WPF.
    /// </summary>
    private static string CleanFlowDocumentText(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        // Retire les caractères de séparation Unicode introduits par FlowDocument
        var clean = text
            .Replace("\r\n", " ")
            .Replace("\r", " ")
            .Replace("\n", " ");

        // Normalise les espaces multiples
        clean = System.Text.RegularExpressions.Regex
            .Replace(clean, @"\s{2,}", " ")
            .Trim();

        return clean;
    }

    // ── Thinking toggle ───────────────────────────────────────────────

    private void ThinkingHeader_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        if (btn.Tag is not MessageViewModel msgVm) return;
        msgVm.IsThinkingExpanded = !msgVm.IsThinkingExpanded;
    }

    // ── Export : sauvegarde d'un bloc de code ─────────────────────────

    private void SaveCodeBlock_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        if (btn.Tag is not CodeBlock block) return;

        // Remonte l'arbre visuel pour trouver le MessageViewModel
        var msgVm = FindMessageViewModel(btn);
        if (msgVm is not null)
            msgVm.SaveCodeBlockCommand.Execute(block);
        else
        {
            // Fallback direct si le VM n'est pas trouvé
            App.FileExport.SaveFile(
                content:       block.Code,
                suggestedName: block.Language,
                extension:     block.Extension,
                filter: ContentDetectorService.FileFilters
                    .TryGetValue(block.Extension, out var f) ? f : null);
        }
    }

    /// <summary>
    /// Remonte l'arbre visuel depuis un élément jusqu'à trouver
    /// un DataContext de type MessageViewModel.
    /// </summary>
    private static MessageViewModel? FindMessageViewModel(DependencyObject element)
    {
        var current = VisualTreeHelper.GetParent(element);
        while (current is not null)
        {
            if (current is FrameworkElement fe &&
                fe.DataContext is MessageViewModel vm)
                return vm;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    // ── Envoi avec Entrée ─────────────────────────────────────────────

    private void InputTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers != ModifierKeys.Shift)
        {
            e.Handled = true;
            if (Vm.SendCommand.CanExecute(null))
                Vm.SendCommand.Execute(null);
        }
    }

    // ── Conversations — clic sur un item ─────────────────────────────

    private void ConvItem_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border border) return;
        if (border.Tag is not ConversationItemViewModel item) return;
        Vm.ConversationList.SelectConversationCommand.Execute(item);
    }

    private void ConvRename_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem mi) return;
        if (mi.Tag is not ConversationItemViewModel item) return;
        Vm.ConversationList.StartRenameCommand.Execute(item);
    }

    private void ConvDelete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem mi) return;
        if (mi.Tag is not ConversationItemViewModel item) return;

        var result = MessageBox.Show(
            $"Supprimer « {item.Title} » ?",
            "Confirmation", MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (result == MessageBoxResult.Yes)
            Vm.ConversationList.DeleteConversationCommand.Execute(item);
    }

    private void ConvRenameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox tb) return;
        if (tb.Tag is not ConversationItemViewModel item) return;

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            Vm.ConversationList.ConfirmRenameCommand.Execute(item);
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Vm.ConversationList.CancelRenameCommand.Execute(item);
        }
    }

    // ── Renommer via bouton topbar ────────────────────────────────────

    private void RenameConversation_Click(object sender, RoutedEventArgs e)
    {
        var current = Vm.ConversationList.ActiveConversation;
        if (current is null) return;
        Vm.ConversationList.StartRenameCommand.Execute(current);
    }

    // ── Menu clic droit profil ────────────────────────────────────────

    private void ProfileContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu) return;
        if (menu.Tag is not ElRacoonAI.Models.Profiles.IProfile profile) return;

        menu.Items.Clear();

        var header = new MenuItem
        {
            Header    = "Modèles HOT pour ce profil",
            IsEnabled = false,
            Foreground = System.Windows.Media.Brushes.Gray
        };
        menu.Items.Add(header);
        menu.Items.Add(new Separator());

        foreach (var item in Vm.GetModelOverrideItems(profile))
        {
            var menuItem = new MenuItem
            {
                Header      = item.IsRequired
                    ? $"{item.ModelId} (requis)"
                    : item.ModelId,
                IsChecked   = item.IsChecked,
                IsEnabled   = !item.IsRequired,
                IsCheckable = !item.IsRequired
            };

            menuItem.Click += (_, _) =>
            {
                Vm.ToggleModelOverrideCommand.Execute(
                    new ToggleModelOverrideArgs(profile, item.ModelId, !item.IsChecked));
            };

            menu.Items.Add(menuItem);
        }
    }

    // ── Scroll automatique ────────────────────────────────────────────

    private void ScrollToBottom()
    {
        Dispatcher.InvokeAsync(
            () => MessagesScrollViewer.ScrollToBottom(),
            System.Windows.Threading.DispatcherPriority.Background);
    }
}
