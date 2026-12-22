using System.Collections.ObjectModel;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Running;

public partial class ManualRunningViewModel : ObservableObject {
    private readonly ManualRunningGameSessionQuery _query;
    private readonly ManualRunningGameSessionUseCase _useCase;
    private readonly RunningGameSessionUseCase _runningLifecycle;
    private readonly ILogger<ManualRunningViewModel> _logger;

    public ManualRunningViewModel(ManualRunningGameSessionQuery query, ManualRunningGameSessionUseCase useCase,
        RunningGameSessionUseCase runningLifecycle, ILogger<ManualRunningViewModel> logger) {
        _query = query;
        _useCase = useCase;
        _runningLifecycle = runningLifecycle;
        _logger = logger;
    }

    private ManualRunningData? _data;
    public Guid SessionId => _data?.SessionId ?? Guid.Empty;
    public ObservableCollection<ManualParticipantViewModel> Players { get; } = [];
    [ObservableProperty]
    public partial string GameName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string BadgeText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string DurationText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract))]
    [NotifyPropertyChangedFor(nameof(CanEnd))]
    public partial bool IsBusy { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract))]
    [NotifyPropertyChangedFor(nameof(CanEnd))]
    public partial bool IsConfirming { get; set; }
    public bool CanInteract => !IsBusy && !IsConfirming;
    public bool CanEnd => CanInteract && _data is not null;
    public bool ShowEnd => _data is not null;
    public bool ShowPause => _data?.Status == GameSessionStatus.Running;
    public bool IsPaused => _data?.Timing.IsPaused == true;
    public string EndText => IsScoring ? AppResources.ResumeScoring : AppResources.EndGame;
    public bool IsScoring => _data?.Status == GameSessionStatus.Scoring;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public async Task LoadAsync(Guid id, CancellationToken cancellationToken = default) {
        if (IsBusy)
            return;
        IsBusy = true;
        ErrorMessage = null;
        try { Apply(await _query.GetAsync(id, cancellationToken) ?? throw new InvalidOperationException("Manual session not found.")); }
        catch (Exception exception) {
            _logger.LogError(exception, "Could not load manual session.");
            ErrorMessage = AppResources.ManualSessionLoadFailed;
        }
        finally {
            IsBusy = false;
        }
    }
    private void Apply(ManualRunningData data) {
        if (data.Status is not (GameSessionStatus.Running or GameSessionStatus.Scoring))
            throw new InvalidOperationException("The session is not open.");
        _data = data;
        GameName = data.GameName;
        BadgeText = data.BadgeText;
        GroupName = data.GroupName;
        Players.Clear();
        foreach (ManualRunningPlayer player in data.Players)
            Players.Add(new(player.PlayerId, player.Name) { Position = player.Order, Color = player.Color });
        OnPropertyChanged(nameof(ShowEnd));
        OnPropertyChanged(nameof(ShowPause));
        OnPropertyChanged(nameof(IsPaused));
        OnPropertyChanged(nameof(IsScoring));
        OnPropertyChanged(nameof(EndText));
        OnPropertyChanged(nameof(CanEnd));
        RefreshDuration(DateTimeOffset.UtcNow);
    }
    public void RefreshDuration(DateTimeOffset now) {
        if (_data is null)
            return;
        DurationText = GameSessionDurationText.Format(_data.Timing.GetNetDuration(now));
    }
    [RelayCommand]
    private async Task TogglePauseAsync() {
        if (!CanInteract || _data is not { Status: GameSessionStatus.Running } data)
            return;

        IsBusy = true;
        ErrorMessage = null;
        try {
            GameSessionTiming timing = await _runningLifecycle.SetPausedAsync(data.SessionId, !IsPaused, DateTimeOffset.UtcNow);
            _data = data with { Timing = timing };
            OnPropertyChanged(nameof(IsPaused));
            RefreshDuration(DateTimeOffset.UtcNow);
        }
        catch (Exception exception) {
            _logger.LogError(exception, "Could not change the pause state of manual GameSession {GameSessionId}.", SessionId);
            ErrorMessage = AppResources.ChangePauseFailed;
        }
        finally {
            IsBusy = false;
        }
    }
    /// <returns>True when scoring is already active or was started and reloaded; false when blocked or the transition fails.</returns>
    public async Task<bool> BeginScoringAsync(CancellationToken cancellationToken = default) {
        if (!CanEnd || _data is null)
            return false;
        if (IsScoring)
            return true;
        IsBusy = true;
        ErrorMessage = null;
        try {
            await _useCase.BeginScoringAsync(SessionId, DateTimeOffset.UtcNow, cancellationToken);
            Apply(await _query.GetAsync(SessionId, cancellationToken) ?? throw new InvalidOperationException("Manual session not found."));
            return true;
        }
        catch (Exception exception) {
            _logger.LogError(exception, "Could not end manual session.");
            ErrorMessage = AppResources.EndGameFailed;
            return false;
        }
        finally {
            IsBusy = false;
        }
    }
    /// <returns>True after the confirmed session is discarded; false when cancelled, blocked, unavailable, or persistence fails.</returns>
    public async Task<bool> DiscardAsync(bool confirmed, CancellationToken cancellationToken = default) {
        if (!confirmed || !CanInteract || _data is null)
            return false;
        IsBusy = true;
        ErrorMessage = null;
        try {
            await _useCase.DiscardAsync(SessionId, cancellationToken);
            _data = null;
            Players.Clear();
            OnPropertyChanged(nameof(ShowEnd));
            OnPropertyChanged(nameof(ShowPause));
            OnPropertyChanged(nameof(IsPaused));
            OnPropertyChanged(nameof(CanEnd));
            return true;
        }
        catch (Exception exception) {
            _logger.LogError(exception, "Could not discard manual session.");
            ErrorMessage = AppResources.DiscardGameFailed;
            return false;
        }
        finally {
            IsBusy = false;
        }
    }
}
