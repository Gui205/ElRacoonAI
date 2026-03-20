using System.Threading;
using ElRacoonAI.Models.Profiles;
using ElRacoonAI.Services;

namespace ElRacoonAI.Services;

public class ModelManager
{
    private readonly OllamaHttpClient _http;
    private readonly ConfigService _config;

    /// <summary>Modèles toujours en VRAM — lus depuis la config.</summary>
    private HashSet<string> PermanentHot =>
    [
        _config.Models.Router,
        _config.Models.Embedding
    ];

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly HashSet<string> _loadedOnDemand = new();
    private readonly Dictionary<string, HashSet<string>> _userOverrides;

    public ModelManager(OllamaHttpClient http, ConfigService config)
    {
        _http    = http;
        _config  = config;
        _userOverrides = LoadOverrides();
    }

    // ── API publique ───────────────────────────────────────────────────

    public async Task SwitchProfileAsync(
        IProfile newProfile,
        IProfile? previousProfile = null,
        CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var toKeep = GetEffectiveModels(newProfile);

            if (previousProfile is not null)
            {
                var toUnload = _loadedOnDemand
                    .Where(m => !toKeep.Contains(m) && !PermanentHot.Contains(m))
                    .ToList();

                foreach (var model in toUnload)
                {
                    await UnloadAsync(model, ct);
                    _loadedOnDemand.Remove(model);
                }
            }

            foreach (var model in toKeep)
            {
                if (!PermanentHot.Contains(model) && !_loadedOnDemand.Contains(model))
                {
                    await WarmUpAsync(model, ct);
                    _loadedOnDemand.Add(model);
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[ModelManager] SwitchProfile error: {ex.Message}");
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task WarmUpPermanentModelsAsync(CancellationToken ct = default)
    {
        foreach (var model in PermanentHot)
        {
            try { await WarmUpAsync(model, ct); }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[ModelManager] Warmup failed for {model}: {ex.Message}");
            }
        }
    }

    public IReadOnlySet<string> LoadedModels =>
        new HashSet<string>(_loadedOnDemand.Concat(PermanentHot));

    // ── Modèles on-demand disponibles (depuis la config) ──────────────

    /// <summary>
    /// Liste des modèles on-demand pour le menu clic droit.
    /// Lue depuis ModelConfig — pas de noms en dur.
    /// </summary>
    public static IReadOnlyList<string> AllOnDemandModels(ModelConfig models) =>
    [
        models.GameConcept,
        models.FastCoding,
        models.BigOne
    ];

    // ── Surcharges utilisateur ─────────────────────────────────────────

    public HashSet<string> GetEffectiveModels(IProfile profile)
    {
        var models = new HashSet<string>(profile.RequiredModels);
        if (_userOverrides.TryGetValue(profile.Name, out var overrides))
            models.UnionWith(overrides);
        return models;
    }

    public async Task ToggleModelOverrideAsync(
        IProfile profile,
        string modelId,
        bool forceHot,
        CancellationToken ct = default)
    {
        if (!_userOverrides.ContainsKey(profile.Name))
            _userOverrides[profile.Name] = new HashSet<string>();

        if (forceHot)
        {
            _userOverrides[profile.Name].Add(modelId);
            await _lock.WaitAsync(ct);
            try
            {
                if (!_loadedOnDemand.Contains(modelId) && !PermanentHot.Contains(modelId))
                {
                    await WarmUpAsync(modelId, ct);
                    _loadedOnDemand.Add(modelId);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[ModelManager] ToggleOverride error: {ex.Message}");
            }
            finally { _lock.Release(); }
        }
        else
        {
            _userOverrides[profile.Name].Remove(modelId);
            await _lock.WaitAsync(ct);
            try
            {
                if (_loadedOnDemand.Contains(modelId) &&
                    !profile.RequiredModels.Contains(modelId))
                {
                    await UnloadAsync(modelId, ct);
                    _loadedOnDemand.Remove(modelId);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[ModelManager] ToggleOverride unload error: {ex.Message}");
            }
            finally { _lock.Release(); }
        }

        SaveOverrides();
    }

    public bool IsModelForcedHot(IProfile profile, string modelId)
    {
        return _userOverrides.TryGetValue(profile.Name, out var overrides)
               && overrides.Contains(modelId);
    }

    // ── Persistance ────────────────────────────────────────────────────

    private Dictionary<string, HashSet<string>> LoadOverrides()
    {
        try
        {
            var overrides = _config.Config.ModelOverrides;
            if (overrides is null) return new();
            return overrides.ToDictionary(
                kvp => kvp.Key,
                kvp => new HashSet<string>(kvp.Value));
        }
        catch { return new(); }
    }

    private void SaveOverrides()
    {
        var dict = _userOverrides.ToDictionary(
            kvp => kvp.Key,
            kvp => (IReadOnlyList<string>)kvp.Value.ToList());

        var updated = _config.Config with { ModelOverrides = dict };
        _config.UpdateConfig(updated);
    }

    // ── Ollama API ─────────────────────────────────────────────────────

    private async Task WarmUpAsync(string modelId, CancellationToken ct)
    {
        var payload = new { model = modelId, prompt = "", keep_alive = -1 };
        await _http.PostAsync<OllamaGenerateResponse>("/api/generate", payload, ct);
        System.Diagnostics.Debug.WriteLine($"[ModelManager] Loaded: {modelId}");
    }

    private async Task UnloadAsync(string modelId, CancellationToken ct)
    {
        var payload = new { model = modelId, prompt = "", keep_alive = 0 };
        await _http.PostAsync<OllamaGenerateResponse>("/api/generate", payload, ct);
        System.Diagnostics.Debug.WriteLine($"[ModelManager] Unloaded: {modelId}");
    }
}

internal record OllamaGenerateResponse(bool Done);
