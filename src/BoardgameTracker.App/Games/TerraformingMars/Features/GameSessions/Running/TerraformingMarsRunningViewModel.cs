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
    private readonly TerraformingMarsSessionQuery _runningGameSessionQuery;
    private readonly TerraformingMarsRunningGameSessionUseCase _progressUseCase;
    private readonly RunningGameSessionUseCase _runningGameSessionUseCase;
    private readonly ILogger<TerraformingMarsRunningViewModel> _logger;

    internal LiveGameCoordinator? LiveGames { get; }
    private Guid? _pendingRefresh;

    public TerraformingMarsRunningViewModel(TerraformingMarsContent content, TerraformingMarsSessionQuery runningGameSessionQuery, TerraformingMarsRunningGameSessionUseCase progressUseCase,
        RunningGameSessionUseCase runningGameSessionUseCase, ILogger<TerraformingMarsRunningViewModel> logger,
        LiveGameCoordinator? liveGames = null) {
        _content = content;
        LiveGames = liveGames;
        _runningGameSessionQuery = runningGameSessionQuery;
        _progressUseCase = progressUseCase;
        _runningGameSessionUseCase = runningGameSessionUseCase;
        _logger = logger;
    }

    private TerraformingMarsGameSession? _data;
    internal string? GameKey => _data?.Session.Game.Key;
    public Guid SessionId => _data?.GameSessionId ?? Guid.Empty;
    public ObservableCollection<TerraformingMarsParticipantViewModel> Players { get; } = [];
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
    public bool CanEnd => CanInteract && _data is not null;
    public bool ShowEnd => _data is not null;
    public string EndText => IsScoring ? AppResources.ResumeScoring : AppResources.EndGame;
    public bool IsScoring => Timing?.EndedAt is not null;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    // Timing operations share the action lock but never cover the page.
    private bool _timingOnly;
    public bool ShowBusyOverlay => IsBusy && !_timingOnly;

    internal async Task RefreshTimingAsync(Guid id) {
        if (LiveGames is null)
            return;
        if (IsBusy) {
            _pendingRefresh = id;
            return;
        }
        if (id != SessionId || Timing is not { EndedAt: null })
            return;

        _timingOnly = true;
        IsBusy = true;
        _pendingRefresh = id;
        await FinishAsync();
    }

    private async Task FinishAsync() {
        try {
            // Coalesce notifications arriving during a write or an older read.
            while (_pendingRefresh is Guid id) {
                _pendingRefresh = null;
                if (id != SessionId)
                    continue;

                TerraformingMarsGameSession? latest = await _runningGameSessionQuery.GetAsync(id);
                if (_pendingRefresh is null && latest != null)
                    Apply(latest);
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not synchronize session timing.");
            ErrorMessage = AppResources.ChangePauseFailed;
        } finally {
            IsBusy = false;
            _timingOnly = false;
        }
    }

    public async Task LoadAsync(Guid id, CancellationToken cancellationToken = default) {
        if (IsBusy)
            return;
        IsBusy = true;
        ErrorMessage = null;
        try {
            Apply(await _runningGameSessionQuery.GetAsync(id, cancellationToken) ?? throw new InvalidOperationException("Terraforming Mars session not found."));
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load Terraforming Mars session.");
            ErrorMessage = AppResources.MarsLoadFailed;
        } finally {
            await FinishAsync();
        }
    }

    private void Apply(TerraformingMarsGameSession data) {
        if (data.Session.Status is not (GameSessionStatus.Running or GameSessionStatus.Scoring))
            throw new InvalidOperationException("The session is not open.");
        bool loadRoster = SessionId != data.GameSessionId;
        _data = data;
        SetProperty(ref _timing, data.Session.GetTiming(), nameof(Timing));
        GameName = data.Session.Game.Name;
        BadgeText = data.Session.Game.BadgeText;
        GroupName = data.Session.Group.Name;
        if (loadRoster) {
            Players.Clear();
            foreach (GameSessionPlayer player in data.Session.Players.OrderBy(player => player.Order)) {
                TerraformingMarsMaterial? corporation = player.TerraformingMars!.Corporation;
                Players.Add(new(player.PlayerId, player.Player.Name) {
                    Position = player.Order,
                    Color = player.ColorSnapshot?.Color,
                    Corporation = corporation == null ? null : new(corporation.Id, _content.Name(corporation))
                });
            }
        }
        Plan = data.Plan == null ? string.Empty : _content.Name(data.Plan);
        ShowGenerations = data.CaptureGenerations == true && !IsScoring;
        if (ShowGenerations) {
            Generation = $"G{data.Generations.Count + 1}";
            IReadOnlyList<string> route = data.GetRoute(Players.Select(player => player.Name).ToArray());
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
    public partial bool ShowGenerations { get; private set; }

    [ObservableProperty]
    public partial string Generation { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial StartingOrder Route { get; private set; } = new([]);

    [ObservableProperty]
    public partial string Duration { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool CanAdvance { get; private set; }

    [ObservableProperty]
    public partial bool CanCorrect { get; private set; }

    public void RefreshClock() {
        if (!ShowGenerations || _data == null || Timing is not { } timing)
            return;
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Duration = GameSessionDurationText.Format(_data.CurrentDuration(timing, now));
        CanAdvance = !(_data.LockedUntil > now);
        CanCorrect = _data.Generations.Count > 0;
    }

    [RelayCommand]
    private Task AdvanceAsync() => ChangeGenerationAsync(false);

    [RelayCommand]
    private Task CorrectAsync() => ChangeGenerationAsync(true);

    private async Task ChangeGenerationAsync(bool correct) {
        if (!CanInteract || !ShowGenerations || _data == null || !(correct ? CanCorrect : CanAdvance))
            return;
        _timingOnly = true;
        IsBusy = true;
        ErrorMessage = null;
        try {
            if (correct)
                await _progressUseCase.CorrectAsync(SessionId, _data.Revision, _data.Session.ModifiedAt);
            else
                await _progressUseCase.AdvanceAsync(SessionId, _data.Revision, _data.Session.ModifiedAt);
            if (LiveGames != null)
                await LiveGames.RefreshAsync();
        } catch (Exception exception) {
            _logger.LogError(exception, "Generation change failed.");
            ErrorMessage = AppResources.MarsChangeFailed;
        } finally {
            _pendingRefresh = SessionId;
            await FinishAsync();
        }
    }

    [RelayCommand]
    private async Task TogglePauseAsync() {
        if (!CanInteract || Timing is not { EndedAt: null } current)
            return;

        _timingOnly = true;
        IsBusy = true;
        ErrorMessage = null;
        try {
            PauseResult result = await _runningGameSessionUseCase.TrySetPausedAsync(SessionId, !current.IsPaused, current, _data!.Session.ModifiedAt);
            _pendingRefresh = SessionId;
            SetProperty(ref _timing, result.Timing, nameof(Timing));
            if (LiveGames is not null && result.Changed) {
                if (result.Timing.IsPaused)
                    await LiveGames.RefreshAsync();
                else
                    await LiveGames.SelectAsync(SessionId);
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not change the pause state of Terraforming Mars session {GameSessionId}.", SessionId);
            ErrorMessage = AppResources.ChangePauseFailed;
        } finally {
            await FinishAsync();
        }
    }

    /// <returns>True when scoring is already active or has started; false when blocked or the transition fails.</returns>
    public async Task<bool> BeginScoringAsync(CancellationToken cancellationToken = default) {
        if (!CanEnd || _data is not { } data)
            return false;
        if (IsScoring)
            return true;
        IsBusy = true;
        ErrorMessage = null;
        try {
            GameSessionTiming timing = await _progressUseCase.BeginScoringAsync(SessionId, data.Revision, data.Session.ModifiedAt, cancellationToken);
            ShowGenerations = false;
            _pendingRefresh = SessionId;
            if (LiveGames is not null)
                await LiveGames.EndedAsync(SessionId);
            SetProperty(ref _timing, timing, nameof(Timing));
            OnPropertyChanged(nameof(IsScoring));
            OnPropertyChanged(nameof(EndText));
            return true;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not end Terraforming Mars session.");
            ErrorMessage = AppResources.EndGameFailed;
            _pendingRefresh = SessionId;
            return false;
        } finally {
            await FinishAsync();
        }
    }

    /// <returns>True after the confirmed session is discarded; false when cancelled, blocked, unavailable, or persistence fails.</returns>
    public async Task<bool> DiscardAsync(bool confirmed, CancellationToken cancellationToken = default) {
        if (!confirmed || !CanInteract || _data is null)
            return false;
        IsBusy = true;
        ErrorMessage = null;
        try {
            await _progressUseCase.DiscardAsync(SessionId, _data.Revision, _data.Session.ModifiedAt, cancellationToken);
            if (LiveGames is not null)
                await LiveGames.EndedAsync(SessionId);
            _data = null;
            SetProperty(ref _timing, null, nameof(Timing));
            Players.Clear();
            OnPropertyChanged(nameof(ShowEnd));
            OnPropertyChanged(nameof(IsScoring));
            OnPropertyChanged(nameof(EndText));
            return true;
        } catch (Exception exception) {
            _pendingRefresh = SessionId;
            _logger.LogError(exception, "Could not discard Terraforming Mars session.");
            ErrorMessage = AppResources.DiscardGameFailed;
            return false;
        } finally {
            await FinishAsync();
        }
    }
}
