using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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

    // ── Sélection de texte → Citer ────────────────────────────────────

    private void MessageTextBox_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox tb) return;
        if (tb.Tag is not MessageViewModel msgVm) return;
        msgVm.SelectedText = tb.SelectedText;
    }

    private void QuoteSelection_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        if (btn.Tag is not MessageViewModel msgVm) return;
        if (string.IsNullOrWhiteSpace(msgVm.SelectedText)) return;

        Vm.QuoteFragmentCommand.Execute(msgVm.SelectedText);
        InputTextBox.Focus();
    }

    // ── Thinking toggle ───────────────────────────────────────────────

    private void ThinkingHeader_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        if (btn.Tag is not MessageViewModel msgVm) return;
        msgVm.IsThinkingExpanded = !msgVm.IsThinkingExpanded;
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

    // ── Conversations — clic droit Renommer ──────────────────────────

    private void ConvRename_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem mi) return;
        if (mi.Tag is not ConversationItemViewModel item) return;
        Vm.ConversationList.StartRenameCommand.Execute(item);
    }

    // ── Conversations — clic droit Supprimer ─────────────────────────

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

    // ── Conversations — validation renommage inline ───────────────────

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

    // ── Renommer via bouton dans la topbar ────────────────────────────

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
                Header      = item.IsRequired ? $"{item.ModelId} (requis)" : item.ModelId,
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
