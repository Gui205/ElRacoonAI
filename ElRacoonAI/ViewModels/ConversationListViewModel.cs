using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using ElRacoonAI.Models;
using ElRacoonAI.Services;

namespace ElRacoonAI.ViewModels;

/// <summary>
/// Gère la liste des conversations dans la sidebar gauche.
/// </summary>
public partial class ConversationListViewModel : ObservableObject
{
    private readonly ConversationService _service;

    public ObservableCollection<ConversationItemViewModel> Conversations { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveConversation))]
    private ConversationItemViewModel? _activeConversation;

    [ObservableProperty]
    private string _searchText = string.Empty;

    public bool HasActiveConversation => ActiveConversation is not null;

    /// <summary>Déclenché quand l'utilisateur clique sur une conversation.</summary>
    public event Action<Conversation>? ConversationSelected;

    /// <summary>Déclenché quand l'utilisateur crée une nouvelle conversation.</summary>
    public event Action? NewConversationRequested;

    public ConversationListViewModel(ConversationService service)
    {
        _service = service;
        LoadAll();
    }

    // ── Chargement ─────────────────────────────────────────────────────

    private void LoadAll()
    {
        Conversations.Clear();
        var all = _service.LoadAll();
        foreach (var conv in all)
            Conversations.Add(new ConversationItemViewModel(conv));
    }

    // ── Nouvelle conversation ──────────────────────────────────────────

    [RelayCommand]
    private void NewConversation()
    {
        SetActive(null);
        NewConversationRequested?.Invoke();
    }

    // ── Sélection ─────────────────────────────────────────────────────

    [RelayCommand]
    private void SelectConversation(ConversationItemViewModel item)
    {
        if (item == ActiveConversation) return;

        var conv = _service.LoadById(item.Id);
        if (conv is null) return;

        SetActive(item);
        ConversationSelected?.Invoke(conv);
    }

    // ── Suppression ────────────────────────────────────────────────────

    [RelayCommand]
    private void DeleteConversation(ConversationItemViewModel item)
    {
        _service.Delete(item.Id);
        Conversations.Remove(item);

        if (ActiveConversation == item)
        {
            SetActive(null);
            NewConversationRequested?.Invoke();
        }
    }

    // ── Renommage ──────────────────────────────────────────────────────

    [RelayCommand]
    private void StartRename(ConversationItemViewModel item)
    {
        item.RenameText = item.Title;
        item.IsRenaming = true;
    }

    [RelayCommand]
    private void ConfirmRename(ConversationItemViewModel item)
    {
        if (string.IsNullOrWhiteSpace(item.RenameText)) return;
        _service.Rename(item.Id, item.RenameText);
        item.Title = item.RenameText.Trim();
        item.IsRenaming = false;
    }

    [RelayCommand]
    private void CancelRename(ConversationItemViewModel item)
    {
        item.RenameText = item.Title;
        item.IsRenaming = false;
    }

    // ── API publique (appelée depuis ChatViewModel) ────────────────────

    /// <summary>
    /// Ajoute ou met à jour une conversation dans la liste.
    /// Appelé par ChatViewModel après chaque sauvegarde.
    /// </summary>
    public void UpsertConversation(Conversation conv)
    {
        var existing = Conversations.FirstOrDefault(c => c.Id == conv.Id);
        if (existing is not null)
        {
            existing.Title = conv.Title;
            existing.UpdateMessageCount(conv.MessageCount);
        }
        else
        {
            var item = new ConversationItemViewModel(conv);
            Conversations.Insert(0, item);
            SetActive(item);
        }
    }

    /// <summary>Marque une conversation comme active dans la liste.</summary>
    public void SetActiveById(string id)
    {
        var item = Conversations.FirstOrDefault(c => c.Id == id);
        SetActive(item);
    }

    // ── Recherche ──────────────────────────────────────────────────────

    partial void OnSearchTextChanged(string value)
    {
        // Filtre visuel — implémenté via CollectionView dans la View
    }

    // ── Helper ─────────────────────────────────────────────────────────

    private void SetActive(ConversationItemViewModel? item)
    {
        if (ActiveConversation is not null)
            ActiveConversation.IsActive = false;

        ActiveConversation = item;

        if (ActiveConversation is not null)
            ActiveConversation.IsActive = true;
    }
}
