using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Threading;
using ElRacoonAI.Models;
using ElRacoonAI.Models.Profiles;
using ElRacoonAI.Services;

namespace ElRacoonAI.ViewModels;

public partial class ChatViewModel : ObservableObject
{
    private readonly OllamaService      _ollama;
    private readonly ModelManager       _modelManager;
    private readonly ConversationService _convService;
    private readonly RagService         _ragService;
    private readonly WebSearchService   _webSearch;

    // ── Profils ────────────────────────────────────────────────────────

    public IReadOnlyList<IProfile> Profiles { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveProfileName))]
    [NotifyPropertyChangedFor(nameof(TokensMax))]
    private IProfile _activeProfile = null!;

    private IProfile? _previousProfile;
    public string ActiveProfileName => ActiveProfile.Name;
    public int TokensMax => ActiveProfile.ContextTokens;

    // ── Conversations ──────────────────────────────────────────────────

    public ConversationListViewModel ConversationList { get; }
    private Conversation? _currentConversation;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveConversation))]
    private string _currentConversationTitle = "Nouvelle conversation";

    public bool HasActiveConversation => _currentConversation is not null;

    // ── Messages ───────────────────────────────────────────────────────

    public ObservableCollection<MessageViewModel> Messages { get; } = [];
    private readonly List<Message> _history = [];

    // ── Saisie ─────────────────────────────────────────────────────────

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private string _inputText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQuotedFragment))]
    private string? _quotedFragment;

    public bool HasQuotedFragment => !string.IsNullOrEmpty(QuotedFragment);

    // ── Toggles RAG & Web ──────────────────────────────────────────────

    [ObservableProperty] private bool _ragEnabled     = true;
    [ObservableProperty] private bool _saveRagEnabled = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WebStatusText))]
    private bool _webForcedEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WebStatusText))]
    private bool _webTriggerEnabled;

    partial void OnWebForcedEnabledChanged(bool value)
    {
        if (value && WebTriggerEnabled) WebTriggerEnabled = false;
        OnPropertyChanged(nameof(WebStatusText));
    }

    partial void OnWebTriggerEnabledChanged(bool value)
    {
        if (value && WebForcedEnabled) WebForcedEnabled = false;
        OnPropertyChanged(nameof(WebStatusText));
    }

    public string WebStatusText => WebForcedEnabled
        ? "Web : RAG + Internet (forcé)"
        : WebTriggerEnabled
            ? "Web : Internet sur mots-clés"
            : "Web : off";

    // ── État ───────────────────────────────────────────────────────────

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private bool _isStreaming;

    [ObservableProperty] private bool _isSearchingRag;
    [ObservableProperty] private bool _isSearchingWeb;
    [ObservableProperty] private int  _tokensUsed;

    private CancellationTokenSource? _cts;

    // ── Constructeur ───────────────────────────────────────────────────

    public ChatViewModel(
        OllamaService ollama,
        ModelManager modelManager,
        ConversationService convService,
        RagService ragService,
        WebSearchService webSearch,
        ModelConfig modelConfig)
    {
        _ollama       = ollama;
        _modelManager = modelManager;
        _convService  = convService;
        _ragService   = ragService;
        _webSearch    = webSearch;

        Profiles =
        [
            new GameConceptProfile(modelConfig),
            new FastCodingProfile(modelConfig),
            new DiscussionProfile(modelConfig),
            new BigOneProfile(modelConfig)
        ];

        ConversationList = new ConversationListViewModel(_convService);
        ConversationList.ConversationSelected     += LoadConversation;
        ConversationList.NewConversationRequested += StartNewConversation;

        ActiveProfile = Profiles[0];
    }

    // ── Changement de profil ───────────────────────────────────────────

    [RelayCommand]
    private async Task SwitchProfileAsync(IProfile profile)
    {
        if (profile == ActiveProfile) return;
        _previousProfile = ActiveProfile;
        ActiveProfile    = profile;
        await _modelManager.SwitchProfileAsync(profile, _previousProfile);
    }

    // ── Gestion des conversations ──────────────────────────────────────

    private void StartNewConversation()
    {
        _currentConversation     = null;
        CurrentConversationTitle = "Nouvelle conversation";
        Messages.Clear();
        _history.Clear();
        TokensUsed = 0;
        OnPropertyChanged(nameof(HasActiveConversation));
    }

    private void LoadConversation(Conversation conv)
    {
        _currentConversation     = conv;
        CurrentConversationTitle = conv.Title;
        Messages.Clear();
        _history.Clear();

        foreach (var msg in conv.Messages)
        {
            _history.Add(msg);
            var vm = new MessageViewModel(msg.Role);
            vm.Content = msg.Content;

            // Restaure les métadonnées pour les exports
            vm.ProfileName       = conv.ProfileName;
            vm.ModelId           = conv.ProfileName;
            vm.ConversationTitle = conv.Title;

            // Re-détecte le contenu pour restaurer les boutons d'export
            if (msg.Role == "assistant")
                vm.RunDetection();

            Messages.Add(vm);
        }

        var profile = Profiles.FirstOrDefault(p => p.Name == conv.ProfileName);
        if (profile is not null && profile != ActiveProfile)
            ActiveProfile = profile;

        UpdateTokenCount();
        OnPropertyChanged(nameof(HasActiveConversation));
    }

    [RelayCommand]
    private void RenameCurrentConversation(string newTitle)
    {
        if (_currentConversation is null || string.IsNullOrWhiteSpace(newTitle)) return;
        _currentConversation.Title = newTitle.Trim();
        CurrentConversationTitle   = _currentConversation.Title;
        _convService.Save(_currentConversation);
        ConversationList.UpsertConversation(_currentConversation);
    }

    // ── Citation ───────────────────────────────────────────────────────

    [RelayCommand]
    private void QuoteFragment(string fragment)
    {
        if (string.IsNullOrWhiteSpace(fragment)) return;
        QuotedFragment = fragment.Length > 300 ? fragment[..300] + "…" : fragment;
    }

    [RelayCommand]
    private void ClearQuote() => QuotedFragment = null;

    // ── Envoi du message ───────────────────────────────────────────────

    private bool CanSend() => !IsStreaming && !string.IsNullOrWhiteSpace(InputText);

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        var userText    = InputText.Trim();
        InputText       = string.Empty;
        var fullContent = BuildMessageContent(userText);

        var userMsg = MessageViewModel.FromUser(userText);
        userMsg.QuotedFragment = QuotedFragment;
        QuotedFragment = null;

        Messages.Add(userMsg);
        _history.Add(Message.User(fullContent));

        var aiMsg = MessageViewModel.ForStreaming();
        aiMsg.ProfileName       = ActiveProfile.Name;
        aiMsg.ModelId           = ActiveProfile.ModelId;
        aiMsg.ConversationTitle = CurrentConversationTitle;
        Messages.Add(aiMsg);

        _cts        = new CancellationTokenSource();
        IsStreaming = true;

        try
        {
            RagContext? ragContext = null;
            WebContext? webContext = null;

            if (WebForcedEnabled)
            {
                // Mode forcé : RAG + Web simultanément
                IsSearchingRag = true;
                ragContext = await _ragService.SearchAsync(
                    userText, ActiveProfile.DefaultRagCollections, _cts.Token);
                IsSearchingRag = false;

                IsSearchingWeb = true;
                webContext = await _webSearch.SearchAsync(userText, _cts.Token);
                IsSearchingWeb = false;

                System.Diagnostics.Debug.WriteLine(
                    $"[Forcé] RAG:{ragContext?.Chunks.Count ?? 0} " +
                    $"Web:{webContext?.Results.Count ?? 0}");
            }
            else if (WebTriggerEnabled && _webSearch.ContainsTrigger(userText))
            {
                // Mode trigger : Web uniquement (sans RAG)
                IsSearchingWeb = true;
                webContext = await _webSearch.SearchAsync(userText, _cts.Token);
                IsSearchingWeb = false;

                System.Diagnostics.Debug.WriteLine(
                    $"[Trigger] Web:{webContext?.Results.Count ?? 0}");
            }
            else if (RagEnabled)
            {
                // Mode normal : RAG uniquement
                IsSearchingRag = true;
                ragContext = await _ragService.SearchAsync(
                    userText, ActiveProfile.DefaultRagCollections, _cts.Token);
                IsSearchingRag = false;

                System.Diagnostics.Debug.WriteLine(
                    $"[RAG] {ragContext?.Chunks.Count ?? 0} chunks");
            }

            // Stream
            await foreach (var token in _ollama.StreamAsync(
                ActiveProfile, _history, ragContext, webContext, _cts.Token))
            {
                switch (token.Type)
                {
                    case TokenType.Content:  aiMsg.AppendToken(token.Content);    break;
                    case TokenType.Thinking: aiMsg.AppendThinking(token.Content); break;
                }
            }

            aiMsg.FinalizeStreaming();
            _history.Add(Message.Assistant(aiMsg.Content));

            // Met à jour le titre de la conv dans le aiMsg après génération
            aiMsg.ConversationTitle = CurrentConversationTitle;

            await SaveCurrentConversationAsync(userText);

            if (SaveRagEnabled && _currentConversation is not null)
            {
                _ = Task.Run(async () =>
                {
                    await _ragService.SaveExchangeAsync(
                        _currentConversation.Id,
                        userText, aiMsg.Content,
                        ActiveProfile.Name,
                        CancellationToken.None);
                });
            }

            if (_history.Count % 20 == 0)
                await CompressHistoryAsync();

            UpdateTokenCount();
        }
        catch (OperationCanceledException) { aiMsg.FinalizeStreaming(); }
        catch (Exception ex)
        {
            aiMsg.AppendToken($"\n\n⚠️ Erreur : {ex.Message}");
            aiMsg.FinalizeStreaming();
        }
        finally
        {
            IsSearchingRag = false;
            IsSearchingWeb = false;
            IsStreaming    = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    private void CancelStream() => _cts?.Cancel();

    // ── Export conversation complète ───────────────────────────────────

    /// <summary>Sauvegarde la conversation complète en .md</summary>
    [RelayCommand]
    private void SaveConversationMarkdown()
    {
        if (_currentConversation is null) return;
        App.MarkdownExport.ExportConversation(
            messages:          _currentConversation.Messages,
            conversationTitle: CurrentConversationTitle,
            profileName:       ActiveProfile.Name,
            modelId:           ActiveProfile.ModelId);
    }

    /// <summary>Exporte la conversation complète en PDF</summary>
    [RelayCommand]
    private void ExportConversationPdf()
    {
        if (_currentConversation is null) return;

        // Construit un Markdown de toute la conversation
        var sb = new System.Text.StringBuilder();
        foreach (var msg in _currentConversation.Messages
            .Where(m => m.Role != "system"))
        {
            if (msg.Role == "user")
                sb.AppendLine($"---\n\n**👤 Utilisateur**\n\n{msg.Content}\n");
            else
                sb.AppendLine($"**🤖 Assistant**\n\n{msg.Content}\n");
        }

        App.PdfExport.ExportResponse(
            content:     sb.ToString(),
            title:       CurrentConversationTitle,
            profileName: ActiveProfile.Name,
            modelId:     ActiveProfile.ModelId);
    }

    // ── Sauvegarde automatique ─────────────────────────────────────────

    private async Task SaveCurrentConversationAsync(string firstUserMessage)
    {
        if (_currentConversation is null)
        {
            _currentConversation = new Conversation
            {
                ProfileName = ActiveProfile.Name,
                Messages    = new List<Message>(_history)
            };

            var title = await GenerateTitleAsync(firstUserMessage);
            _currentConversation.Title = title;
            CurrentConversationTitle   = title;

            // Met à jour le titre dans le dernier message AI
            if (Messages.LastOrDefault(m => !m.IsUser) is { } lastAi)
                lastAi.ConversationTitle = title;

            OnPropertyChanged(nameof(HasActiveConversation));
        }
        else
        {
            _currentConversation.Messages = new List<Message>(_history);
        }

        _convService.Save(_currentConversation);
        ConversationList.UpsertConversation(_currentConversation);
        ConversationList.SetActiveById(_currentConversation.Id);
    }

    private async Task<string> GenerateTitleAsync(string firstMessage)
    {
        try
        {
            var payload = new
            {
                model    = App.Config.Models.Router,
                messages = new[]
                {
                    new { role = "system", content =
                        "Génère un titre très court (3-5 mots max) en français. " +
                        "Réponds UNIQUEMENT avec le titre, sans guillemets ni ponctuation." },
                    new { role = "user", content = firstMessage }
                },
                stream  = false,
                options = new { num_ctx = 512 }
            };

            using var response = await App.OllamaHttp.PostStreamAsync("/api/chat", payload);
            var sb = new System.Text.StringBuilder();
            await foreach (var chunk in OllamaHttpClient.ReadNdJsonAsync<OllamaTitleChunk>(response))
            {
                if (chunk.Message?.Content is { } text) sb.Append(text);
                if (chunk.Done) break;
            }

            var title = sb.ToString().Trim();
            return string.IsNullOrEmpty(title) ? FallbackTitle(firstMessage) : title;
        }
        catch { return FallbackTitle(firstMessage); }
    }

    private static string FallbackTitle(string msg) =>
        msg.Length > 40 ? msg[..40].Trim() + "…" : msg.Trim();

    // ── Menu clic droit profil ─────────────────────────────────────────

    public IReadOnlyList<ModelOverrideItem> GetModelOverrideItems(IProfile profile) =>
        ModelManager.AllOnDemandModels(App.Config.Models)
            .Select(modelId => new ModelOverrideItem(
                ModelId:    modelId,
                IsChecked:  _modelManager.IsModelForcedHot(profile, modelId)
                            || profile.RequiredModels.Contains(modelId),
                IsRequired: profile.RequiredModels.Contains(modelId)))
            .ToList();

    [RelayCommand]
    private async Task ToggleModelOverrideAsync(ToggleModelOverrideArgs args) =>
        await _modelManager.ToggleModelOverrideAsync(
            args.Profile, args.ModelId, args.ForceHot);

    // ── Helpers ────────────────────────────────────────────────────────

    private string BuildMessageContent(string userText) =>
        string.IsNullOrEmpty(QuotedFragment)
            ? userText
            : $"> {QuotedFragment}\n\n{userText}";

    private async Task CompressHistoryAsync()
    {
        try
        {
            var summary = await _ollama.SummarizeAsync(_history);
            var recent  = _history.TakeLast(10).ToList();
            _history.Clear();
            _history.Add(Message.System($"## Résumé\n{summary}"));
            _history.AddRange(recent);

            if (SaveRagEnabled && _currentConversation is not null)
            {
                _ = Task.Run(async () =>
                {
                    await _ragService.SaveSummaryAsync(
                        _currentConversation.Id,
                        summary, ActiveProfile.Name,
                        CancellationToken.None);
                });
            }
        }
        catch { }
    }

    private void UpdateTokenCount() =>
        TokensUsed = _history.Sum(m => m.Content.Length) / 4;
}

internal record OllamaTitleChunk(OllamaTitleMessage? Message, bool Done);
internal record OllamaTitleMessage(string Role, string Content);
public record ModelOverrideItem(string ModelId, bool IsChecked, bool IsRequired);
public record ToggleModelOverrideArgs(IProfile Profile, string ModelId, bool ForceHot);
