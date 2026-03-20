using CommunityToolkit.Mvvm.ComponentModel;
using ElRacoonAI.Models;

namespace ElRacoonAI.ViewModels;

/// <summary>
/// ViewModel d'une conversation dans la liste latérale.
/// </summary>
public partial class ConversationItemViewModel : ObservableObject
{
    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private bool _isActive;

    [ObservableProperty]
    private bool _isRenaming;

    [ObservableProperty]
    private string _renameText = string.Empty;

    public string Id { get; }
    public string ProfileName { get; }
    public string ProfileBadge { get; }
    public string DateGroup { get; }
    public int MessageCount { get; private set; }
    public DateTime UpdatedAt { get; }

    public string MetaText => $"{ProfileName} · {MessageCount} msg";

    public ConversationItemViewModel(Conversation conv)
    {
        Id           = conv.Id;
        Title        = conv.Title;
        ProfileName  = conv.ProfileName;
        ProfileBadge = conv.ProfileBadge;
        DateGroup    = conv.DateGroup;
        MessageCount = conv.MessageCount;
        UpdatedAt    = conv.UpdatedAt;
        RenameText   = conv.Title;
    }

    /// <summary>Met à jour le compteur de messages après une réponse.</summary>
    public void UpdateMessageCount(int count)
    {
        MessageCount = count;
        OnPropertyChanged(nameof(MetaText));
    }
}
