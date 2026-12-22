using System.Collections.ObjectModel;
using System.Globalization;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Scoring;

public partial class ManualScoringPlayerViewModel(Guid id, string name) : ManualParticipantViewModel(id, name) {
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPoints))]
    public partial string PointsText { get; set; } = string.Empty;

    public bool HasPoints => !string.IsNullOrWhiteSpace(PointsText);
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWinner))]
    public partial int? Placement { get; set; }
    public bool IsWinner => Placement == 1;
    public bool AllowNegativePoints { get; init; }
    public bool IsWinnerSelection { get; set; }
    public bool IsRankSelection => !IsWinnerSelection;
    public ObservableCollection<ManualRankChoice> Ranks { get; } = [];
}

public sealed record ManualRankChoice(int Rank, bool IsSelected, Func<Task> ChooseAsync);

public enum ManualSubmitResult {
    Decision,
    Completed
}

public partial class ManualScoringViewModel : ObservableObject {
    private readonly ManualScoringQuery _scoringQuery;
    private readonly ManualScoringUseCase _scoringUseCase;
    private readonly CompleteManualGameSessionUseCase _completeGameSessionUseCase;
    private readonly ManualRunningGameSessionUseCase _runningGameSessionUseCase;
    private readonly ILogger<ManualScoringViewModel> _logger;
    private readonly ManualHistoryCorrectionUseCase _historyCorrectionUseCase;

    public ManualScoringViewModel(ManualScoringQuery scoringQuery, ManualScoringUseCase scoringUseCase, CompleteManualGameSessionUseCase completeGameSessionUseCase, ManualRunningGameSessionUseCase runningGameSessionUseCase, ILogger<ManualScoringViewModel> logger, ManualHistoryCorrectionUseCase historyCorrectionUseCase) {
        _scoringQuery = scoringQuery;
        _scoringUseCase = scoringUseCase;
        _completeGameSessionUseCase = completeGameSessionUseCase;
        _runningGameSessionUseCase = runningGameSessionUseCase;
        _logger = logger;
        _historyCorrectionUseCase = historyCorrectionUseCase;
    }

    /// <summary>Serializes draft saves, completion and discard so none can overtake an active write.</summary>
    private readonly SemaphoreSlim _writes = new(1, 1);
    private ManualScoringData? _data;
    private ManualHistoricalResult? _historicalForm;
    private ScoringRulesSnapshot Rules => _historicalForm?.EditingRules ?? _data!.Session.ScoringRules;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SecondaryText))]
    public partial bool IsCorrection { get; private set; }
    public string SecondaryText => IsCorrection ? AppResources.Cancel : AppResources.Discard;
    private ManualScoreInput[] _saved = [];

    /// <summary>Identifies input snapshots so a queued request cannot overwrite a newer saved snapshot.</summary>
    private long _version;
    private long _savedVersion;

    /// <summary>Keeps saving active until both the current write and all queued requests have finished.</summary>
    private int _saveRequests;
    private bool _isCompleted;
    private bool _isLoaded;
    private bool _isDiscarded;
    private Dictionary<Guid, int?> _seenPoints = [];
    public Guid SessionId => _data?.Session.SessionId ?? Guid.Empty;
    public bool HasPointsStep => _data is not null && (Rules.PointsMode != ManualPointsMode.None || IsCooperative);
    public bool IsCooperative => _data is not null && Rules.ResultMode == ManualResultMode.Cooperative;
    public bool ShowPlayerPoints => IsPointsPage && _data is not null && Rules.PointsMode == ManualPointsMode.PerPlayer;
    public bool ShowSharedPoints => IsPointsPage && _data is not null && Rules.PointsMode == ManualPointsMode.Shared;
    public bool AllowNegativePoints => _data is not null && Rules.AllowNegativePoints;
    public bool? Outcome => IsCooperative ? CooperativeWon : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    public partial bool CooperativeWon { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    public partial string SharedPointsText { get; set; } = string.Empty;

    public ObservableCollection<ManualScoringPlayerViewModel> Players { get; } = [];
    public ObservableCollection<ManualScoringPlayerViewModel> DecisionPlayers { get; } = [];
    [ObservableProperty]
    public partial string GameName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string BadgeText { get; private set; } = string.Empty;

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
    [NotifyPropertyChangedFor(nameof(CanInteract))]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    public partial bool IsSaving { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract))]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    public partial bool IsConfirming { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool CanInteract => !IsBusy && !IsConfirming;
    public bool CanEdit => CanInteract && _isLoaded && !_isCompleted && !_isDiscarded;
    public bool CanSubmit {
        get {
            if (!CanInteract || IsSaving || _data is null || !_isLoaded || _isDiscarded)
                return false;
            if (_isCompleted)
                return true;
            if (!TryValues(out ManualScoreInput[] values) || !TrySharedPoints(out int? sharedPoints))
                return false;
            ScoringRulesSnapshot rules = Rules;
            if (rules.PointsMode == ManualPointsMode.Shared && !sharedPoints.HasValue)
                return false;
            if (rules.PointsMode == ManualPointsMode.PerPlayer && values.Any(player => player.Points is null))
                return false;
            if (IsPointsPage && ManualScoringRules.GetDecision(rules, values).Kind != ManualDecisionKind.None)
                return true;
            try {
                if (IsCorrection)
                    _historicalForm!.ValidateCorrection(values, _data.Session.ScoringRules, Outcome, sharedPoints);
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

    /// <returns>True when an editable correction returned from decisions to points; false when that in-page transition is unavailable.</returns>
    public bool TryReturnToCorrectionPoints() {
        if (!IsCorrection || !CanEdit || IsPointsPage || !HasPointsStep)
            return false;
        IsPointsPage = true;
        OnPropertyChanged(nameof(IsDecisionPage));
        RefreshDecision();
        return true;
    }

    public void CancelCorrection() {
        if (!IsCorrection || !CanEdit)
            return;
        _isDiscarded = true;
        _isLoaded = false;
        Players.Clear();
        DecisionPlayers.Clear();
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanSubmit));
    }

    private async Task LoadSessionAsync(Guid id, bool pointsPage, bool isCorrection, CancellationToken token) {
        // Returning from a confirmation or switching tabs must not reload a correction over its unsaved edits.
        if (isCorrection && IsCorrection && _isLoaded && SessionId == id && _historicalForm is not null)
            return;
        if (IsBusy)
            return;
        IsBusy = true;
        _isLoaded = false;
        ErrorMessage = null;
        try {
            await _writes.WaitAsync(token);
            try {
                _data = await _scoringQuery.GetAsync(id, token) ?? throw new InvalidOperationException("Manual scoring not found.");
                GameSessionStatus requiredStatus = isCorrection ? GameSessionStatus.Completed : GameSessionStatus.Scoring;
                if (_data.Session.Status != requiredStatus)
                    throw new InvalidOperationException("The session is not in the required state.");
                _historicalForm = isCorrection ? ManualHistoricalResult.FromValues(_data.Values, _data.Session.ScoringRules, _data.CooperativeWon, _data.SharedPoints) : null;
                if (isCorrection && !_historicalForm!.CanCorrect)
                    throw new InvalidOperationException("The session has no correctable result.");
                IsCorrection = isCorrection;
                _isCompleted = false;
                _isDiscarded = false;
                IsPointsPage = IsCooperative || (isCorrection ? Rules.PointsMode != ManualPointsMode.None : pointsPage);
                CooperativeWon = _data.CooperativeWon ?? false;
                SharedPointsText = _data.SharedPoints?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                OnPropertyChanged(nameof(IsCooperative));
                OnPropertyChanged(nameof(AllowNegativePoints));
                OnPropertyChanged(nameof(ShowPlayerPoints));
                OnPropertyChanged(nameof(ShowSharedPoints));
                OnPropertyChanged(nameof(IsDecisionPage));
                GameName = _data.Session.GameName;
                BadgeText = _data.Session.BadgeText;
                GroupName = _data.Session.GroupName;
                Players.Clear();
                foreach (ManualRunningPlayer player in _data.Session.Players) {
                    ManualScoreInput value = _data.Values.Single(value => value.PlayerId == player.PlayerId);
                    Players.Add(new(player.PlayerId, player.Name) {
                        Color = player.Color, PointsText = value.Points?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                        Placement = value.Placement, AllowNegativePoints = Rules.AllowNegativePoints
                    });
                }
                _isLoaded = true;
                _saved = _data.Values.ToArray();
                _seenPoints = _saved.ToDictionary(player => player.PlayerId, player => player.Points);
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

    private bool TryValues(out ManualScoreInput[] values) {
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

    private bool TrySharedPoints(out int? points) {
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
        if (_data is null || !TryValues(out ManualScoreInput[] values) || !TrySharedPoints(out int? sharedPoints)) {
            OnPropertyChanged(nameof(CanSubmit));
            return;
        }
        ManualDecision decision = ManualScoringRules.GetDecision(Rules, values);
        Title = IsPointsPage ? AppResources.Scoring : decision.Kind switch {
            ManualDecisionKind.Winners => AppResources.ManualSelectWinners,
            ManualDecisionKind.Placements => AppResources.ManualAssignPlacements,
            _ => AppResources.ManualResolveTies
        };
        PrimaryText = IsPointsPage && decision.Kind != ManualDecisionKind.None ? AppResources.ManualContinue
            : IsCorrection ? AppResources.SaveCorrection : AppResources.CompleteScoring;
        foreach (ManualScoreBlock block in decision.Blocks)
            foreach (Guid id in block.PlayerIds) {
                ManualScoringPlayerViewModel player = Players.Single(player => player.PlayerId == id);
                player.IsWinnerSelection = decision.Kind is ManualDecisionKind.Winners or ManualDecisionKind.WinnerTie;
                player.Ranks.Clear();
                if (!player.IsWinnerSelection)
                    foreach (int rank in Enumerable.Range(block.FirstRank, block.PlayerIds.Count)) {
                        int selectedRank = rank;
                        player.Ranks.Add(new(rank, rank == player.Placement, () => SelectRankAsync(player, selectedRank)));
                    }
                DecisionPlayers.Add(player);
            }
        OnPropertyChanged(nameof(CanSubmit));
    }

    public async Task PointsChangedAsync() {
        if (IsBusy || _isCompleted || _data is null)
            return;
        bool parsed = TryValues(out ManualScoreInput[] current);
        bool changed = !parsed || current.Any(player => player.Points != _seenPoints.GetValueOrDefault(player.PlayerId));
        if (Rules.PointsResultMode != ManualPointsResultMode.Manual && changed)
            foreach (ManualScoringPlayerViewModel player in Players)
                player.Placement = null;
        if (parsed)
            _seenPoints = current.ToDictionary(player => player.PlayerId, player => player.Points);
        RefreshDecision();
        await SaveDraftAsync();
    }

    public async Task SelectWinnerAsync(ManualScoringPlayerViewModel player, bool selected) {
        if (!CanEdit || !DecisionPlayers.Contains(player) || player.IsWinner == selected)
            return;
        if (selected && !Rules.AllowTies)
            foreach (ManualScoringPlayerViewModel other in Players.Where(other => other != player))
                other.Placement = null;
        player.Placement = selected ? 1 : null;
        RefreshDecision();
        await SaveDraftAsync();
    }

    public async Task SelectRankAsync(ManualScoringPlayerViewModel player, int rank) {
        if (!CanEdit || !DecisionPlayers.Contains(player) || !player.Ranks.Any(choice => choice.Rank == rank))
            return;
        player.Placement = player.Placement == rank ? null : rank;
        RefreshDecision();
        await SaveDraftAsync();
    }

    /// <returns>True when the draft was saved or no write is needed, including corrections and superseded requests; false for invalid input or a failed write.</returns>
    public async Task<bool> SaveDraftAsync(CancellationToken token = default) {
        if (IsCorrection || _data is null || _isCompleted || _isDiscarded)
            return true;
        if (!TryValues(out ManualScoreInput[] values) || !TrySharedPoints(out int? sharedPoints)) {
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
                // An older queued snapshot is already obsolete after a newer write or terminal transition.
                if (_isCompleted || _isDiscarded || version <= _savedVersion)
                    return true;
                await _scoringUseCase.SaveDraftAsync(SessionId, values, token, outcome, sharedPoints);
                _saved = values;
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
        if (IsCorrection || !confirmed || !CanInteract || _data is null || _isCompleted || _isDiscarded)
            return false;
        IsBusy = true;
        try {
            await _writes.WaitAsync(token);
            try {
                await _runningGameSessionUseCase.DiscardAsync(SessionId, token);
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
        if (!CanInteract || _data is null || _isDiscarded)
            return null;
        if (_isCompleted)
            return ManualSubmitResult.Completed;
        if (!CanSubmit || !TryValues(out ManualScoreInput[] values) || !TrySharedPoints(out int? sharedPoints)) {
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
                        await _scoringUseCase.SaveDraftAsync(SessionId, values, token, outcome, sharedPoints);
                } else {
                    if (IsCorrection)
                        await _historyCorrectionUseCase.SaveCorrectionAsync(SessionId, values, token, outcome, sharedPoints);
                    else
                        await _completeGameSessionUseCase.CompleteAsync(SessionId, values, token, outcome, sharedPoints);
                    _isCompleted = true;
                }
                _saved = values;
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
