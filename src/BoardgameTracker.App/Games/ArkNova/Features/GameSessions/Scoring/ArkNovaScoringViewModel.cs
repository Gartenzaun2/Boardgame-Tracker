using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.History;
using BoardgameTracker.App.Presentation.PlayerColors;
using System.Collections.ObjectModel;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.App.Diagnostics;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Application.Games.ArkNova.Settings;
using BoardgameTracker.Core.Games.ArkNova;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;

/// <summary>Coordinates live score edits and in-memory history corrections, including the decision to resolve ties before committing a result.</summary>
public partial class ArkNovaScoringViewModel : ObservableObject {
    private readonly ArkNovaScoringQuery _scoringQuery;
    private readonly ArkNovaSessionQuery _sessionQuery;
    private readonly ArkNovaScoringUseCase _scoringUseCase;
    private readonly ArkNovaHistoryCorrectionUseCase _historyCorrectionUseCase;
    private readonly IArkNovaSettingsStore _settingsStore;
    private readonly ArkNovaPhotoReviewFlow _photoReviewFlow;
    private readonly ILogger<ArkNovaScoringViewModel> _logger;

    public ArkNovaScoringViewModel(ArkNovaScoringQuery scoringQuery, ArkNovaScoringUseCase scoringUseCase, ArkNovaSessionQuery sessionQuery, ArkNovaHistoryCorrectionUseCase historyCorrectionUseCase, IArkNovaSettingsStore settingsStore, ArkNovaPhotoReviewFlow photoReviewFlow, ILogger<ArkNovaScoringViewModel> logger) {
        _scoringQuery = scoringQuery;
        _scoringUseCase = scoringUseCase;
        _sessionQuery = sessionQuery;
        _historyCorrectionUseCase = historyCorrectionUseCase;
        _settingsStore = settingsStore;
        _photoReviewFlow = photoReviewFlow;
        _logger = logger;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle), nameof(IsScoringContentEnabled), nameof(CanEditScoring), nameof(CanComplete))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Keeps scoring actions blocked across a write, any reload it requests, and subsequent navigation.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle), nameof(IsScoringContentEnabled), nameof(CanEditScoring), nameof(CanComplete))]
    public partial bool IsSaving { get; set; }

    public bool IsIdle => !IsBusy && !IsSaving;
    public bool IsScoringContentEnabled => IsIdle && ActiveSubdialog == ArkNovaScoringSubdialog.None;

    /// <summary>Keeps scoring read-only after a write so a failed departure can retry navigation without saving again.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanComplete), nameof(CanEditScoring), nameof(CompleteText))]
    public partial bool IsSaveCompleted { get; private set; }


    /// <summary>Locks the persisted deletion before navigation so only returning to the caller can be retried.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditScoring), nameof(CanComplete))]
    public partial bool IsDeleted { get; private set; }

    public void MarkDeleted()
        => IsDeleted = true;

    public bool CanEditScoring => !IsDeleted && IsScoringContentEnabled && !IsSaveCompleted;
    public bool CanComplete => !IsDeleted && IsScoringContentEnabled && (IsSaveCompleted || Players.Count > 0 && Players.All(player => player.HasRequiredValues));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    [ObservableProperty]
    public partial Guid GameSessionId { get; private set; }

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string DurationText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHistorical), nameof(IsLiveScoring), nameof(CompleteText), nameof(DeleteText))]
    public partial ArkNovaScoringMode Mode { get; private set; }
    public bool IsHistorical => Mode == ArkNovaScoringMode.HistoryCorrection;
    public bool IsLiveScoring => !IsHistorical;
    public string CompleteText {
        get {
            if (IsSaveCompleted)
                return AppResources.Done;

            return IsHistorical ? AppResources.SaveCorrection : AppResources.CompleteScoring;
        }
    }

    public string DeleteText => IsHistorical ? AppResources.DeleteGameSession : AppResources.Discard;

    public ArkNovaHistoryCorrectionDraft? Draft { get; private set; }
    public ObservableCollection<ArkNovaScoringPlayerViewModel> Players { get; } = [];

    private IReadOnlyList<ArkNovaSpecialCardData> _cardCatalog = [];
    public ObservableCollection<ArkNovaSpecialCardOptionViewModel> SpecialCardOptions { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsScoringContentEnabled), nameof(CanEditScoring), nameof(CanComplete))]
    public partial ArkNovaScoringSubdialog ActiveSubdialog { get; private set; }

    [ObservableProperty]
    public partial Guid? SpecialCardTargetPlayerId { get; private set; }

    public string SpecialCardPickerTitle {
        get {
            ArkNovaScoringPlayerViewModel? player = SpecialCardTargetPlayerId is Guid playerId
                ? Players.FirstOrDefault(candidate => candidate.PlayerId == playerId)
                : null;

            return player == null
                ? AppResources.SpecialCards
                : string.Format(AppResources.SpecialCardPickerTitleFormat, player.Name);
        }
    }

    public Task LoadAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        if (IsDeleted || !IsIdle || IsSaveCompleted)
            return Task.CompletedTask;

        return ReloadScoringAsync(gameSessionId, cancellationToken);
    }

    private async Task ReloadScoringAsync(Guid gameSessionId, CancellationToken cancellationToken) {
        try {
            IsBusy = true;
            ErrorMessage = null;

            ArkNovaGameSessionResultData? data = await _sessionQuery.GetResultAsync(gameSessionId, cancellationToken);
            if (data == null) {
                ErrorMessage = AppResources.ScoringNotFound;
                return;
            }

            if (data.GameSession.Status == GameSessionStatus.Completed) {
                if (Draft?.Saved == true)
                    Draft = null;

                Draft ??= new(data);
                Draft.RefreshCardCatalog(data.CardCatalog);
                data = Draft.Data with {
                    ZooPlanNamesByNumber = data.ZooPlanNamesByNumber
                };
            }

            Mode = data.GameSession.Status == GameSessionStatus.Completed ? ArkNovaScoringMode.HistoryCorrection : ArkNovaScoringMode.Live;
            ArkNovaSettings settings = _settingsStore.Get();
            GameSessionId = data.GameSession.Id;
            GroupName = data.GameSession.Group.Name;
            DurationText = GameSessionDurationText.Scoring(data.GameSession.GetTiming());
            _cardCatalog = data.CardCatalog;

            Players.Clear();
            foreach (ArkNovaGameSessionPlayer anSessionPlayer in Draft?.PlayersByPlacement().AsEnumerable() ?? data.Players) {
                ArkNovaSpecialCardData[] cards = data.GetSpecialCardsForPlayer(anSessionPlayer.PlayerId);
                Players.Add(new ArkNovaScoringPlayerViewModel(
                    anSessionPlayer,
                    cards,
                    settings.ScoringDisplayMode,
                    settings.CaptureReputation, data.ZooPlanNamesByNumber[anSessionPlayer.SelectedZooPlanNumber]));
            }

            OnPropertyChanged(nameof(CanComplete));
            RefreshSpecialCardOptions();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load Ark Nova scoring GameSession {GameSessionId}.", gameSessionId);
            ErrorMessage = UserErrorMessage.Create(AppResources.ScoringLoadFailed, exception);
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void OpenSpecialCardPicker(ArkNovaScoringPlayerViewModel player) {
        if (!CanEditScoring || player == null || !Players.Contains(player))
            return;

        SpecialCardTargetPlayerId = player.PlayerId;
        ActiveSubdialog = ArkNovaScoringSubdialog.SelectSpecialCard;
        OnPropertyChanged(nameof(SpecialCardPickerTitle));
        RefreshSpecialCardOptions();
    }

    [RelayCommand]
    public void CloseSpecialCardPicker() {
        if (ActiveSubdialog != ArkNovaScoringSubdialog.SelectSpecialCard)
            return;

        ActiveSubdialog = ArkNovaScoringSubdialog.None;
        SpecialCardTargetPlayerId = null;
        SpecialCardOptions.Clear();
        OnPropertyChanged(nameof(SpecialCardPickerTitle));
    }

    public async Task AssignSpecialCardAsync(Guid playerId, Guid specialCardId, CancellationToken cancellationToken = default) {
        if (IsDeleted)
            return;
        CloseSpecialCardPicker();
        if (IsHistorical)
            Draft!.SetCard(playerId, specialCardId, true);
        else
            await _scoringUseCase.AssignSpecialCardAsync(GameSessionId, playerId, specialCardId, cancellationToken);

        await ReloadScoringAsync(GameSessionId, cancellationToken);
    }

    public async Task RemoveSpecialCardAsync(Guid playerId, Guid specialCardId, CancellationToken cancellationToken = default) {
        if (IsDeleted)
            return;
        CloseSpecialCardPicker();
        if (IsHistorical)
            Draft!.SetCard(playerId, specialCardId, false);
        else
            await _scoringUseCase.RemoveSpecialCardAsync(GameSessionId, playerId, specialCardId, cancellationToken);

        await ReloadScoringAsync(GameSessionId, cancellationToken);
    }

    public bool IsSpecialCardAssignedToOtherPlayer(Guid playerId, Guid specialCardId)
        => Players.Any(candidate => candidate.PlayerId != playerId && candidate.HasSpecialCard(specialCardId));

    private void RefreshSpecialCardOptions() {
        if (ActiveSubdialog != ArkNovaScoringSubdialog.SelectSpecialCard || SpecialCardTargetPlayerId is not Guid targetPlayerId) {
            SpecialCardOptions.Clear();
            return;
        }

        SpecialCardOptions.Clear();
        foreach (ArkNovaSpecialCardData card in _cardCatalog) {
            bool assignedToTarget = Players.Single(candidate => candidate.PlayerId == targetPlayerId).HasSpecialCard(card.Card.Id);
            bool assignedToOtherPlayer = IsSpecialCardAssignedToOtherPlayer(targetPlayerId, card.Card.Id);
            if (card.Card.IsArchived && !assignedToTarget)
                continue;
            SpecialCardOptions.Add(new ArkNovaSpecialCardOptionViewModel(card, assignedToTarget, assignedToOtherPlayer));
        }
    }

    /// <param name="isReturn">Only back navigation remains available after persistent deletion.</param>
    /// <returns>True when scoring content can start navigation and acquires the busy guard; false while another operation or overlay blocks it.</returns>
    public bool TryBeginNavigation(bool isReturn = false) {
        if (!IsScoringContentEnabled || IsSaveCompleted || IsDeleted && !isReturn)
            return false;

        IsBusy = true;
        return true;
    }

    public void EndNavigation()
        => IsBusy = false;

    /// <summary>Opens tie resolution before saving, or commits an unambiguous result and then leaves scoring.</summary>
    /// <remarks>
    /// The tie screen still needs a decision, so failure to open it leaves the plan free to change.
    /// Once a result has been written, <c>IsSaveCompleted</c> makes a retry call the departure
    /// callback directly, even for an in-memory correction that has now been persisted.
    /// </remarks>
    /// <param name="navigateAsync">Opens tie resolution when passed true, or leaves completed scoring when passed false.</param>
    /// <param name="cancellationToken">Cancels preparation or persistence.</param>
    public async Task CompleteAsync(Func<bool, Task> navigateAsync, CancellationToken cancellationToken = default) {
        if (!CanComplete)
            return;

        IsSaving = true;
        ErrorMessage = null;

        try {
            bool hasTies = false;
            if (!IsSaveCompleted) {
                ArkNovaGameSessionCompletionPlan plan;
                if (IsHistorical)
                    plan = _historyCorrectionUseCase.CreateCorrectionCompletionPlan(Draft!);
                else
                    plan = await _scoringQuery.PrepareCompletionAsync(GameSessionId, cancellationToken);
                hasTies = plan.HasTies;

                if (!hasTies) {
                    if (IsHistorical)
                        await _historyCorrectionUseCase.SaveCorrectionAsync(Draft!, plan.DefaultPlacementsByPlayerId, cancellationToken);
                    else
                        await _scoringUseCase.CompleteAsync(GameSessionId, plan.DefaultPlacementsByPlayerId, DateTimeOffset.UtcNow, cancellationToken);

                    IsSaveCompleted = true;
                }
            }

            await navigateAsync(hasTies);
        } catch (Exception exception) {
            _logger.LogError(exception, "Ark Nova scoring completion failed. Persistence completed: {Persisted}.", IsSaveCompleted);
            ErrorMessage = IsSaveCompleted ? AppResources.NavigationAfterSaveFailed : AppResources.CorrectionFailed;
        } finally {
            IsSaving = false;
        }
    }

    /// <returns>True after discarding live scoring; false when busy or persistence fails.</returns>
    public async Task<bool> DiscardAsync(CancellationToken cancellationToken = default) {
        if (IsHistorical || IsBusy || IsSaveCompleted)
            return false;

        try {
            IsBusy = true;
            ErrorMessage = null;

            await _scoringUseCase.DiscardAsync(GameSessionId, cancellationToken);

            return true;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not discard Ark Nova scoring GameSession {GameSessionId}.", GameSessionId);
            ErrorMessage = UserErrorMessage.Create(AppResources.DiscardScoringFailed, exception);
            return false;
        } finally {
            IsBusy = false;
        }
    }
}

public enum ArkNovaScoringSubdialog {
    None,
    SelectSpecialCard,
    SelectPhotoSource,
    ReviewPhoto
}

public sealed class ArkNovaScoringPlayerViewModel {
    private readonly ArkNovaScoringDisplayMode _displayMode;

    public ArkNovaScoringPlayerViewModel(ArkNovaGameSessionPlayer arkNovaSessionPlayer, IReadOnlyList<ArkNovaSpecialCardData> specialCards, ArkNovaScoringDisplayMode displayMode, bool showReputation, string zooPlanName) {
        PlayerId = arkNovaSessionPlayer.PlayerId;
        Name = arkNovaSessionPlayer.SessionPlayer.Player.Name;
        PlacementText = arkNovaSessionPlayer.SessionPlayer.Placement is int placement ? $"{placement}." : string.Empty;
        Color = arkNovaSessionPlayer.SessionPlayer.Color!.Value;
        ZooPlanNumber = arkNovaSessionPlayer.SelectedZooPlanNumber;
        ZooPlanText = zooPlanName;
        Attractiveness = arkNovaSessionPlayer.Attractiveness;
        Conservation = arkNovaSessionPlayer.Conservation;
        Reputation = arkNovaSessionPlayer.Reputation;
        SpecialCards = specialCards;
        ShowReputation = showReputation;
        _displayMode = displayMode;
    }

    public Guid PlayerId { get; }
    public string Name { get; }
    public PlayerColor Color { get; }
    public int ZooPlanNumber { get; }
    public int? Attractiveness { get; }
    public int? Conservation { get; }
    public int? Reputation { get; }
    public IReadOnlyList<ArkNovaSpecialCardData> SpecialCards { get; }
    public bool ShowReputation { get; }
    public bool HasRequiredValues => Attractiveness != null && Conservation != null;
    public bool HasSpecialCards => SpecialCards.Count > 0;
    public Microsoft.Maui.Graphics.Color PlayerTextColor => PlayerColorPresentation.GetText(Color);
    public string ColorText => PlayerColorPresentation.GetName(Color);
    public Microsoft.Maui.Graphics.Color Tint => PlayerColorPresentation.GetBackground(Color);
    public string ZooPlanText { get; }
    public string PlacementText { get; }
    public bool HasPlacement => PlacementText.Length > 0;
    public string RawValuesText {
        get {
            string values = string.Format(AppResources.RawScoreFormat, Attractiveness?.ToString() ?? "–", Conservation?.ToString() ?? "–");
            return ShowReputation
                ? values + " · " + string.Format(AppResources.ScoringReputationFormat, Reputation?.ToString() ?? "–")
                : values;
        }
    }

    public int? Score {
        get {
            if (!HasRequiredValues)
                return null;
            if (_displayMode == ArkNovaScoringDisplayMode.Old)
                return ArkNovaScoringRules.CalculateOldScore(Attractiveness!.Value, Conservation!.Value);

            return ArkNovaScoringRules.CalculateNewScore(Attractiveness!.Value, Conservation!.Value);
        }
    }

    public string ScoreText => Score is int score ? string.Format(AppResources.PointsFormat, score) : string.Empty;

    internal bool HasSpecialCard(Guid specialCardId)
        => SpecialCards.Any(card => card.Card.Id == specialCardId);
}

public sealed class ArkNovaSpecialCardOptionViewModel(ArkNovaSpecialCardData card, bool isAssignedToTarget, bool isAssignedToOtherPlayer) {
    public ArkNovaSpecialCardData Card { get; } = card;
    public string Name => Card.Name;
    public bool IsAssignedToTarget { get; } = isAssignedToTarget;
    public bool IsAssignedToOtherPlayer { get; } = isAssignedToOtherPlayer;
    public string StatusText => Card.Card.IsArchived ? $"{AppResources.SpecialCardAssignedHere} · {AppResources.Archived}"
        : IsAssignedToTarget ? AppResources.SpecialCardAssignedHere
        : IsAssignedToOtherPlayer ? AppResources.SpecialCardAlreadyAssigned
        : AppResources.SpecialCardAvailable;
}

public enum ArkNovaScoringMode {
    Live,
    HistoryCorrection
}
