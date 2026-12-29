using BoardgameTracker.Core.Games.ManualGames;
using System.Collections.ObjectModel;
using BoardgameTracker.App.LiveGames;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Running;

/// <summary>Keeps the running clock and live display synchronized while preserving the original roster.</summary>
public partial class ManualRunningViewModel : ObservableObject {
    private readonly ManualSessionQuery _runningGameSessionQuery;
    private readonly ManualRunningGameSessionUseCase _manualRunningGameSessionUseCase;
    private readonly RunningGameSessionUseCase _runningGameSessionUseCase;
    private readonly ILogger<ManualRunningViewModel> _logger;

    public ManualRunningViewModel(ManualSessionQuery runningGameSessionQuery, ManualRunningGameSessionUseCase manualRunningGameSessionUseCase,
        RunningGameSessionUseCase runningGameSessionUseCase, ILogger<ManualRunningViewModel> logger,
        LiveGameCoordinator? liveGames = null) {
        LiveGames = liveGames;
        _runningGameSessionQuery = runningGameSessionQuery;
        _manualRunningGameSessionUseCase = manualRunningGameSessionUseCase;
        _runningGameSessionUseCase = runningGameSessionUseCase;
        _logger = logger;
    }

    internal LiveGameCoordinator? LiveGames { get; }

    /// <summary>Identifies the latest timing notification awaiting a read. Null means no further refresh is pending.</summary>
    private Guid? _pendingRefresh;

    private ManualGameSession? _data;
    internal string? GameKey => _data?.Session.Game.Key;
    public Guid SessionId => _data?.GameSessionId ?? Guid.Empty;
    public ObservableCollection<ManualParticipantViewModel> Players { get; } = [];

    [ObservableProperty]
    public partial string GameName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string BadgeText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    private GameSessionTiming? _timing;
    public GameSessionTiming? Timing => _timing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanEnd), nameof(ShowBusyOverlay))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanEnd))]
    public partial bool IsConfirming { get; set; }
    public bool CanInteract => !IsBusy && !IsConfirming;
    public bool CanEnd => CanInteract && _data != null;
    public bool ShowEnd => _data != null;
    public string EndText => IsScoring ? AppResources.ResumeScoring : AppResources.EndGame;
    public bool IsScoring => Timing?.EndedAt != null;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    /// <summary>Blocks competing actions without covering the running clock during a timing update.</summary>
    private bool _timingOnly;
    public bool ShowBusyOverlay => IsBusy && !_timingOnly;

    internal async Task RefreshTimingAsync(Guid gameSessionId) {
        if (LiveGames == null)
            return;
        if (IsBusy) {
            _pendingRefresh = gameSessionId;
            return;
        }
        if (gameSessionId != SessionId || Timing is not { EndedAt: null })
            return;

        _timingOnly = true;
        IsBusy = true;
        _pendingRefresh = gameSessionId;
        await ApplyPendingRefreshAndUnlockAsync();
    }

    /// <summary>Updates the separate timing snapshot before releasing the action lock.</summary>
    /// <remarks>
    /// A pause notification during a write sets the pending ID. Each read consumes that ID first,
    /// so a new notification during the read prevents publication of the older time and requests
    /// another pass. A session that has moved to scoring no longer needs a running clock.
    /// </remarks>
    private async Task ApplyPendingRefreshAndUnlockAsync() {
        try {
            while (_pendingRefresh is Guid gameSessionId) {
                _pendingRefresh = null;
                if (gameSessionId != SessionId || Timing is not { EndedAt: null } || LiveGames == null)
                    continue;

                GameSessionTiming? latest = await LiveGames.ReadTimingAsync(gameSessionId);
                if (_pendingRefresh == null && latest is { } timing && _data != null)
                    SetProperty(ref _timing, timing, nameof(Timing));
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not synchronize session timing.");
            ErrorMessage = AppResources.ChangePauseFailed;
        } finally {
            IsBusy = false;
            _timingOnly = false;
        }
    }

    public async Task LoadAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        if (IsBusy)
            return;
        IsBusy = true;
        ErrorMessage = null;
        try {
            ManualGameSession data = await _runningGameSessionQuery.GetAsync(gameSessionId, cancellationToken) ?? throw new InvalidOperationException("Manual session not found.");
            ApplySession(data);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load manual session.");
            ErrorMessage = AppResources.ManualSessionLoadFailed;
        } finally {
            await ApplyPendingRefreshAndUnlockAsync();
        }
    }

    private void ApplySession(ManualGameSession data) {
        if (data.Session.Status is not (GameSessionStatus.Running or GameSessionStatus.Scoring))
            throw new InvalidOperationException("The session is not open.");
        _data = data;
        SetProperty(ref _timing, data.Session.GetTiming(), nameof(Timing));
        GameName = data.Session.Game.Name;
        BadgeText = data.Session.Game.BadgeText;
        GroupName = data.Session.Group.Name;
        Players.Clear();
        foreach (GameSessionPlayer player in data.OrderedParticipants())
            Players.Add(new(player.PlayerId, player.Player.Name) { Position = player.Order, Color = player.ColorSnapshot?.Color });
        OnPropertyChanged(nameof(ShowEnd));
        OnPropertyChanged(nameof(IsScoring));
        OnPropertyChanged(nameof(EndText));
    }

    [RelayCommand]
    private async Task TogglePauseAsync() {
        if (!CanInteract)
            return;
        if (Timing is not { EndedAt: null } current)
            return;

        _timingOnly = true;
        IsBusy = true;
        ErrorMessage = null;
        try {
            PauseResult result = await _runningGameSessionUseCase.TrySetPausedAsync(SessionId, !current.IsPaused, current);
            SetProperty(ref _timing, result.Timing, nameof(Timing));
            if (LiveGames != null && result.Changed) {
                if (result.Timing.IsPaused)
                    await LiveGames.RefreshAsync();
                else
                    await LiveGames.SelectAsync(SessionId);
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not change the pause state of manual GameSession {GameSessionId}.", SessionId);
            ErrorMessage = AppResources.ChangePauseFailed;
        } finally {
            await ApplyPendingRefreshAndUnlockAsync();
        }
    }

    /// <returns>True when scoring is already active or has started; false when blocked or the transition fails.</returns>
    public async Task<bool> BeginScoringAsync(CancellationToken cancellationToken = default) {
        if (!CanEnd)
            return false;
        if (_data is not { } data)
            return false;
        if (IsScoring)
            return true;
        IsBusy = true;
        ErrorMessage = null;
        try {
            GameSessionTiming timing = await _manualRunningGameSessionUseCase.BeginScoringAsync(SessionId, DateTimeOffset.UtcNow, cancellationToken);
            if (LiveGames != null)
                await LiveGames.EndedAsync(SessionId);
            SetProperty(ref _timing, timing, nameof(Timing));
            OnPropertyChanged(nameof(IsScoring));
            OnPropertyChanged(nameof(EndText));
            return true;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not end manual session.");
            ErrorMessage = AppResources.EndGameFailed;
            return false;
        } finally {
            await ApplyPendingRefreshAndUnlockAsync();
        }
    }

    /// <returns>True after the confirmed session is discarded; false when cancelled, blocked, unavailable, or persistence fails.</returns>
    public async Task<bool> DiscardAsync(bool confirmed, CancellationToken cancellationToken = default) {
        if (!confirmed || !CanInteract || _data == null)
            return false;
        IsBusy = true;
        ErrorMessage = null;
        try {
            await _manualRunningGameSessionUseCase.DiscardAsync(SessionId, cancellationToken);
            if (LiveGames != null)
                await LiveGames.EndedAsync(SessionId);
            _data = null;
            SetProperty(ref _timing, null, nameof(Timing));
            Players.Clear();
            OnPropertyChanged(nameof(ShowEnd));
            OnPropertyChanged(nameof(IsScoring));
            OnPropertyChanged(nameof(EndText));
            return true;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not discard manual session.");
            ErrorMessage = AppResources.DiscardGameFailed;
            return false;
        } finally {
            await ApplyPendingRefreshAndUnlockAsync();
        }
    }
}
