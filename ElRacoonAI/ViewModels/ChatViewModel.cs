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
    private readonly OllamaService _ollama;
    private readonly ModelManager _modelManager;
    private readonly ConversationService _convService;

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

    // ── État ───────────────────────────────────────────────────────────

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private bool _isStreaming;

    [ObservableProperty] private bool _ragEnabled = true;
    [ObservableProperty] private int _webSearchCount;
    [ObservableProperty] private bool _saveRagEnabled = true;
    [ObservableProperty] private int _tokensUsed;

    private CancellationTokenSource? _cts;

    // ── Constructeur ───────────────────────────────────────────────────

    public ChatViewModel(
        OllamaService ollama,
        ModelManager modelManager,
        ConversationService convService,
        ModelConfig modelConfig)
    {
        _ollama       = ollama;
        _modelManager = modelManager;
        _convService  = convService;

        // Profils initialisés avec les noms de modèles depuis la config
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

    // ── Citation style Discord ─────────────────────────────────────────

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
        Messages.Add(aiMsg);

        _cts        = new CancellationTokenSource();
        IsStreaming = true;

        try
        {
            await foreach (var token in _ollama.StreamAsync(
                ActiveProfile, _history, ct: _cts.Token))
            {
                switch (token.Type)
                {
                    case TokenType.Content:  aiMsg.AppendToken(token.Content);    break;
                    case TokenType.Thinking: aiMsg.AppendThinking(token.Content); break;
                }
            }

            aiMsg.FinalizeStreaming();
            _history.Add(Message.Assistant(aiMsg.Content));

            await SaveCurrentConversationAsync(userText);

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
            IsStreaming = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    private void CancelStream() => _cts?.Cancel();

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
                        "Génère un titre très court (3-5 mots max) en français pour cette conversation. " +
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
        catch
        {
            return FallbackTitle(firstMessage);
        }
    }

    private static string FallbackTitle(string firstMessage) =>
        firstMessage.Length > 40
            ? firstMessage[..40].Trim() + "…"
            : firstMessage.Trim();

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
        await _modelManager.ToggleModelOverrideAsync(args.Profile, args.ModelId, args.ForceHot);

    // ── Helpers privés ─────────────────────────────────────────────────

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
