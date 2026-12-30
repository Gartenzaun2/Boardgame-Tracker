using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.App.Presentation.PlayerColors;
using BoardgameTracker.App.Presentation.GameSessions;
using System.Collections.ObjectModel;
using BoardgameTracker.App.Diagnostics;
using BoardgameTracker.App.Games.ArkNova;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.App.LiveGames;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BoardgameTracker.Core.GameSessions;
using Microsoft.Extensions.Logging;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Running;

/// <summary>
/// Holds UI state for a persisted running Ark Nova GameSession and invokes lifecycle
/// actions such as ending or discarding the game session.
/// </summary>
public partial class ArkNovaRunningViewModel : ObservableObject {
    private readonly ArkNovaRunningGameSessionQuery _runningGameSessionQuery;
    private readonly RunningGameSessionUseCase _runningGameSessionUseCase;
    private readonly ILogger<ArkNovaRunningViewModel> _logger;

    public ArkNovaRunningViewModel(ArkNovaRunningGameSessionQuery runningGameSessionQuery, RunningGameSessionUseCase runningGameSessionUseCase, ILogger<ArkNovaRunningViewModel> logger,
        LiveGameCoordinator? liveGames = null) {
        LiveGames = liveGames;
        _runningGameSessionQuery = runningGameSessionQuery;
        _runningGameSessionUseCase = runningGameSessionUseCase;
        _logger = logger;
    }

    internal LiveGameCoordinator? LiveGames { get; }

    /// <summary>Stores the latest session ID reported while a load, write or timing refresh owns the busy flag.</summary>
    private Guid? _pendingRefresh;

    public ObservableCollection<ArkNovaRunningPlayerViewModel> Players { get; } = [];

    [ObservableProperty]
    public partial Guid GameSessionId { get; private set; }

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial GameSessionTiming? Timing { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowBusyOverlay))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    /// <summary>Keeps the board visible while a timing change blocks other actions.</summary>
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

    /// <summary>Drains live timing changes for the still-running game before enabling actions again.</summary>
    /// <example>
    /// If a resume notification arrives while the page is reading a pause, it refills the pending
    /// slot. The page skips the stale pause result and reads again without rebuilding player rows.
    /// </example>
    private async Task ApplyPendingRefreshAndUnlockAsync() {
        try {
            while (_pendingRefresh is Guid gameSessionId) {
                _pendingRefresh = null;
                if (gameSessionId != GameSessionId || Timing is not { EndedAt: null } || LiveGames == null)
                    continue;

                GameSessionTiming? latest = await LiveGames.ReadTimingAsync(gameSessionId);
                if (_pendingRefresh == null && latest is { } timing)
                    Timing = timing;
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

        try {
            IsBusy = true;
            ErrorMessage = null;

            ArkNovaRunningGameSessionData? data = await _runningGameSessionQuery.GetAsync(gameSessionId, cancellationToken);

            if (data == null) {
                ErrorMessage = AppResources.RunningGameSessionNotFound;
                return;
            }

            GameSessionId = data.Session.Id;
            GroupName = data.Session.Group.Name;
            Timing = data.Session.GetTiming();
            Players.Clear();

            foreach (ArkNovaGameSessionPlayer player in data.Players) {
                Players.Add(new ArkNovaRunningPlayerViewModel(
                    player.SessionPlayer.Player.Name,
                    player.SessionPlayer.Order,
                    player.SessionPlayer.Color!.Value,
                    player.SelectedZooPlanNumber, data.ZooPlanNamesByNumber[player.SelectedZooPlanNumber]));
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load running Ark Nova GameSession {GameSessionId}.", gameSessionId);
            ErrorMessage = UserErrorMessage.Create(
                AppResources.LoadRunningGameSessionFailed,
                exception);
        } finally {
            await ApplyPendingRefreshAndUnlockAsync();
        }
    }

    [RelayCommand]
    private async Task TogglePauseAsync() {
        if (IsBusy || Timing is not { EndedAt: null } timing)
            return;

        _timingOnly = true;
        IsBusy = true;
        ErrorMessage = null;
        try {
            PauseResult result = await _runningGameSessionUseCase.TrySetPausedAsync(GameSessionId, !timing.IsPaused, timing);
            Timing = result.Timing;
            if (LiveGames != null && result.Changed) {
                if (result.Timing.IsPaused)
                    await LiveGames.RefreshAsync();
                else
                    await LiveGames.SelectAsync(GameSessionId);
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not change the pause state of Ark Nova GameSession {GameSessionId}.", GameSessionId);
            ErrorMessage = UserErrorMessage.Create(AppResources.ChangePauseFailed, exception);
        } finally {
            await ApplyPendingRefreshAndUnlockAsync();
        }
    }

    /// <returns>True after scoring starts; false when busy, no session is loaded, or the transition fails.</returns>
    public async Task<bool> BeginScoringAsync(CancellationToken cancellationToken = default) {
        if (IsBusy || GameSessionId == Guid.Empty)
            return false;

        try {
            IsBusy = true;
            ErrorMessage = null;
            Timing = await _runningGameSessionUseCase.BeginScoringAsync(
                GameSessionId,
                DateTimeOffset.UtcNow,
                cancellationToken);
            if (LiveGames != null)
                await LiveGames.EndedAsync(GameSessionId);
            return true;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not end Ark Nova GameSession {GameSessionId}.", GameSessionId);
            ErrorMessage = UserErrorMessage.Create(
                AppResources.EndGameFailed,
                exception);
            return false;
        } finally {
            await ApplyPendingRefreshAndUnlockAsync();
        }
    }

    /// <returns>True after the session is discarded; false when busy, no session is loaded, or persistence fails.</returns>
    public async Task<bool> DiscardAsync(CancellationToken cancellationToken = default) {
        if (IsBusy || GameSessionId == Guid.Empty)
            return false;

        try {
            IsBusy = true;
            ErrorMessage = null;
            await _runningGameSessionUseCase.DiscardAsync(GameSessionId, cancellationToken);
            if (LiveGames != null)
                await LiveGames.EndedAsync(GameSessionId);
            Timing = null;
            return true;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not discard Ark Nova GameSession {GameSessionId}.", GameSessionId);
            ErrorMessage = UserErrorMessage.Create(
                AppResources.DiscardGameFailed,
                exception);
            return false;
        } finally {
            await ApplyPendingRefreshAndUnlockAsync();
        }
    }
}

/// <summary>
/// Presentation projection for one player on the running GameSession screen.
/// </summary>
public sealed class ArkNovaRunningPlayerViewModel : IPlayerHeader {
    public PreparationActions? Actions => null;
    public bool HasColor => true;
    public bool HasOrder => Position.HasValue;
    public string PositionText => Position?.ToString() ?? string.Empty;
    private readonly PlayerColor _color;

    public ArkNovaRunningPlayerViewModel(string name, int? position, PlayerColor color, int zooPlanNumber, string zooPlanName) {
        Name = name;
        Position = position;
        _color = color;
        ZooPlanNumber = zooPlanNumber;
        ZooPlanText = zooPlanName;
        ZooPlanIconSource = ArkNovaZooPlanPresentation.GetIconSource(zooPlanNumber);
    }

    public string Name { get; }
    public int? Position { get; }
    public int ZooPlanNumber { get; }
    public string ZooPlanLabel => ArkNovaZooPlanPresentation.GetLabel(ZooPlanNumber);
    public string ZooPlanText { get; }
    public string ZooPlanIconSource { get; }

    public Microsoft.Maui.Graphics.Color PlayerTextColor => PlayerColorPresentation.GetText(_color);

    public string ColorName => PlayerColorPresentation.GetName(_color);

    public Microsoft.Maui.Graphics.Color ColorBrush =>
        PlayerColorPresentation.GetBackground(_color);
}
