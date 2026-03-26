using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Windows;
using System.Windows.Documents;
using ElRacoonAI.Services;

namespace ElRacoonAI.ViewModels;

public partial class MessageViewModel : ObservableObject
{
    // ── Propriétés bindées ─────────────────────────────────────────────

    public string Role { get; }
    public bool IsUser => Role == "user";
    public DateTime Timestamp { get; } = DateTime.Now;

    [ObservableProperty] private string _content = string.Empty;
    [ObservableProperty] private string _thinkingContent = string.Empty;
    [ObservableProperty] private bool   _hasThinking;
    [ObservableProperty] private bool   _isThinkingExpanded;
    [ObservableProperty] private bool   _isStreaming;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQuote))]
    private string? _quotedFragment;

    public bool HasQuote => !string.IsNullOrEmpty(QuotedFragment);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private string _selectedText = string.Empty;

    public bool HasSelection => !string.IsNullOrWhiteSpace(SelectedText);

    // ── Export ─────────────────────────────────────────────────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExportActions))]
    [NotifyPropertyChangedFor(nameof(HasCodeBlocks))]
    [NotifyPropertyChangedFor(nameof(HasMarkdownExport))]
    [NotifyPropertyChangedFor(nameof(HasPdfExport))]
    private DetectionResult? _detectionResult;

    /// <summary>
    /// FlowDocument rendu depuis le Markdown du Content.
    /// Rendu uniquement après FinalizeStreaming ou RunDetection — jamais pendant le stream.
    /// </summary>
    [ObservableProperty]
    private System.Windows.Documents.FlowDocument? _document;

    partial void OnContentChanged(string value)
    {
        // Ne render QUE si on n'est pas en streaming ET que le message est un assistant
        // Le render final se fait dans FinalizeStreaming() ou RunDetection()
        // Ceci gère uniquement le cas du chargement direct (vm.Content = msg.Content)
        // sans passer par le streaming
        if (!IsUser && !_isStreaming && _finalized)
        {
            Application.Current.Dispatcher.InvokeAsync(() =>
            {
                Document = MarkdownRenderer.Render(value);
            }, System.Windows.Threading.DispatcherPriority.Background);
        }
    }

    public bool HasExportActions  => !IsUser;
    public bool HasCodeBlocks     => DetectionResult?.CodeBlocks.Count > 0;
    public bool HasMarkdownExport => !IsUser;  // toujours visible sur les réponses AI
    public bool HasPdfExport      => !IsUser;  // toujours visible sur les réponses AI

    public string ProfileName       { get; set; } = string.Empty;
    public string ModelId           { get; set; } = string.Empty;
    public string ConversationTitle { get; set; } = string.Empty;

    // ── Guard anti-double FinalizeStreaming ────────────────────────────
    private bool _finalized = false;

    // ── Constructeurs ──────────────────────────────────────────────────

    public MessageViewModel(string role)
    {
        Role = role;
        // Notifie immédiatement les propriétés calculées depuis IsUser
        OnPropertyChanged(nameof(HasExportActions));
        OnPropertyChanged(nameof(HasMarkdownExport));
        OnPropertyChanged(nameof(HasPdfExport));
    }

    public static MessageViewModel FromUser(string content) => new("user")
    {
        _content = content
    };

    public static MessageViewModel ForStreaming() => new("assistant")
    {
        IsStreaming = true
    };

    // ── Streaming ──────────────────────────────────────────────────────

    public void AppendToken(string token)
    {
        Application.Current.Dispatcher.InvokeAsync(
            () => Content += token,
            System.Windows.Threading.DispatcherPriority.Render);
    }

    public void AppendThinking(string token)
    {
        Application.Current.Dispatcher.InvokeAsync(() =>
        {
            ThinkingContent += token;
            if (!HasThinking)
            {
                HasThinking        = true;
                IsThinkingExpanded = true;
            }
        }, System.Windows.Threading.DispatcherPriority.Render);
    }

    public void FinalizeStreaming()
    {
        // Guard — évite le double déclenchement si appelé plusieurs fois
        if (_finalized) return;
        _finalized = true;

        Application.Current.Dispatcher.InvokeAsync(() =>
        {
            IsStreaming        = false;
            IsThinkingExpanded = false;

            if (!IsUser && !string.IsNullOrEmpty(Content))
            {
                // Render Markdown complet maintenant que le stream est fini
                Document = MarkdownRenderer.Render(Content);

                // Détection export
                DetectionResult = App.ContentDetector.Detect(Content);

                if (DetectionResult.HasAnyExport)
                    System.Diagnostics.Debug.WriteLine(
                        $"[ContentDetector] " +
                        $"Code:{DetectionResult.CodeBlocks.Count} " +
                        $"MD:{DetectionResult.HasMarkdown} " +
                        $"PDF:{DetectionResult.HasDocument}");
            }
        });
    }

    /// <summary>
    /// Relance la détection sur un message déjà chargé (depuis conversation).
    /// Appelé par ChatViewModel.LoadConversation pour restaurer les boutons d'export.
    /// </summary>
    public void RunDetection()
    {
        if (IsUser || string.IsNullOrEmpty(Content)) return;
        Document        = MarkdownRenderer.Render(Content);
        DetectionResult = App.ContentDetector.Detect(Content);
    }

    // ── Commandes d'export ─────────────────────────────────────────────

    [RelayCommand]
    private void SaveCodeBlock(CodeBlock block)
    {
        App.FileExport.SaveFile(
            content:       block.Code,
            suggestedName: ConversationTitle,
            extension:     block.Extension,
            filter: ContentDetectorService.FileFilters
                .TryGetValue(block.Extension, out var f) ? f : null);
    }

    [RelayCommand]
    private void SaveAllCodeBlocks()
    {
        if (DetectionResult is null) return;
        App.FileExport.SaveCodeBlocks(DetectionResult.CodeBlocks, ConversationTitle);
    }

    [RelayCommand]
    private void ExportMarkdown()
    {
        App.MarkdownExport.ExportResponse(
            content:           Content,
            conversationTitle: ConversationTitle,
            profileName:       ProfileName,
            modelId:           ModelId);
    }

    [RelayCommand]
    private void ExportPdf()
    {
        App.PdfExport.ExportResponse(
            content:     Content,
            title:       ConversationTitle,
            profileName: ProfileName,
            modelId:     ModelId);
    }

    // ── Conversion ─────────────────────────────────────────────────────

    public ElRacoonAI.Models.Message ToMessage() =>
        new(Role, Content);
}
