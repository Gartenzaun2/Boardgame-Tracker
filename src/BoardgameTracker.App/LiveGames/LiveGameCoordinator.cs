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
public sealed class LiveGameCoordinator(LiveGamePreferences preferences, ILiveGameAdapter adapter,
    RunningSessionQuery query, RunningGameSessionUseCase running, DatabaseInitializer initializer,
    IAppNavigationSettingsStore navigation, IEnumerable<ILiveGameExtension> extensions,
    ILogger<LiveGameCoordinator> logger) {
    private readonly SemaphoreSlim _gate = new(1);

    public event Action<Guid>? TimingChanged;
    public event Action? DisplayChanged;
    public bool Supported => adapter is not UnavailableLiveGameAdapter;
    public bool Available { get; private set; }

    public Task SelectAsync(Guid id)
        => ExecuteAsync(async () => {
            if (await query.GetAsync(id) is not null)
                Select(id);
        });

    private void Select(Guid id) {
        if (preferences.Selection?.SessionId != id)
            preferences.Selection = new(id, Guid.NewGuid(), false);
    }

    public Task SetGlobalAsync(bool enabled)
        => ExecuteAsync(() => {
            preferences.SetGlobal(enabled);
            return Task.CompletedTask;
        });

    public Task SetGameAsync(string key, bool enabled)
        => ExecuteAsync(() => {
            if (preferences.Global)
                preferences.SetGame(key, enabled);
            return Task.CompletedTask;
        });

    public Task SetSessionAsync(Guid id, bool enabled)
        => ExecuteAsync(async () => {
            if (await query.GetAsync(id) is not { } session || !preferences.Get(session.GameKey, id).CanEditSession)
                return;
            preferences.SetSession(id, enabled);
            if (enabled)
                Select(id);
        });

    public Task EndedAsync(Guid id)
        => ExecuteAsync(() => {
            Forget(id);
            return Task.CompletedTask;
        });

    private void Forget(Guid id) {
        preferences.SetSession(id, true);
        if (preferences.Selection?.SessionId == id)
            preferences.Selection = null;
    }

    public Task RemovedAsync(Guid displayId)
        => ExecuteAsync(() => {
            if (preferences.Selection is { Started: true } current && current.DisplayId == displayId)
                Dismiss(current);
            return Task.CompletedTask;
        });

    private void Dismiss(LiveSelection current) {
        preferences.SetSession(current.SessionId, false);
        preferences.Selection = null;
    }

    internal async Task<GameSessionTiming?> ReadTimingAsync(Guid id)
        => (await query.GetAsync(id))?.Timing;

    public Task RefreshAsync()
        => ExecuteAsync();

    public Task RestoreAsync()
        => ExecuteAsync(async () => {
            // A process may have died after scoring committed but before preference cleanup.
            foreach (Guid id in preferences.Disabled) {
                if (await query.GetAsync(id) is null)
                    Forget(id);
            }
        });

    public async Task<bool> HandleAsync(LiveGameReference reference, LiveGameAction action) {
        bool changed = false;
        if (action is not (LiveGameAction.Pause or LiveGameAction.Resume or LiveGameAction.Advance)
            || reference.SessionId == Guid.Empty || reference.DisplayId == Guid.Empty)
            return false;
        await ExecuteAsync(async () => {
            await initializer.InitializeAsync();
            if (preferences.Selection != new LiveSelection(reference.SessionId, reference.DisplayId, true))
                return;
            LiveGameStatus status = await adapter.InspectAsync();
            if (!status.Available || status.DisplayId != reference.DisplayId || status.SessionId != reference.SessionId
                || await query.GetAsync(reference.SessionId) is not { } session
                || !preferences.Get(session.GameKey, session.Id).Enabled)
                return;

            if (action == LiveGameAction.Advance) {
                ILiveGameExtension? extension = extensions.FirstOrDefault(item => item.CanHandle(session.GameKey));
                changed = extension != null && reference.Revision.HasValue && await extension.AdvanceAsync(reference);
            } else {
                PauseResult result = await running.TrySetPausedAsync(session.Id, action == LiveGameAction.Pause,
                    reference.Timing, reference.ModifiedAt);
                changed = result.Changed;
            }
            if (changed)
                TimingChanged?.Invoke(session.Id);
        });
        return changed;
    }

    // Optional presentation failures must never turn a committed app action into a failed one.
    private async Task ExecuteAsync(Func<Task>? change = null) {
        await _gate.WaitAsync();
        try {
            if (change is not null)
                await change();
            await PublishAsync();
        } catch (Exception exception) {
            logger.LogWarning(exception, "Could not synchronize the live game display.");
        } finally {
            _gate.Release();
            try {
                DisplayChanged?.Invoke();
            } catch (Exception exception) {
                logger.LogWarning(exception, "Could not refresh the live game switch.");
            }
        }
    }

    private async Task PublishAsync() {
        LiveSelection? selection = preferences.Selection;
        RunningSession? session = null;
        if (selection is { } selected)
            session = await query.GetAsync(selected.SessionId);
        if (selection is { } previous && session is null)
            Forget(previous.SessionId);

        bool enabled = session is not null && preferences.Get(session.GameKey, session.Id).Enabled;
        // Even an unconfirmed start may already have created a native display.
        if (!enabled && session is not null && selection is { } active)
            preferences.Selection = new(active.SessionId, Guid.NewGuid(), false);

        LiveGameStatus status = await adapter.InspectAsync();
        Available = status.Available;
        if (!enabled || selection is not { } current || session is null || !status.Available) {
            if (enabled && selection is { } unavailable)
                preferences.Selection = new(unavailable.SessionId, Guid.NewGuid(), false);
            if (status.DisplayId.HasValue)
                await adapter.EndAsync();
            return;
        }

        bool matches = status.DisplayId == current.DisplayId && status.SessionId == session.Id;
        if (current.Started && !matches) {
            Dismiss(current);
            if (status.DisplayId.HasValue)
                await adapter.EndAsync();
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        TimeSpan duration = session.Timing.GetNetDuration(now);
        bool paused = session.Timing.IsPaused;
        ILiveGameExtension? extension = extensions.FirstOrDefault(item => item.CanHandle(session.GameKey));
        IReadOnlyList<LiveGameItem> items = [];
        if (extension != null)
            items = await extension.GetItemsAsync(session);

        LiveGameDisplay display = new(new(session.Id, current.DisplayId, session.ModifiedAt, session.Timing,
                items.FirstOrDefault(item => item.Visible && item.Revision.HasValue)?.Revision),
            session.GameKey, session.GameName, session.BadgeText, session.GroupName, navigation.Get().Theme,
            paused ? null : now - duration, paused ? duration : null, GameSessionDurationText.Format(duration),
            paused ? LiveGameAction.Resume : LiveGameAction.Pause,
            items);

        if (matches)
            await adapter.UpdateAsync(display);
        else
            await adapter.StartAsync(display);
        if (!current.Started)
            preferences.Selection = current with { Started = true };
    }
}
