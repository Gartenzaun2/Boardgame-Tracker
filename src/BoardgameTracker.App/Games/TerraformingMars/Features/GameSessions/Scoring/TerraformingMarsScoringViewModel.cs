using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.TerraformingMars.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Scoring;

/// <summary>Keeps corrections in memory and serializes automatic draft saves before completion.</summary>
public partial class TerraformingMarsScoringViewModel : ObservableObject, IPlacementSelection {
    private readonly TerraformingMarsSessionQuery _sessionQuery;
    private readonly TerraformingMarsScoringUseCase _scoringUseCase;
    private readonly TerraformingMarsRunningGameSessionUseCase _runningGameSessionUseCase;
    private readonly ILogger<TerraformingMarsScoringViewModel> _logger;

    public TerraformingMarsScoringViewModel(TerraformingMarsSessionQuery sessionQuery, TerraformingMarsScoringUseCase scoringUseCase, TerraformingMarsRunningGameSessionUseCase runningGameSessionUseCase, ILogger<TerraformingMarsScoringViewModel> logger) {
        _sessionQuery = sessionQuery;
        _scoringUseCase = scoringUseCase;
        _runningGameSessionUseCase = runningGameSessionUseCase;
        _logger = logger;
    }

    /// <summary>Serializes draft writes with completion and discard so the revision belongs to the last successful write.</summary>
    private readonly SemaphoreSlim _writes = new(1);
    private TerraformingMarsGameSession? _gameSession;
    /// <summary>Holds the session timestamp read on load or returned by the last draft write for detecting conflicting edits.</summary>
    private DateTimeOffset _expectedModifiedAt;

    /// <summary>Retains the current choices only until the user returns to the points step.</summary>
    private TerraformingMarsPlacements? _plan;

    /// <summary>Allows a navigation retry without committing the same result twice.</summary>
    private bool _isSaveCompleted;

    public ObservableCollection<TerraformingMarsScoringPlayerViewModel> Players { get; } = [];
    public ObservableCollection<PlacementGroupViewModel> PlacementGroups { get; } = [];
    public string GameName => TerraformingMarsGame.Name;
    public string BadgeText => TerraformingMarsGame.BadgeText;
    public string GroupName => _gameSession?.Session.Group.Name ?? string.Empty;
    public bool IsCorrection => _gameSession?.Session.Status == GameSessionStatus.Completed;
    public string Title => IsCorrection ? AppResources.EditResult : AppResources.Scoring;
    public string SecondaryText => IsCorrection ? AppResources.DeleteGameSession : AppResources.Discard;
    internal GameSession? HistoricalSession => IsCorrection ? _gameSession?.Session : null;
    public string PrimaryText => IsCorrection ? AppResources.SaveCorrection : AppResources.CompleteScoring;
    public bool CanInteract => !IsBusy && !IsConfirming;

    /// <summary>Locks the persisted deletion before navigation so only returning to the caller can be retried.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit), nameof(CanSubmit))]
    public partial bool IsDeleted { get; private set; }

    public void MarkDeleted()
        => IsDeleted = true;

    public bool CanEdit => !IsDeleted && _gameSession != null && !_isSaveCompleted;
    public bool CanSubmit => !IsDeleted && CanInteract && _gameSession != null && Players.All(player => player.Points.HasValue);
    public bool ShowPlayerPoints => !Resolving;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlayerPoints))]
    public partial bool Resolving { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanSubmit))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanSubmit))]
    public partial bool IsConfirming { get; set; }

    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    public async Task LoadAsync(Guid gameSessionId, bool correction) {
        if (IsBusy || _gameSession != null)
            return;

        IsBusy = true;
        ErrorMessage = null;
        try {
            TerraformingMarsGameSession data = await _sessionQuery.GetAsync(gameSessionId) ?? throw new InvalidOperationException();
            if (data.Session.Status != (correction ? GameSessionStatus.Completed : GameSessionStatus.Scoring))
                throw new InvalidOperationException("Unexpected scoring state.");

            _expectedModifiedAt = data.Session.ModifiedAt;
            Players.Clear();
            // The session query includes one module row for every participant.
            foreach (GameSessionPlayer player in data.Session.Players.OrderBy(player => player.Order))
                Players.Add(new(player.PlayerId, player.Player.Name) {
                    PointsText = player.TerraformingMars!.Points?.ToString() ?? string.Empty,
                    Color = player.ColorSnapshot?.Color
                });
            _gameSession = data;
            OnPropertyChanged(nameof(CanEdit));
            OnPropertyChanged(nameof(GroupName));
            OnPropertyChanged(nameof(IsCorrection));
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(PrimaryText));
            OnPropertyChanged(nameof(SecondaryText));
        } catch (Exception exception) {
            ReportScoringError(exception);
        } finally {
            IsBusy = false;
        }
    }

    private Dictionary<Guid, int?> GetPointsByPlayerId()
        => Players.ToDictionary(player => player.PlayerId, player => player.Points);

    /// <summary>Writes current live points using the session timestamp available after acquiring the write gate.</summary>
    /// <remarks>
    /// If B arrives while A is saving, B reads both the points and the updated timestamp after A releases
    /// the gate. If submission completed first, the second completion check skips the draft entirely.
    /// </remarks>
    /// <returns>False only when writing a live draft failed. Historical edits remain local until submission.</returns>
    public async Task<bool> SaveDraftAsync() {
        OnPropertyChanged(nameof(CanSubmit));
        if (_gameSession == null || IsCorrection || _isSaveCompleted)
            return true;
        await _writes.WaitAsync();
        try {
            if (!_isSaveCompleted)
                _expectedModifiedAt = await _scoringUseCase.SaveDraftAsync(_gameSession.GameSessionId, _expectedModifiedAt, GetPointsByPlayerId());
            ErrorMessage = null;
            return true;
        } catch (Exception exception) {
            ReportScoringError(exception);
            return false;
        } finally {
            _writes.Release();
        }
    }

    /// <summary>Builds placements from points or submits the choices made on the tie screen.</summary>
    /// <returns>True after saving, including a departure retry. False also covers the normal transition
    /// to tie resolution, where <c>Resolving</c> becomes true without a final write, as well as a blocked
    /// or failed submission.</returns>
    /// <returns>True when the result is saved and navigation can proceed, including a navigation retry.</returns>
    public async Task<bool> SubmitAsync() {
        if (!CanSubmit)
            return false;
        if (_gameSession == null)
            return false;
        if (_isSaveCompleted)
            return true;

        IsBusy = true;
        await _writes.WaitAsync();
        try {
            ErrorMessage = null;
            Dictionary<Guid, int?> pointsByPlayerId = GetPointsByPlayerId();
            // A retry after a failed write may contain edited scores. Keep choices only on the tie screen.
            if (!Resolving)
                _plan = TerraformingMarsPlacements.Create(_gameSession.Session, pointsByPlayerId.ToDictionary(score => score.Key, score => score.Value!.Value));
            TerraformingMarsPlacements plan = _plan ?? throw new InvalidOperationException("Missing scoring plan.");
            if (!Resolving && plan.Ties.Count > 0) {
                Resolving = true;
                RefreshPlacements();
                return false;
            }
            if (IsCorrection)
                await _scoringUseCase.CorrectAsync(_gameSession.GameSessionId, _expectedModifiedAt, pointsByPlayerId, plan.PlacementsByPlayerId);
            else
                await _scoringUseCase.CompleteAsync(_gameSession.GameSessionId, _expectedModifiedAt, pointsByPlayerId, plan.PlacementsByPlayerId);
            _isSaveCompleted = true;
            OnPropertyChanged(nameof(CanEdit));
            return true;
        } catch (Exception exception) {
            ReportScoringError(exception);
            return false;
        } finally {
            _writes.Release();
            IsBusy = false;
        }
    }

    public bool ReturnToPoints() {
        if (!CanInteract)
            return false;
        if (!CanEdit || !Resolving)
            return false;
        Resolving = false;
        _plan = null;
        return true;
    }

    [RelayCommand]
    private void ChoosePlacement(PlacementOptionViewModel? option) {
        if (option != null)
            SelectPlacement(option.PlayerId, option.Placement);
    }

    public void SelectPlacement(Guid playerId, int placement) {
        if (!CanInteract)
            return;
        if (!CanEdit || !Resolving || _plan == null)
            return;

        if (TieBlock.TrySelectPlacement(_plan.Ties, _plan.PlacementsByPlayerId, playerId, placement))
            RefreshPlacements();
    }

    private void RefreshPlacements() {
        // A plan is created only after all point entries are complete.
        TerraformingMarsPlacements plan = _plan ?? throw new InvalidOperationException("Missing scoring plan.");
        IEnumerable<PlacementPlayerViewModel> rows = Players.Select(player =>
            PlacementPlayerViewModel.CreateForScore(player.PlayerId, player.Name, player.Points!.Value, plan.PlacementsByPlayerId[player.PlayerId], player.Color, plan.Ties, ChoosePlacementCommand));
        PlacementGroupViewModel.RefreshRanked(PlacementGroups, rows, Enumerable.Range(1, Players.Count));
    }

    public async Task<bool> DiscardAsync() {
        if (_isSaveCompleted || _gameSession == null || IsCorrection || !CanInteract)
            return false;
        IsBusy = true;
        await _writes.WaitAsync();
        try {
            await _runningGameSessionUseCase.DiscardAsync(_gameSession.GameSessionId, _gameSession.Revision, _expectedModifiedAt);
            return true;
        } catch (Exception exception) {
            ReportScoringError(exception);
            return false;
        } finally {
            _writes.Release();
            IsBusy = false;
        }
    }

    private void ReportScoringError(Exception exception) {
        _logger.LogError(exception, "Could not load or persist Terraforming Mars scoring.");
        ErrorMessage = AppResources.MarsScoreFailed;
    }
}
