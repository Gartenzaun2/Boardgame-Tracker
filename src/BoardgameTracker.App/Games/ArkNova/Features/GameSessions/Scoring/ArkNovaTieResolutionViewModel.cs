using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using System.Collections.ObjectModel;
using BoardgameTracker.App.Presentation.PlayerColors;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.History;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;

/// <summary>Limits each rank choice to its tied players and keeps independent decisions while the form remains open.</summary>
public partial class ArkNovaTieResolutionViewModel : ObservableObject {
    private readonly ArkNovaGameSessionResultQuery _resultQuery;
    private readonly ArkNovaScoringUseCase _scoringUseCase;
    private readonly ArkNovaHistoryCorrectionUseCase _historyCorrectionUseCase;

    public ArkNovaTieResolutionViewModel(ArkNovaScoringUseCase scoringUseCase, ArkNovaGameSessionResultQuery resultQuery, ArkNovaHistoryCorrectionUseCase historyCorrectionUseCase) {
        _scoringUseCase = scoringUseCase;
        _resultQuery = resultQuery;
        _historyCorrectionUseCase = historyCorrectionUseCase;
    }

    public ArkNovaHistoryCorrectionDraft? Draft { get; set; }
    private readonly Dictionary<Guid, int> _scoresByPlayerId = [];
    private readonly Dictionary<Guid, int> _placementsByPlayerId = [];
    private readonly Dictionary<Guid, string> _namesByPlayerId = [];
    private readonly Dictionary<Guid, PlayerColor?> _colorsByPlayerId = [];
    private IReadOnlyList<ArkNovaTieBlock> _tieBlocks = [];
    private bool _isLoaded;
    private bool _isCompleted;

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    public ObservableCollection<ArkNovaPlacementPlayerViewModel> Players { get; } = [];
    public ObservableCollection<ArkNovaPlacementGroupViewModel> PlacementGroups { get; } = [];
    [ObservableProperty]
    public partial Guid GameSessionId { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFinish))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFinish), nameof(HasValidationMessage))]
    public partial string? ValidationMessage { get; private set; }
    public bool HasValidationMessage => ValidationMessage is not null;
    public bool CanFinish => !IsBusy && !_isCompleted && Players.Count > 0 && !HasValidationMessage;

    public async Task LoadAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        if (IsBusy || (_isLoaded && GameSessionId == gameSessionId))
            return;

        IsBusy = true;
        try {
            ArkNovaGameSessionResultData gameSession = Draft?.Data ?? await _resultQuery.LoadGameSessionResultAsync(gameSessionId, cancellationToken)
                ?? throw new InvalidOperationException("The scoring GameSession does not exist.");
            if (Draft is null && gameSession.Session.Status == GameSessionStatus.Completed)
                Draft = new(gameSession);
            ArkNovaGameSessionCompletionPlan plan;
            if (Draft is not null)
                plan = _historyCorrectionUseCase.CreateCorrectionCompletionPlan(Draft);
            else
                plan = ArkNovaGameSessionCompletionPlan.CreateForScoring(gameSession.Session);

            GroupName = gameSession.Session.Group.Name;
            GameSessionId = gameSessionId;
            _scoresByPlayerId.Clear();
            _placementsByPlayerId.Clear();
            _namesByPlayerId.Clear();
            _colorsByPlayerId.Clear();
            foreach (GameSessionPlayer player in gameSession.Session.Players) {
                _scoresByPlayerId[player.PlayerId] = plan.Scores[player.PlayerId];
                _placementsByPlayerId[player.PlayerId] = plan.DefaultPlacements[player.PlayerId];
                _namesByPlayerId[player.PlayerId] = player.Player.Name;
                _colorsByPlayerId[player.PlayerId] = player.ColorSnapshot!.Color;
            }

            _tieBlocks = ArkNovaTieBlock.Create(_scoresByPlayerId, _placementsByPlayerId);
            foreach (ArkNovaTieBlock block in _tieBlocks)
                CopyPlacements(block);

            _isCompleted = false;
            RefreshPlayers();
            _isLoaded = true;
        } finally {
            IsBusy = false;
        }
    }

    public void SelectPlacement(Guid playerId, int placement) {
        if (IsBusy || _isCompleted)
            return;

        ArkNovaTieBlock? block = _tieBlocks.FirstOrDefault(candidate => candidate.PlayerIds.Contains(playerId));
        if (block is null || !block.AvailablePlacements.Contains(placement))
            return;

        block.SelectPlacement(playerId, placement);
        CopyPlacements(block);
        RefreshPlayers();
    }

    public async Task CompleteAsync(CancellationToken cancellationToken = default) {
        if (!CanFinish)
            return;

        IsBusy = true;
        try {
            ArkNovaPlacementRules.ValidateResolution(_scoresByPlayerId, _placementsByPlayerId);
            if (Draft is not null)
                await _historyCorrectionUseCase.SaveCorrectionAsync(Draft, _placementsByPlayerId, cancellationToken);
            else
                await _scoringUseCase.CompleteAsync(GameSessionId, _placementsByPlayerId, DateTimeOffset.UtcNow, cancellationToken);

            _isCompleted = true;
        } finally {
            IsBusy = false;
        }
    }

    private void CopyPlacements(ArkNovaTieBlock block) {
        foreach (KeyValuePair<Guid, int> player in block.Placements)
            _placementsByPlayerId[player.Key] = player.Value;
    }

    private void RefreshPlayers() {
        Players.Clear();
        foreach (Guid playerId in _scoresByPlayerId.Keys.OrderByDescending(id => _scoresByPlayerId[id])) {
            ArkNovaTieBlock? block = _tieBlocks.FirstOrDefault(candidate => candidate.PlayerIds.Contains(playerId));
            ArkNovaPlacementOptionViewModel[] options = block is null ? [] : block.AvailablePlacements
                .Select(placement => new ArkNovaPlacementOptionViewModel(playerId, placement, placement == _placementsByPlayerId[playerId])).ToArray();
            Players.Add(new(playerId, _namesByPlayerId[playerId], _scoresByPlayerId[playerId], _placementsByPlayerId[playerId], options, _colorsByPlayerId[playerId]));
        }
        PlacementGroups.Clear();
        for (int placement = 1; placement <= Players.Count; placement++)
            PlacementGroups.Add(new(placement, Players.Where(player => player.Placement == placement).ToArray()));
        try {
            ArkNovaPlacementRules.ValidateResolution(_scoresByPlayerId, _placementsByPlayerId);
            ValidationMessage = null;
        } catch (ArgumentException) {
            ValidationMessage = AppResources.TieInvalid;
        }
        OnPropertyChanged(nameof(CanFinish));
    }
}

public sealed record ArkNovaPlacementPlayerViewModel(
    Guid PlayerId, string Name, int Score, int Placement, IReadOnlyList<ArkNovaPlacementOptionViewModel> PlacementOptions, PlayerColor? Color) {
    public string ColorName => Color is PlayerColor color ? PlayerColorPresentation.GetName(color) : string.Empty;
    public bool HasColor => Color is not null;
    public PlayerColorStyle? ColorStyle => Color is PlayerColor color ? PlayerColorPalette.Get(color) : null;
    public string ScoreText => string.Format(AppResources.PointsFormat, Score);
    public bool HasPlacementOptions => PlacementOptions.Count > 0;
}

public sealed record ArkNovaPlacementGroupViewModel(int Placement, IReadOnlyList<ArkNovaPlacementPlayerViewModel> Players) {
    public string Title => string.Format(AppResources.PlaceFormat, Placement);
}

public sealed record ArkNovaPlacementOptionViewModel(Guid PlayerId, int Placement, bool IsSelected) {
    public string Text => Placement.ToString();
    public string Description => string.Format(AppResources.PlaceFormat, Placement);
}
