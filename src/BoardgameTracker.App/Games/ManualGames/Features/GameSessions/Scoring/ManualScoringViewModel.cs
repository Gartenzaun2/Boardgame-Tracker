using BoardgameTracker.App.Presentation.GameSessions;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Globalization;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Scoring;

public partial class ManualScoringPlayerViewModel(GameSessionPlayer sessionPlayer) : GameSessionPlayerViewModel(sessionPlayer) {
    [ObservableProperty]
    public partial string PointsText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWinner))]
    public partial int? Placement { get; set; }
    public bool IsWinner => Placement == 1;
    public bool AllowNegativePoints { get; init; }
    public IReadOnlyList<int> Ranks { get; set; } = [];
}

public enum ManualSubmitResult {
    Decision,
    Completed
}

/// <summary>Edits points, cooperative outcomes and competitive choices under the recorded session rules.</summary>
public partial class ManualScoringViewModel : ObservableObject, IPlacementSelection {
    private readonly ManualSessionQuery _scoringQuery;
    private readonly ManualScoringUseCase _scoringUseCase;
    private readonly CompleteManualGameSessionUseCase _completeGameSessionUseCase;
    private readonly ManualRunningGameSessionUseCase _runningGameSessionUseCase;
    private readonly ILogger<ManualScoringViewModel> _logger;
    private readonly ManualHistoryCorrectionUseCase _historyCorrectionUseCase;

    public ManualScoringViewModel(ManualSessionQuery scoringQuery, ManualScoringUseCase scoringUseCase, CompleteManualGameSessionUseCase completeGameSessionUseCase, ManualRunningGameSessionUseCase runningGameSessionUseCase, ILogger<ManualScoringViewModel> logger, ManualHistoryCorrectionUseCase historyCorrectionUseCase) {
        _scoringQuery = scoringQuery;
        _scoringUseCase = scoringUseCase;
        _completeGameSessionUseCase = completeGameSessionUseCase;
        _runningGameSessionUseCase = runningGameSessionUseCase;
        _logger = logger;
        _historyCorrectionUseCase = historyCorrectionUseCase;
    }

    /// <summary>Serializes draft saves, completion and discard so none can overtake an active write.</summary>
    private readonly SemaphoreSlim _writes = new(1, 1);
    private ManualGameSession? _manualSession;
    private ManualHistoricalResult? _historicalForm;
    private ScoringRulesSnapshot Rules => _historicalForm?.EditingRules ?? _manualSession!.ScoringRulesSnapshot;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SecondaryText))]
    public partial bool IsCorrection { get; private set; }
    public string SecondaryText => IsCorrection ? AppResources.DeleteGameSession : AppResources.Discard;
    internal GameSession? HistoricalSession => IsCorrection ? _manualSession?.GameSession : null;

    /// <summary>Identifies input snapshots so a queued request cannot overwrite a newer saved snapshot.</summary>
    private long _version;
    /// <summary>Marks the last accepted snapshot. A queued draft at or below this version can be skipped.</summary>
    private long _savedVersion;

    /// <summary>Keeps saving active until both the current write and all queued requests have finished.</summary>
    private int _saveRequests;
    /// <summary>Keeps submission successful on a navigation retry and prevents further draft writes.</summary>
    private bool _isCompleted;
    private bool _isLoaded;
    /// <summary>Makes drafts still waiting for the write gate harmless after discard succeeds.</summary>
    private bool _isDiscarded;
    /// <summary>Tracks the last parsed points so editing a score can invalidate placements even before a save finishes.</summary>
    private Dictionary<Guid, int?> _seenPointsByPlayerId = [];
    public Guid GameSessionId => _manualSession?.GameSessionId ?? Guid.Empty;
    public bool HasPointsStep => _manualSession != null && (Rules.PointsMode != ManualPointsMode.None || IsCooperative);
    public bool IsCooperative => _manualSession != null && Rules.ResultMode == ManualResultMode.Cooperative;
    public bool ShowPlayerPoints => IsPointsPage && _manualSession != null && Rules.PointsMode == ManualPointsMode.PerPlayer;
    public bool ShowSharedPoints => IsPointsPage && _manualSession != null && Rules.PointsMode == ManualPointsMode.Shared;
    public bool AllowNegativePoints => _manualSession != null && Rules.AllowNegativePoints;
    public bool? Outcome => IsCooperative ? CooperativeWon : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    public partial bool CooperativeWon { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    public partial string SharedPointsText { get; set; } = string.Empty;

    public ObservableCollection<ManualScoringPlayerViewModel> Players { get; } = [];
    public ObservableCollection<ManualScoringPlayerViewModel> DecisionPlayers { get; } = [];
    public ObservableCollection<PlacementGroupViewModel> PlacementGroups { get; } = [];

    [ObservableProperty]
    public partial string GameName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string BadgeText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string DurationText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Title { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string PrimaryText { get; private set; } = AppResources.CompleteScoring;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlayerPoints), nameof(ShowSharedPoints))]
    public partial bool IsPointsPage { get; private set; }
    public bool IsDecisionPage => !IsPointsPage;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanEdit), nameof(CanSubmit))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    public partial bool IsSaving { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanEdit), nameof(CanSubmit))]
    public partial bool IsConfirming { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool CanInteract => !IsBusy && !IsConfirming;

    /// <summary>Locks the persisted deletion before navigation so only returning to the caller can be retried.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit), nameof(CanSubmit))]
    public partial bool IsDeleted { get; private set; }

    public void MarkDeleted()
        => IsDeleted = true;

    public bool CanEdit => !IsDeleted && CanInteract && _isLoaded && !_isCompleted && !_isDiscarded;
    public bool HasScoringFields => _historicalForm?.CanCorrect != false;
    public bool CanSubmit {
        get {
            if (IsDeleted || !HasScoringFields || !CanInteract || IsSaving || _manualSession == null || !_isLoaded || _isDiscarded)
                return false;
            if (_isCompleted)
                return true;
            if (!TryReadPlayerScores(out ManualScoreInput[] values) || !TryReadSharedPoints(out int? sharedPoints))
                return false;
            ScoringRulesSnapshot rules = Rules;
            if (rules.PointsMode == ManualPointsMode.Shared && !sharedPoints.HasValue)
                return false;
            if (rules.PointsMode == ManualPointsMode.PerPlayer && values.Any(player => player.Points == null))
                return false;
            if (IsPointsPage && ManualScoringRules.GetDecision(rules, values).Kind != ManualDecisionKind.None)
                return true;
            try {
                if (IsCorrection)
                    _historicalForm!.ValidateCorrection(values, _manualSession.ScoringRulesSnapshot, Outcome, sharedPoints);
                else
                    ManualScoringRules.ResolveFinal(rules, values, Outcome, sharedPoints);
                return true;
            } catch (ArgumentException) {
                return false;
            }
        }
    }

    public Task LoadAsync(Guid id, bool pointsPage, CancellationToken token = default)
        => LoadSessionAsync(id, pointsPage, false, token);

    public Task LoadCorrectionAsync(Guid id, CancellationToken token = default)
        => LoadSessionAsync(id, false, true, token);

    public void CancelCorrection() {
        if (!IsCorrection || !CanEdit)
            return;
        _isDiscarded = true;
        _isLoaded = false;
        Players.Clear();
        DecisionPlayers.Clear();
        PlacementGroups.Clear();
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanSubmit));
    }

    private async Task LoadSessionAsync(Guid id, bool pointsPage, bool isCorrection, CancellationToken token) {
        // Returning from a confirmation or switching tabs must not reload a correction over its unsaved edits.
        if (isCorrection && IsCorrection && _isLoaded && GameSessionId == id && _historicalForm != null)
            return;
        if (IsDeleted || IsBusy)
            return;
        IsBusy = true;
        _isLoaded = false;
        ErrorMessage = null;
        try {
            await _writes.WaitAsync(token);
            try {
                _manualSession = await _scoringQuery.GetAsync(id, token) ?? throw new InvalidOperationException("Manual scoring not found.");
                GameSessionStatus requiredStatus = isCorrection ? GameSessionStatus.Completed : GameSessionStatus.Scoring;
                if (_manualSession.GameSession.Status != requiredStatus)
                    throw new InvalidOperationException("The session is not in the required state.");
                _historicalForm = isCorrection ? ManualHistoricalResult.FromValues(_manualSession.GetScoreInputs(), _manualSession.ScoringRulesSnapshot, _manualSession.CooperativeWon, _manualSession.SharedPoints) : null;
                IsCorrection = isCorrection;
                OnPropertyChanged(nameof(HasScoringFields));
                _isCompleted = false;
                _isDiscarded = false;
                IsPointsPage = IsCooperative || (isCorrection ? Rules.PointsMode != ManualPointsMode.None : pointsPage);
                CooperativeWon = _manualSession.CooperativeWon ?? false;
                SharedPointsText = _manualSession.SharedPoints?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                OnPropertyChanged(nameof(IsCooperative));
                OnPropertyChanged(nameof(AllowNegativePoints));
                OnPropertyChanged(nameof(ShowPlayerPoints));
                OnPropertyChanged(nameof(ShowSharedPoints));
                OnPropertyChanged(nameof(IsDecisionPage));
                GameName = _manualSession.GameSession.Game.Name;
                BadgeText = _manualSession.GameSession.Game.BadgeText;
                GroupName = _manualSession.GameSession.Group.Name;
                DurationText = GameSessionDurationText.Scoring(_manualSession.GameSession.GetTiming());
                Players.Clear();
                foreach (GameSessionPlayer sessionPlayer in _manualSession.OrderedSessionPlayers()) {
                    Players.Add(new(sessionPlayer) {
                        PointsText = sessionPlayer.Points?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                        Placement = sessionPlayer.Placement, AllowNegativePoints = Rules.AllowNegativePoints
                    });
                }
                _isLoaded = true;
                _seenPointsByPlayerId = _manualSession.GetScoreInputs().ToDictionary(player => player.PlayerId, player => player.Points);
                RefreshDecision();
            } finally {
                _writes.Release();
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load manual scoring.");
            ErrorMessage = AppResources.ScoringLoadFailed;
        } finally {
            IsBusy = false;
        }
    }

    private bool TryReadPlayerScores(out ManualScoreInput[] values) {
        List<ManualScoreInput> result = [];
        foreach (ManualScoringPlayerViewModel player in Players) {
            int? points = null;
            if (!string.IsNullOrWhiteSpace(player.PointsText)) {
                if (!int.TryParse(player.PointsText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                    || parsed < 0 && !player.AllowNegativePoints) {
                    values = [];
                    return false;
                }
                points = parsed;
            }
            result.Add(new(player.PlayerId, points, player.Placement));
        }
        values = result.ToArray();
        return true;
    }

    private bool TryReadSharedPoints(out int? points) {
        points = null;
        if (!ShowSharedPoints || string.IsNullOrWhiteSpace(SharedPointsText))
            return true;

        if (!int.TryParse(SharedPointsText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            || value < 0 && !AllowNegativePoints)
            return false;

        points = value;
        return true;
    }

    private void RefreshDecision() {
        DecisionPlayers.Clear();
        PlacementGroups.Clear();
        if (_manualSession == null || !TryReadPlayerScores(out ManualScoreInput[] values) || !TryReadSharedPoints(out _)) {
            OnPropertyChanged(nameof(CanSubmit));
            return;
        }
        ManualDecision decision = ManualScoringRules.GetDecision(Rules, values);
        if (!HasScoringFields) {
            Title = AppResources.EditResult;
            OnPropertyChanged(nameof(CanSubmit));
            return;
        }

        Title = IsPointsPage ? AppResources.Scoring : decision.Kind switch {
            ManualDecisionKind.Winners => AppResources.ManualSelectWinners,
            ManualDecisionKind.Placements => AppResources.ManualAssignPlacements,
            _ => AppResources.ManualResolveTies
        };
        if (IsPointsPage && decision.Kind != ManualDecisionKind.None)
            PrimaryText = AppResources.ManualContinue;
        else
            PrimaryText = IsCorrection ? AppResources.SaveCorrection : AppResources.CompleteScoring;

        if (IsDecisionPage && decision.Kind != ManualDecisionKind.None)
            CreateChoices(decision, values);

        OnPropertyChanged(nameof(CanSubmit));
    }

    private void CreateChoices(ManualDecision decision, ManualScoreInput[] values) {
        bool winners = decision.Kind is ManualDecisionKind.Winners or ManualDecisionKind.WinnerTie;
        Dictionary<Guid, ManualScoringPlayerViewModel> playersById = Players.ToDictionary(player => player.PlayerId);
        Dictionary<Guid, int?> pointsByPlayerId = values.ToDictionary(player => player.PlayerId, player => player.Points);
        List<PlacementPlayerViewModel> rows = [];
        foreach (PlacementBlock block in decision.Blocks) {
            IReadOnlyList<int> ranks = winners ? [1] : block.AvailablePlacements;
            foreach (Guid playerId in block.PlayerIds) {
                ManualScoringPlayerViewModel player = playersById[playerId];
                player.Ranks = ranks;
                DecisionPlayers.Add(player);
                rows.Add(PlacementPlayerViewModel.Create(playerId, player.Name, pointsByPlayerId[playerId], player.Placement, player.Color, ranks, SelectPlacementCommand, winners ? AppResources.ManualWinner : null));
            }
        }

        if (decision.Kind == ManualDecisionKind.PlacementTies)
            PlacementGroupViewModel.RefreshRanked(PlacementGroups, rows, decision.Blocks.SelectMany(block => block.AvailablePlacements));
        else
            PlacementGroups.Add(new(null, rows));
    }

    /// <summary>Accept further choices while the existing draft queue serializes their writes.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SelectPlacementAsync(PlacementOptionViewModel? option) {
        if (option == null || !CanEdit)
            return;

        bool isCurrentOption = PlacementGroups
            .SelectMany(group => group.Players)
            .SelectMany(row => row.PlacementOptions)
            .Any(choice => ReferenceEquals(choice, option));
        if (!isCurrentOption)
            return;

        ManualScoringPlayerViewModel? player = DecisionPlayers.SingleOrDefault(candidate => candidate.PlayerId == option.PlayerId);
        if (player == null)
            return;

        if (Rules.ResultMode == ManualResultMode.Winner)
            await SelectWinnerAsync(player, !option.IsSelected);
        else
            await SelectRankAsync(player, option.Placement);
    }

    public async Task PointsChangedAsync() {
        if (IsDeleted || IsBusy || _isCompleted || _manualSession == null)
            return;
        bool parsed = TryReadPlayerScores(out ManualScoreInput[] current);
        bool changed = !parsed || current.Any(player => player.Points != _seenPointsByPlayerId.GetValueOrDefault(player.PlayerId));
        if (Rules.PointsResultMode != ManualPointsResultMode.Manual && changed)
            foreach (ManualScoringPlayerViewModel player in Players)
                player.Placement = null;
        if (parsed)
            _seenPointsByPlayerId = current.ToDictionary(player => player.PlayerId, player => player.Points);
        RefreshDecision();
        await SaveDraftAsync();
    }

    public async Task SelectWinnerAsync(ManualScoringPlayerViewModel player, bool selected) {
        if (!CanEdit || Rules.ResultMode != ManualResultMode.Winner || !DecisionPlayers.Contains(player) || player.IsWinner == selected)
            return;

        if (selected && !Rules.AllowTies)
            foreach (ManualScoringPlayerViewModel other in Players.Where(other => other != player))
                other.Placement = null;
        player.Placement = selected ? 1 : null;
        RefreshDecision();
        await SaveDraftAsync();
    }

    public async Task SelectRankAsync(ManualScoringPlayerViewModel player, int rank) {
        if (!CanEdit || Rules.ResultMode != ManualResultMode.Placements || !DecisionPlayers.Contains(player) || !player.Ranks.Contains(rank))
            return;

        player.Placement = player.Placement == rank ? null : rank;
        RefreshDecision();
        await SaveDraftAsync();
    }

    /// <summary>Captures the current live scores before waiting for exclusive access to storage.</summary>
    /// <remarks>
    /// The semaphore prevents concurrent writes but does not guarantee arrival order. Each request
    /// takes a version with its inputs and checks it after entering the gate. Only a successful
    /// save or submission advances <c>_savedVersion</c>. A newer request that merely started
    /// cannot suppress an older one. Completion and discard also block queued drafts.
    /// </remarks>
    /// <example>
    /// If draft 3 acquires the gate before draft 2 and saves successfully, draft 2 skips its write.
    /// Both requests still count toward <c>IsSaving</c> until each leaves its outer finally block.
    /// </example>
    /// <returns>True when the draft was saved or no write is needed, including corrections and superseded requests; false for invalid input or a failed write.</returns>
    public async Task<bool> SaveDraftAsync(CancellationToken token = default) {
        if (IsCorrection || _manualSession == null || _isCompleted || _isDiscarded)
            return true;
        if (!TryReadPlayerScores(out ManualScoreInput[] values) || !TryReadSharedPoints(out int? sharedPoints)) {
            ErrorMessage = AppResources.ManualIntegerRequired;
            return false;
        }
        bool? outcome = Outcome;
        long version = Interlocked.Increment(ref _version);
        Interlocked.Increment(ref _saveRequests);
        IsSaving = true;
        try {
            await _writes.WaitAsync(token);
            try {
                if (_isCompleted || _isDiscarded || version <= _savedVersion)
                    return true;
                await _scoringUseCase.SaveDraftAsync(GameSessionId, values, token, outcome, sharedPoints);
                _savedVersion = version;
                ErrorMessage = null;
                return true;
            } finally {
                _writes.Release();
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not save manual scoring draft.");
            ErrorMessage = AppResources.ManualDraftSaveFailed;
            return false;
        } finally {
            IsSaving = Interlocked.Decrement(ref _saveRequests) > 0;
        }
    }

    /// <returns>True after the confirmed live session is discarded; false for corrections, cancellation, unavailable state, or persistence failure.</returns>
    public async Task<bool> DiscardAsync(bool confirmed, CancellationToken token = default) {
        if (IsCorrection || !confirmed || !CanInteract || _manualSession == null || _isCompleted || _isDiscarded)
            return false;
        IsBusy = true;
        try {
            await _writes.WaitAsync(token);
            try {
                await _runningGameSessionUseCase.DiscardAsync(GameSessionId, token);
                _isDiscarded = true;
                return true;
            } finally {
                _writes.Release();
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not discard manual scoring.");
            ErrorMessage = AppResources.DiscardScoringFailed;
            return false;
        } finally {
            IsBusy = false;
        }
    }

    /// <returns>The next decision step or completed result; null when blocked, invalid, discarded, or saving fails.</returns>
    public async Task<ManualSubmitResult?> SubmitAsync(CancellationToken token = default) {
        if (IsDeleted || !CanInteract || _manualSession == null || _isDiscarded)
            return null;
        if (_isCompleted)
            return ManualSubmitResult.Completed;
        if (!CanSubmit || !TryReadPlayerScores(out ManualScoreInput[] values) || !TryReadSharedPoints(out int? sharedPoints)) {
            ErrorMessage = AppResources.ManualScoringInvalid;
            return null;
        }
        IsBusy = true;
        bool? outcome = Outcome;
        long version = Interlocked.Increment(ref _version);
        try {
            await _writes.WaitAsync(token);
            try {
                bool needsDecisionStep = IsPointsPage && ManualScoringRules.GetDecision(Rules, values).Kind != ManualDecisionKind.None;
                if (needsDecisionStep) {
                    if (IsCorrection) {
                        IsPointsPage = false;
                        OnPropertyChanged(nameof(IsDecisionPage));
                        RefreshDecision();
                    } else
                        await _scoringUseCase.SaveDraftAsync(GameSessionId, values, token, outcome, sharedPoints);
                } else {
                    if (IsCorrection)
                        await _historyCorrectionUseCase.SaveCorrectionAsync(GameSessionId, values, token, outcome, sharedPoints);
                    else
                        await _completeGameSessionUseCase.CompleteAsync(GameSessionId, values, token, outcome, sharedPoints);
                    _isCompleted = true;
                }
                _savedVersion = version;
                return needsDecisionStep ? ManualSubmitResult.Decision : ManualSubmitResult.Completed;
            } finally {
                _writes.Release();
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not submit manual scoring.");
            ErrorMessage = IsCorrection ? AppResources.CorrectionFailed : AppResources.ManualCompleteFailed;
            return null;
        } finally {
            IsBusy = false;
        }
    }
}
