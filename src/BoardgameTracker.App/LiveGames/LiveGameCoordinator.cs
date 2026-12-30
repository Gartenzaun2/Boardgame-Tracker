using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Settings.Navigation;
using BoardgameTracker.Core.GameSessions;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.LiveGames;

/// <summary>
/// One host singleton serializes preference changes, native callbacks and publication.
/// SQLite separately protects the session against writers outside this host.
/// </summary>
public sealed class LiveGameCoordinator {
    private readonly LiveGamePreferences _preferences;
    private readonly ILiveGameAdapter _adapter;
    private readonly GameSessionsQuery _gameSessionsQuery;
    private readonly RunningGameSessionUseCase _runningGameSessionUseCase;
    private readonly DatabaseInitializer _databaseInitializer;
    private readonly IAppNavigationSettingsStore _navigationSettingsStore;
    private readonly IEnumerable<ILiveGameExtension> _extensions;
    private readonly ILogger<LiveGameCoordinator> _logger;

    public LiveGameCoordinator(LiveGamePreferences preferences, ILiveGameAdapter adapter, GameSessionsQuery gameSessionsQuery, RunningGameSessionUseCase runningGameSessionUseCase, DatabaseInitializer databaseInitializer, IAppNavigationSettingsStore navigationSettingsStore, IEnumerable<ILiveGameExtension> extensions, ILogger<LiveGameCoordinator> logger) {
        _preferences = preferences;
        _adapter = adapter;
        _gameSessionsQuery = gameSessionsQuery;
        _runningGameSessionUseCase = runningGameSessionUseCase;
        _databaseInitializer = databaseInitializer;
        _navigationSettingsStore = navigationSettingsStore;
        _extensions = extensions;
        _logger = logger;
    }

    /// <summary>Keeps a change and the resulting native publication together across awaits within this host.</summary>
    private readonly SemaphoreSlim _gate = new(1);

    /// <summary>Reports a successful pause or resume from a live action while the coordinator still holds its gate.</summary>
    public event Action<Guid>? TimingChanged;
    /// <summary>Requests a preference refresh after releasing the gate, even if synchronization failed.</summary>
    public event Action? DisplayChanged;
    public bool Supported => _adapter is not UnavailableLiveGameAdapter;
    public bool Available { get; private set; }

    public Task SelectAsync(Guid gameSessionId)
        => ExecuteAsync(async () => {
            if (await _gameSessionsQuery.GetRunningAsync(gameSessionId) != null)
                Select(gameSessionId);
        });

    private void Select(Guid gameSessionId) {
        if (_preferences.Selection?.SessionId != gameSessionId)
            _preferences.Selection = new(gameSessionId, Guid.NewGuid(), false);
    }

    public Task SetGlobalAsync(bool enabled)
        => ExecuteAsync(() => {
            _preferences.SetGlobal(enabled);
            return Task.CompletedTask;
        });

    public Task SetGameAsync(string key, bool enabled)
        => ExecuteAsync(() => {
            if (_preferences.Global)
                _preferences.SetGame(key, enabled);
            return Task.CompletedTask;
        });

    public Task SetSessionAsync(Guid gameSessionId, bool enabled)
        => ExecuteAsync(async () => {
            if (await _gameSessionsQuery.GetRunningAsync(gameSessionId) is not { } gameSession || !_preferences.Get(gameSession.GameKey, gameSessionId).CanEditSession)
                return;
            _preferences.SetSession(gameSessionId, enabled);
            if (enabled)
                Select(gameSessionId);
        });

    public Task EndedAsync(Guid gameSessionId)
        => ExecuteAsync(() => {
            Forget(gameSessionId);
            return Task.CompletedTask;
        });

    private void Forget(Guid gameSessionId) {
        _preferences.SetSession(gameSessionId, true);
        if (_preferences.Selection?.SessionId == gameSessionId)
            _preferences.Selection = null;
    }

    public Task RemovedAsync(Guid displayId)
        => ExecuteAsync(() => {
            if (_preferences.Selection is { Started: true } current && current.DisplayId == displayId)
                Dismiss(current);
            return Task.CompletedTask;
        });

    private void Dismiss(LiveSelection current) {
        _preferences.SetSession(current.SessionId, false);
        _preferences.Selection = null;
    }

    internal async Task<GameSessionTiming?> ReadTimingAsync(Guid gameSessionId)
        => (await _gameSessionsQuery.GetRunningAsync(gameSessionId))?.Timing;

    public Task RefreshAsync()
        => ExecuteAsync();

    public Task RestoreAsync()
        => ExecuteAsync(async () => {
            // A process may have died after scoring committed but before preference cleanup.
            foreach (Guid gameSessionId in _preferences.Disabled) {
                if (await _gameSessionsQuery.GetRunningAsync(gameSessionId) == null)
                    Forget(gameSessionId);
            }
        });

    /// <summary>Routes only callbacks for the selected, enabled display to the current session's registered handler.</summary>
    /// <returns>False for unknown actions, obsolete displays and rejected or failed writes.</returns>
    public async Task<bool> HandleAsync(LiveGameReference reference, LiveGameAction action) {
        bool changed = false;
        if (action is not (LiveGameAction.Pause or LiveGameAction.Resume or LiveGameAction.Module)
            || reference.SessionId == Guid.Empty || reference.DisplayId == Guid.Empty)
            return false;
        await ExecuteAsync(async () => {
            await _databaseInitializer.InitializeAsync();
            if (_preferences.Selection != new LiveSelection(reference.SessionId, reference.DisplayId, true))
                return;
            LiveGameStatus status = await _adapter.InspectAsync();
            if (!status.Available || status.DisplayId != reference.DisplayId || status.SessionId != reference.SessionId)
                return;

            RunningGameSession? gameSession = await _gameSessionsQuery.GetRunningAsync(reference.SessionId);
            if (gameSession == null || !_preferences.Get(gameSession.GameKey, gameSession.Id).Enabled)
                return;

            if (action == LiveGameAction.Module) {
                ILiveGameExtension? extension = _extensions.SingleOrDefault(extension => extension.CanHandle(gameSession.GameKey));
                changed = extension != null && await extension.HandleActionAsync(reference);
            } else {
                PauseResult result = await _runningGameSessionUseCase.TrySetPausedAsync(gameSession.Id, action == LiveGameAction.Pause,
                    reference.Timing, reference.ModifiedAt);
                changed = result.Changed;
            }
            if (changed)
                TimingChanged?.Invoke(gameSession.Id);
        });
        return changed;
    }

    /// <summary>Serializes publication and isolates optional presentation failures from committed app actions.</summary>
    private async Task ExecuteAsync(Func<Task>? change = null) {
        await _gate.WaitAsync();
        try {
            if (change != null)
                await change();
            await PublishAsync();
        } catch (Exception exception) {
            _logger.LogWarning(exception, "Could not synchronize the live game display.");
        } finally {
            _gate.Release();
            try {
                DisplayChanged?.Invoke();
            } catch (Exception exception) {
                _logger.LogWarning(exception, "Could not refresh the live game switch.");
            }
        }
    }

    /// <summary>Reconciles the selected session with the display reported by the platform.</summary>
    /// <remarks>
    /// <para>The session ID identifies the game in progress. The display ID identifies one attempt
    /// to show it. Disabling the display or losing platform availability rotates that ID so a delayed
    /// removal callback cannot dismiss a replacement for the same session.</para>
    /// <para>While the session is enabled and the platform is available, a missing match has two meanings.
    /// Before confirmation we can start the display. After confirmation we treat its disappearance
    /// as dismissal and disable it for this session, so a refresh will not recreate it.</para>
    /// </remarks>
    private async Task PublishAsync() {
        LiveSelection? selection = _preferences.Selection;
        RunningGameSession? gameSession = null;
        if (selection is { } selected)
            gameSession = await _gameSessionsQuery.GetRunningAsync(selected.SessionId);
        if (selection is { } previous && gameSession == null)
            Forget(previous.SessionId);

        bool enabled = gameSession != null && _preferences.Get(gameSession.GameKey, gameSession.Id).Enabled;
        // Even an unconfirmed start may already have created a native display.
        if (!enabled && gameSession != null && selection is { } active)
            _preferences.Selection = new(active.SessionId, Guid.NewGuid(), false);

        LiveGameStatus status = await _adapter.InspectAsync();
        Available = status.Available;
        if (!enabled || selection is not { } current || gameSession == null || !status.Available) {
            if (enabled && selection is { } unavailable)
                _preferences.Selection = new(unavailable.SessionId, Guid.NewGuid(), false);
            if (status.DisplayId.HasValue)
                await _adapter.EndAsync();
            return;
        }

        bool matches = status.DisplayId == current.DisplayId && status.SessionId == gameSession.Id;
        if (current.Started && !matches) {
            Dismiss(current);
            if (status.DisplayId.HasValue)
                await _adapter.EndAsync();
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        TimeSpan duration = gameSession.Timing.GetNetDuration(now);
        bool paused = gameSession.Timing.IsPaused;
        ILiveGameExtension? extension = _extensions.SingleOrDefault(extension => extension.CanHandle(gameSession.GameKey));
        LiveGameContent? content = null;
        if (extension != null)
            content = await extension.GetContentAsync(gameSession);

        LiveGameDisplay display = new(new(gameSession.Id, current.DisplayId, gameSession.ModifiedAt, gameSession.Timing, content?.Revision),
            gameSession.GameKey, gameSession.GameName, gameSession.BadgeText, gameSession.GroupName, _navigationSettingsStore.Get().Theme,
            paused ? null : now - duration, paused ? duration : null, GameSessionDurationText.Format(duration),
            paused ? LiveGameAction.Resume : LiveGameAction.Pause,
            content);

        if (matches)
            await _adapter.UpdateAsync(display);
        else
            await _adapter.StartAsync(display);
        if (!current.Started)
            _preferences.Selection = current with { Started = true };
    }
}
