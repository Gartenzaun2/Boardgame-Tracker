using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.History;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;

/// <summary>Limits each rank choice to its tied players and keeps independent decisions while the form remains open.</summary>
public partial class ArkNovaTieResolutionViewModel : ObservableObject, IPlacementSelection {
    private readonly ArkNovaSessionQuery _sessionQuery;
    private readonly ArkNovaScoringUseCase _scoringUseCase;
    private readonly ArkNovaHistoryCorrectionUseCase _historyCorrectionUseCase;

    public ArkNovaTieResolutionViewModel(ArkNovaScoringUseCase scoringUseCase, ArkNovaSessionQuery sessionQuery, ArkNovaHistoryCorrectionUseCase historyCorrectionUseCase) {
        _scoringUseCase = scoringUseCase;
        _sessionQuery = sessionQuery;
        _historyCorrectionUseCase = historyCorrectionUseCase;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FinishText))]
    public partial ArkNovaHistoryCorrectionDraft? Draft { get; set; }

    public string FinishText => Draft == null ? AppResources.SaveScoring : AppResources.SaveCorrection;

    private readonly Dictionary<Guid, int> _scoresByPlayerId = [];
    private readonly Dictionary<Guid, int> _placementsByPlayerId = [];
    private readonly Dictionary<Guid, string> _namesByPlayerId = [];
    private readonly Dictionary<Guid, PlayerColor?> _colorsByPlayerId = [];
    /// <summary>Preserves the original score groups while individual choices move players between displayed ranks.</summary>
    private IReadOnlyList<TieBlock> _tieBlocks = [];
    /// <summary>Prevents reappearance from resetting the current session's choices to their default ranks.</summary>
    private bool _isLoaded;
    /// <summary>Freezes rank choices and blocks another completion after the result has been stored.</summary>
    private bool _isCompleted;

    [ObservableProperty]
    public partial string DurationText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    public ObservableCollection<PlacementPlayerViewModel> Players { get; } = [];
    public ObservableCollection<PlacementGroupViewModel> PlacementGroups { get; } = [];

    [ObservableProperty]
    public partial Guid GameSessionId { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFinish))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFinish), nameof(HasValidationMessage))]
    public partial string? ValidationMessage { get; private set; }
    public bool HasValidationMessage => ValidationMessage != null;
    public bool CanFinish => !IsBusy && !_isCompleted && Players.Count > 0 && !HasValidationMessage;

    public async Task LoadAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        if (IsBusy || (_isLoaded && GameSessionId == gameSessionId))
            return;

        IsBusy = true;
        try {
            ArkNovaGameSessionResultData gameSession = Draft?.Data ?? await _sessionQuery.GetResultAsync(gameSessionId, cancellationToken)
                ?? throw new InvalidOperationException("The scoring GameSession does not exist.");
            if (Draft == null && gameSession.GameSession.Status == GameSessionStatus.Completed)
                Draft = new(gameSession);
            ArkNovaGameSessionCompletionPlan plan;
            if (Draft != null)
                plan = _historyCorrectionUseCase.CreateCorrectionCompletionPlan(Draft);
            else
                plan = ArkNovaGameSessionCompletionPlan.CreateForScoring(gameSession.GameSession, gameSession.Players);

            GroupName = gameSession.GameSession.Group.Name;
            DurationText = GameSessionDurationText.Scoring(gameSession.GameSession.GetTiming());
            GameSessionId = gameSessionId;
            _scoresByPlayerId.Clear();
            _placementsByPlayerId.Clear();
            _namesByPlayerId.Clear();
            _colorsByPlayerId.Clear();
            foreach (GameSessionPlayer sessionPlayer in gameSession.GameSession.Players) {
                _scoresByPlayerId[sessionPlayer.PlayerId] = plan.ScoresByPlayerId[sessionPlayer.PlayerId];
                _placementsByPlayerId[sessionPlayer.PlayerId] = plan.DefaultPlacementsByPlayerId[sessionPlayer.PlayerId];
                _namesByPlayerId[sessionPlayer.PlayerId] = sessionPlayer.Player.Name;
                _colorsByPlayerId[sessionPlayer.PlayerId] = sessionPlayer.Color!.Value;
            }

            _tieBlocks = TieBlock.Create(_scoresByPlayerId, _placementsByPlayerId);

            _isCompleted = false;
            RefreshPlayers();
            _isLoaded = true;
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void ChoosePlacement(PlacementOptionViewModel? option) {
        if (option != null)
            SelectPlacement(option.PlayerId, option.Placement);
    }

    public void SelectPlacement(Guid playerId, int placement) {
        if (IsBusy || _isCompleted)
            return;

        if (TieBlock.TrySelectPlacement(_tieBlocks, _placementsByPlayerId, playerId, placement))
            RefreshPlayers();
    }

    public async Task CompleteAsync(CancellationToken cancellationToken = default) {
        if (!CanFinish)
            return;

        IsBusy = true;
        try {
            PlacementRules.ValidateResolution(_scoresByPlayerId, _placementsByPlayerId);
            if (Draft != null)
                await _historyCorrectionUseCase.SaveCorrectionAsync(Draft, _placementsByPlayerId, cancellationToken);
            else
                await _scoringUseCase.CompleteAsync(GameSessionId, _placementsByPlayerId, DateTimeOffset.UtcNow, cancellationToken);

            _isCompleted = true;
        } finally {
            IsBusy = false;
        }
    }

    private void RefreshPlayers() {
        Players.Clear();
        foreach ((Guid playerId, int score) in _scoresByPlayerId.OrderByDescending(entry => entry.Value))
            Players.Add(PlacementPlayerViewModel.CreateForScore(playerId, _namesByPlayerId[playerId], score, _placementsByPlayerId[playerId], _colorsByPlayerId[playerId], _tieBlocks, ChoosePlacementCommand));

        PlacementGroupViewModel.RefreshRanked(PlacementGroups, Players, Enumerable.Range(1, Players.Count));
        try {
            PlacementRules.ValidateResolution(_scoresByPlayerId, _placementsByPlayerId);
            ValidationMessage = null;
        } catch (ArgumentException) {
            ValidationMessage = AppResources.TieInvalid;
        }
        OnPropertyChanged(nameof(CanFinish));
    }
}
