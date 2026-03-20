using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows;

namespace ElRacoonAI.ViewModels;

/// <summary>
/// ViewModel d'un message individuel dans la conversation.
/// Supporte le streaming, le bloc thinking collapsible, et la citation de fragment.
/// </summary>
public partial class MessageViewModel : ObservableObject
{
    // ── Propriétés bindées ─────────────────────────────────────────────

    public string Role { get; }
    public bool IsUser => Role == "user";
    public DateTime Timestamp { get; } = DateTime.Now;

    /// <summary>Contenu principal de la réponse</summary>
    [ObservableProperty]
    private string _content = string.Empty;

    /// <summary>Contenu du bloc thinking</summary>
    [ObservableProperty]
    private string _thinkingContent = string.Empty;

    /// <summary>Vrai si un bloc thinking existe</summary>
    [ObservableProperty]
    private bool _hasThinking;

    /// <summary>Vrai si le bloc thinking est déplié</summary>
    [ObservableProperty]
    private bool _isThinkingExpanded;

    /// <summary>Vrai pendant le streaming (curseur clignotant)</summary>
    [ObservableProperty]
    private bool _isStreaming;

    /// <summary>
    /// Fragment cité au-dessus de ce message (style Discord).
    /// Null si ce message ne contient pas de citation.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQuote))]
    private string? _quotedFragment;

    public bool HasQuote => !string.IsNullOrEmpty(QuotedFragment);

    // ── Constructeurs ──────────────────────────────────────────────────

    public MessageViewModel(string role)
    {
        Role = role;
    }

    public static MessageViewModel FromUser(string content)
    {
        var msg = new MessageViewModel("user");
        msg.Content = content;
        return msg;
    }

    public static MessageViewModel ForStreaming() => new("assistant")
    {
        IsStreaming = true
    };

    // ── Streaming ──────────────────────────────────────────────────────

    public void AppendToken(string token)
    {
        Application.Current.Dispatcher.InvokeAsync(() =>
        {
            Content += token;
        });
    }

    public void AppendThinking(string token)
    {
        Application.Current.Dispatcher.InvokeAsync(() =>
        {
            ThinkingContent += token;
            if (!HasThinking)
            {
                HasThinking = true;
                IsThinkingExpanded = true;
            }
        });
    }

    public void FinalizeStreaming()
    {
        Application.Current.Dispatcher.InvokeAsync(() =>
        {
            IsStreaming = false;
            IsThinkingExpanded = false;
        });
    }

    // ── Sélection de texte → citation ──────────────────────────────────

    /// <summary>
    /// Texte actuellement sélectionné par l'utilisateur dans cette bulle.
    /// Mis à jour par la View via SelectionChanged sur le TextBlock.
    /// </summary>
    [ObservableProperty]
    private string _selectedText = string.Empty;

    public bool HasSelection => !string.IsNullOrWhiteSpace(SelectedText);

    // ── Conversion vers le modèle ──────────────────────────────────────

    public ElRacoonAI.Models.Message ToMessage() =>
        new(Role, Content);
}
