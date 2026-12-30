using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;
using System.Collections.ObjectModel;
using BoardgameTracker.App.LiveGames;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Games.TerraformingMars.GameSessions;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Running;

/// <summary>Keeps the running clock and live display synchronized while preserving the original roster.</summary>
public partial class TerraformingMarsRunningViewModel : ObservableObject {
    private readonly TerraformingMarsContent _content;
    private readonly TerraformingMarsSessionQuery _sessionQuery;
    private readonly TerraformingMarsRunningGameSessionUseCase _progressUseCase;
    private readonly RunningGameSessionUseCase _runningGameSessionUseCase;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<TerraformingMarsRunningViewModel> _logger;

    public TerraformingMarsRunningViewModel(TerraformingMarsContent content, TerraformingMarsSessionQuery sessionQuery, TerraformingMarsRunningGameSessionUseCase progressUseCase, RunningGameSessionUseCase runningGameSessionUseCase, TimeProvider timeProvider, ILogger<TerraformingMarsRunningViewModel> logger, LiveGameCoordinator? liveGames = null) {
        _content = content;
        LiveGames = liveGames;
        _sessionQuery = sessionQuery;
        _progressUseCase = progressUseCase;
        _runningGameSessionUseCase = runningGameSessionUseCase;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    internal LiveGameCoordinator? LiveGames { get; }

    /// <summary>Coalesces live updates received while a session write or reload is in progress.</summary>
    private Guid? _pendingRefresh;

    private TerraformingMarsGameSession? _tfmSession;
    internal string? GameKey => _tfmSession?.GameSession.Game.Key;
    public Guid GameSessionId => _tfmSession?.GameSessionId ?? Guid.Empty;
    public ObservableCollection<TerraformingMarsRunningPlayerViewModel> Players { get; } = [];

    [ObservableProperty]
    public partial string GameName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string BadgeText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial GameSessionTiming? Timing { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanEnd), nameof(ShowBusyOverlay))]
    [NotifyCanExecuteChangedFor(nameof(AdvanceCommand), nameof(CorrectCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanEnd))]
    [NotifyCanExecuteChangedFor(nameof(AdvanceCommand), nameof(CorrectCommand))]
    public partial bool IsConfirming { get; set; }
    public bool CanInteract => !IsBusy && !IsConfirming;
    public bool CanEnd => CanInteract && _tfmSession != null;
    public bool ShowEnd => _tfmSession != null;
    public string EndText => IsScoring ? AppResources.ResumeScoring : AppResources.EndGame;
    public bool IsScoring => Timing?.EndedAt != null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    /// <summary>Timing operations share the action lock but never cover the page.</summary>
    private bool _timingOnly;
    public bool ShowBusyOverlay => IsBusy && !_timingOnly;

    internal async Task RefreshTimingAsync(Guid gameSessionId) {
        if (LiveGames == null)
            return;
        if (IsBusy) {
            _pendingRefresh = gameSessionId;
            return;
        }
        if (gameSessionId != GameSessionId || Timing is not { EndedAt: null })
            return;

        _timingOnly = true;
        IsBusy = true;
        _pendingRefresh = gameSessionId;
        await ApplyPendingRefreshAndUnlockAsync();
    }

    /// <summary>Processes the latest live notification before unlocking the running page.</summary>
    /// <remarks>
    /// Clear the pending ID before awaiting the read. A notification during that read fills the slot
    /// again, so the loop skips the older result and queries again. A notification for a different
    /// session is dropped when its ID no longer matches the page.
    /// </remarks>
    private async Task ApplyPendingRefreshAndUnlockAsync() {
        try {
            while (_pendingRefresh is Guid gameSessionId) {
                _pendingRefresh = null;
                if (gameSessionId != GameSessionId)
                    continue;

                TerraformingMarsGameSession? latest = await _sessionQuery.GetAsync(gameSessionId);
                if (_pendingRefresh == null && latest != null)
                    ApplySession(latest);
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
            TerraformingMarsGameSession tfmSession = await _sessionQuery.GetAsync(gameSessionId, cancellationToken) ?? throw new InvalidOperationException("Terraforming Mars session not found.");
            ApplySession(tfmSession);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load Terraforming Mars session.");
            ErrorMessage = AppResources.MarsLoadFailed;
        } finally {
            await ApplyPendingRefreshAndUnlockAsync();
        }
    }

    private void ApplySession(TerraformingMarsGameSession tfmSession) {
        if (!GameSessionStatusSets.Open.Contains(tfmSession.GameSession.Status))
            throw new InvalidOperationException("The session is not open.");
        bool loadRoster = GameSessionId != tfmSession.GameSessionId;
        _tfmSession = tfmSession;
        Timing = tfmSession.GameSession.GetTiming();
        GameName = tfmSession.GameSession.Game.Name;
        BadgeText = tfmSession.GameSession.Game.BadgeText;
        GroupName = tfmSession.GameSession.Group.Name;

        if (loadRoster) {
            // Session loading includes the module participant and any recorded corporation.
            Players.Clear();
            foreach (TerraformingMarsGameSessionPlayer tfmSessionPlayer in tfmSession.Players.OrderBy(tfmSessionPlayer => tfmSessionPlayer.SessionPlayer.Order)) {
                TerraformingMarsCorporation? corporation = tfmSessionPlayer.Corporation;
                Players.Add(new(tfmSessionPlayer.SessionPlayer) {
                    Corporation = corporation == null ? null : new(corporation.Id, _content.Name(corporation))
                });
            }
        }
        Plan = tfmSession.Plan == null ? string.Empty : _content.Name(tfmSession.Plan);
        ShowGenerations = tfmSession.CaptureGenerations == true && !IsScoring;
        if (ShowGenerations) {
            Generation = $"G{tfmSession.Generations.Count + 1}";
            IReadOnlyList<string> route = tfmSession.GetRoute(Players.Select(player => player.Name).ToArray());
            Route = new(route, route.Count == 1 ? AppResources.MarsStart : AppResources.MarsDraft);
        }
        RefreshClock();
        OnPropertyChanged(nameof(ShowEnd));
        OnPropertyChanged(nameof(IsScoring));
        OnPropertyChanged(nameof(EndText));
    }

    [ObservableProperty]
    public partial string Plan { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AdvanceCommand), nameof(CorrectCommand))]
    public partial bool ShowGenerations { get; private set; }

    [ObservableProperty]
    public partial string Generation { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial StartingOrder Route { get; private set; } = new([]);

    [ObservableProperty]
    public partial string Duration { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AdvanceText))]
    [NotifyCanExecuteChangedFor(nameof(AdvanceCommand))]
    public partial int RemainingSeconds { get; private set; }

    public string AdvanceText => RemainingSeconds > 0 ? string.Format(AppResources.MarsAdvanceCountdown, RemainingSeconds) : AppResources.MarsAdvance;
    private bool CanAdvance => CanInteract && ShowGenerations && RemainingSeconds == 0;
    private bool CanCorrect => CanInteract && ShowGenerations && _tfmSession?.Generations.Count > 0;

    /// <summary>Project the persisted wall-clock deadline, including during pauses and after a reload.</summary>
    public void RefreshClock() {
        if (!ShowGenerations || _tfmSession == null || Timing is not { } timing)
            return;

        DateTimeOffset currentTime = _timeProvider.GetUtcNow();
        Duration = GameSessionDurationText.Format(_tfmSession.CurrentDuration(timing, currentTime));
        RemainingSeconds = _tfmSession.LockedUntil is DateTimeOffset deadline && deadline > currentTime
            ? (int)Math.Ceiling((deadline - currentTime).TotalSeconds) : 0;
    }

    [RelayCommand(CanExecute = nameof(CanAdvance))]
    private async Task AdvanceAsync() {
        if (!CanAdvance)
            return;

        await ChangeGenerationAsync(false);
    }

    [RelayCommand(CanExecute = nameof(CanCorrect))]
    private async Task CorrectAsync() {
        if (!CanCorrect)
            return;

        await ChangeGenerationAsync(true);
    }

    private async Task ChangeGenerationAsync(bool correct) {
        if (_tfmSession == null)
            return;
        _timingOnly = true;
        IsBusy = true;
        ErrorMessage = null;
        try {
            if (correct)
                await _progressUseCase.CorrectAsync(GameSessionId, _tfmSession.Revision, _tfmSession.GameSession.ModifiedAt);
            else
                await _progressUseCase.AdvanceAsync(GameSessionId, _tfmSession.Revision, _tfmSession.GameSession.ModifiedAt);
            if (LiveGames != null)
                await LiveGames.RefreshAsync();
        } catch (Exception exception) {
            _logger.LogError(exception, "Generation change failed.");
            ErrorMessage = AppResources.MarsChangeFailed;
        } finally {
            _pendingRefresh = GameSessionId;
            await ApplyPendingRefreshAndUnlockAsync();
        }
    }

    [RelayCommand]
    private async Task TogglePauseAsync() {
        if (!CanInteract || _tfmSession == null || Timing is not { EndedAt: null } current)
            return;

        _timingOnly = true;
        IsBusy = true;
        ErrorMessage = null;
        try {
            PauseResult result = await _runningGameSessionUseCase.TrySetPausedAsync(GameSessionId, !current.IsPaused, current, _tfmSession.GameSession.ModifiedAt);
            _pendingRefresh = GameSessionId;
            Timing = result.Timing;
            if (LiveGames != null && result.Changed) {
                if (result.Timing.IsPaused)
                    await LiveGames.RefreshAsync();
                else
                    await LiveGames.SelectAsync(GameSessionId);
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not change the pause state of Terraforming Mars session {GameSessionId}.", GameSessionId);
            ErrorMessage = AppResources.ChangePauseFailed;
        } finally {
            await ApplyPendingRefreshAndUnlockAsync();
        }
    }

    /// <returns>True when scoring is already active or has started; false when blocked or the transition fails.</returns>
    public async Task<bool> BeginScoringAsync(CancellationToken cancellationToken = default) {
        if (!CanEnd || _tfmSession is not { } tfmSession)
            return false;

        if (IsScoring)
            return true;
        IsBusy = true;
        ErrorMessage = null;
        try {
            GameSessionTiming timing = await _progressUseCase.BeginScoringAsync(GameSessionId, tfmSession.Revision, tfmSession.GameSession.ModifiedAt, cancellationToken);
            ShowGenerations = false;
            _pendingRefresh = GameSessionId;
            if (LiveGames != null)
                await LiveGames.EndedAsync(GameSessionId);
            Timing = timing;
            OnPropertyChanged(nameof(IsScoring));
            OnPropertyChanged(nameof(EndText));
            return true;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not end Terraforming Mars session.");
            ErrorMessage = AppResources.EndGameFailed;
            _pendingRefresh = GameSessionId;
            return false;
        } finally {
            await ApplyPendingRefreshAndUnlockAsync();
        }
    }

    /// <returns>True after the confirmed session is discarded; false when cancelled, blocked, unavailable, or persistence fails.</returns>
    public async Task<bool> DiscardAsync(bool confirmed, CancellationToken cancellationToken = default) {
        if (!confirmed || !CanInteract || _tfmSession == null)
            return false;
        IsBusy = true;
        ErrorMessage = null;
        try {
            await _progressUseCase.DiscardRunningAsync(GameSessionId, _tfmSession.Revision, _tfmSession.GameSession.ModifiedAt, cancellationToken);
            if (LiveGames != null)
                await LiveGames.EndedAsync(GameSessionId);
            _tfmSession = null;
            Timing = null;
            Players.Clear();
            OnPropertyChanged(nameof(ShowEnd));
            OnPropertyChanged(nameof(IsScoring));
            OnPropertyChanged(nameof(EndText));
            return true;
        } catch (Exception exception) {
            _pendingRefresh = GameSessionId;
            _logger.LogError(exception, "Could not discard Terraforming Mars session.");
            ErrorMessage = AppResources.DiscardGameFailed;
            return false;
        } finally {
            await ApplyPendingRefreshAndUnlockAsync();
        }
    }
}

public sealed class TerraformingMarsRunningPlayerViewModel(GameSessionPlayer sessionPlayer) : GameSessionPlayerViewModel(sessionPlayer) {
    public TerraformingMarsCorporationChoice? Corporation { get; init; }
    public bool HasCorporation => Corporation != null;
}
