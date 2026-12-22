using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.History;
using BoardgameTracker.App.Presentation.PlayerColors;
using System.Collections.ObjectModel;
using System.Globalization;
using BoardgameTracker.App.Diagnostics;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Application.Games.ArkNova.Settings;
using BoardgameTracker.Core.Games.ArkNova;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;

public partial class ArkNovaScoringViewModel : ObservableObject {
    private readonly ArkNovaScoringUseCase _scoringUseCase;
    private readonly ArkNovaHistoryCorrectionUseCase _historyCorrectionUseCase;
    private readonly IArkNovaSettingsStore _settingsStore;
    private readonly ArkNovaPhotoReviewFlow _photoReviewFlow;
    private readonly ILogger<ArkNovaScoringViewModel> _logger;

    public ArkNovaScoringViewModel(ArkNovaScoringUseCase scoringUseCase, ArkNovaHistoryCorrectionUseCase historyCorrectionUseCase, IArkNovaSettingsStore settingsStore, ArkNovaPhotoReviewFlow photoReviewFlow, ILogger<ArkNovaScoringViewModel> logger) {
        _scoringUseCase = scoringUseCase;
        _historyCorrectionUseCase = historyCorrectionUseCase;
        _settingsStore = settingsStore;
        _photoReviewFlow = photoReviewFlow;
        _logger = logger;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyPropertyChangedFor(nameof(IsScoringContentEnabled))]
    [NotifyPropertyChangedFor(nameof(CanComplete))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyPropertyChangedFor(nameof(IsScoringContentEnabled))]
    [NotifyPropertyChangedFor(nameof(CanComplete))]
    public partial bool IsSaving { get; set; }

    public bool IsIdle => !IsBusy && !IsSaving;
    public bool IsScoringContentEnabled => IsIdle && !IsSpecialCardPickerVisible && !IsPhotoSourceVisible && !IsPhotoReviewVisible;

    /// <summary>Keeps completion disabled after saving live scoring so a failed result navigation cannot trigger another write.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanComplete))]
    public partial bool IsCompletionSaved { get; private set; }
    public bool CanComplete => IsScoringContentEnabled && !IsCompletionSaved && Players.Count > 0 && Players.All(x => x.HasRequiredValues);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    [ObservableProperty]
    public partial Guid GameSessionId { get; private set; }

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string DateText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHistorical))]
    [NotifyPropertyChangedFor(nameof(IsLiveScoring))]
    [NotifyPropertyChangedFor(nameof(CompleteText))]
    [NotifyPropertyChangedFor(nameof(DeleteText))]
    public partial ArkNovaScoringMode Mode { get; private set; }
    public bool IsHistorical => Mode == ArkNovaScoringMode.HistoryCorrection;
    public bool IsLiveScoring => !IsHistorical;
    public string CompleteText => IsHistorical ? AppResources.SaveCorrection : AppResources.CompleteScoring;
    public string DeleteText => IsHistorical ? AppResources.DeleteGameSession : AppResources.Discard;

    public ArkNovaHistoryCorrectionDraft? Draft { get; private set; }
    public ObservableCollection<ArkNovaScoringPlayerViewModel> Players { get; } = [];

    private IReadOnlyList<ArkNovaSpecialCardData> _cardCatalog = [];
    public ObservableCollection<ArkNovaSpecialCardOptionViewModel> SpecialCardOptions { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsScoringContentEnabled))]
    [NotifyPropertyChangedFor(nameof(CanComplete))]
    public partial bool IsSpecialCardPickerVisible { get; private set; }

    [ObservableProperty]
    public partial Guid? SpecialCardTargetPlayerId { get; private set; }

    public string SpecialCardPickerTitle {
        get {
            ArkNovaScoringPlayerViewModel? player = SpecialCardTargetPlayerId is Guid playerId
                ? Players.FirstOrDefault(x => x.PlayerId == playerId)
                : null;

            return player is null
                ? AppResources.SpecialCards
                : string.Format(AppResources.SpecialCardPickerTitleFormat, player.Name);
        }
    }

    public async Task LoadAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        if (IsBusy)
            return;
        try {
            IsBusy = true;
            ErrorMessage = null;

            ArkNovaGameSessionResultData? data = await _scoringUseCase.LoadGameSessionResultAsync(gameSessionId, cancellationToken);
            if (data is null) {
                ErrorMessage = AppResources.ScoringNotFound;
                return;
            }

            if (data.Status == GameSessionStatus.Completed) {
                if (Draft?.Saved == true)
                    Draft = null;

                Draft ??= await _historyCorrectionUseCase.LoadCorrectionDraftAsync(gameSessionId, cancellationToken);
                Draft.RefreshCardCatalog(data.CardCatalog);
                data = Draft.Data with {
                    Players = Draft.Data.Players.OrderBy(p => p.Placement).ThenBy(p => p.Order).ToArray(),
                    ZooPlanNames = data.ZooPlanNames
                };
            }

            Mode = data.Status == GameSessionStatus.Completed ? ArkNovaScoringMode.HistoryCorrection : ArkNovaScoringMode.Live;
            ArkNovaSettings settings = _settingsStore.Get();
            GameSessionId = data.GameSessionId;
            IsCompletionSaved = false;
            GroupName = data.GroupName;
            DateText = data.StartedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
            _cardCatalog = data.CardCatalog;

            Players.Clear();
            foreach (ArkNovaGameSessionResultPlayerData player in data.Players) {
                ArkNovaSpecialCardData[] cards = data.SpecialCards
                    .Where(x => x.PlayerId == player.PlayerId)
                    .Select(x => data.CardCatalog.Single(card => card.Id == x.SpecialCardId))
                    .ToArray();
                Players.Add(new ArkNovaScoringPlayerViewModel(
                    player,
                    cards,
                    settings.ScoringDisplayMode,
                    settings.CaptureReputation, data.ZooPlanNames[player.ZooPlanNumber]));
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

    public void OpenSpecialCardPicker(Guid playerId) {
        if (!IsScoringContentEnabled || Players.All(x => x.PlayerId != playerId))
            return;

        SpecialCardTargetPlayerId = playerId;
        IsSpecialCardPickerVisible = true;
        OnPropertyChanged(nameof(SpecialCardPickerTitle));
        RefreshSpecialCardOptions();
    }

    public void CloseSpecialCardPicker() {
        IsSpecialCardPickerVisible = false;
        SpecialCardTargetPlayerId = null;
        SpecialCardOptions.Clear();
        OnPropertyChanged(nameof(SpecialCardPickerTitle));
    }

    public async Task AssignSpecialCardAsync(Guid playerId, Guid specialCardId, CancellationToken cancellationToken = default) {
        CloseSpecialCardPicker();
        if (IsHistorical) {
            Draft!.SetCard(playerId, specialCardId, true);
        } else {
            await _scoringUseCase.AssignSpecialCardAsync(GameSessionId, playerId, specialCardId, cancellationToken);
        }

        await LoadAsync(GameSessionId, cancellationToken);
    }

    public async Task RemoveSpecialCardAsync(Guid playerId, Guid specialCardId, CancellationToken cancellationToken = default) {
        CloseSpecialCardPicker();
        if (IsHistorical) {
            Draft!.SetCard(playerId, specialCardId, false);
        } else {
            await _scoringUseCase.RemoveSpecialCardAsync(GameSessionId, playerId, specialCardId, cancellationToken);
        }

        await LoadAsync(GameSessionId, cancellationToken);
    }

    public bool IsSpecialCardAssignedToOtherPlayer(Guid playerId, Guid specialCardId)
        => Players.Any(x => x.PlayerId != playerId && x.HasSpecialCard(specialCardId));

    private void RefreshSpecialCardOptions() {
        if (!IsSpecialCardPickerVisible || SpecialCardTargetPlayerId is not Guid targetPlayerId) {
            SpecialCardOptions.Clear();
            return;
        }

        SpecialCardOptions.Clear();
        foreach (ArkNovaSpecialCardData card in _cardCatalog) {
            bool assignedToTarget = Players.Single(x => x.PlayerId == targetPlayerId).HasSpecialCard(card.Id);
            bool assignedToOtherPlayer = IsSpecialCardAssignedToOtherPlayer(targetPlayerId, card.Id);
            if (card.IsArchived && !assignedToTarget)
                continue;
            SpecialCardOptions.Add(new ArkNovaSpecialCardOptionViewModel(card, assignedToTarget, assignedToOtherPlayer));
        }
    }

    /// <returns>True when scoring content can start navigation and acquires the busy guard; false while another operation or overlay blocks it.</returns>
    public bool TryBeginNavigation() {
        if (!IsScoringContentEnabled)
            return false;

        IsBusy = true;
        return true;
    }

    public void EndNavigation()
        => IsBusy = false;

    public async Task<ArkNovaGameSessionCompletionPlan?> PrepareCompletionAsync(CancellationToken cancellationToken = default) {
        if (Players.Count == 0 || Players.Any(x => !x.HasRequiredValues))
            return null;

        if (IsHistorical)
            return _historyCorrectionUseCase.CreateCorrectionCompletionPlan(Draft!);

        return await _scoringUseCase.PrepareCompletionAsync(GameSessionId, cancellationToken);
    }

    public async Task CompleteWithoutTieAsync(IReadOnlyDictionary<Guid, int> placements, CancellationToken cancellationToken = default)
        => await SaveCompletionAsync(placements, cancellationToken);

    private async Task SaveCompletionAsync(IReadOnlyDictionary<Guid, int> placements, CancellationToken cancellationToken) {
        if (IsHistorical) {
            await _historyCorrectionUseCase.SaveCorrectionAsync(Draft!, placements, cancellationToken);
            Draft = null;
            await LoadAsync(GameSessionId, cancellationToken);
        } else {
            await _scoringUseCase.CompleteAsync(GameSessionId, placements, DateTimeOffset.UtcNow, cancellationToken);
            IsCompletionSaved = true;
        }
    }

    /// <returns>True after deleting a historical session or discarding live scoring; false when busy or persistence fails.</returns>
    public async Task<bool> DiscardAsync(CancellationToken cancellationToken = default) {
        if (IsBusy)
            return false;

        try {
            IsBusy = true;
            ErrorMessage = null;

            if (IsHistorical) {
                await _historyCorrectionUseCase.DeleteCompletedGameSessionAsync(GameSessionId, cancellationToken);
            } else {
                await _scoringUseCase.DiscardAsync(GameSessionId, cancellationToken);
            }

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

public sealed class ArkNovaScoringPlayerViewModel {
    private readonly ArkNovaScoringDisplayMode _displayMode;

    public ArkNovaScoringPlayerViewModel(ArkNovaGameSessionResultPlayerData data, IReadOnlyList<ArkNovaSpecialCardData> specialCards, ArkNovaScoringDisplayMode displayMode, bool showReputation, string zooPlanName) {
        PlayerId = data.PlayerId;
        Name = data.Placement is int placement ? $"{placement}. {data.Name}" : data.Name;
        Color = data.Color;
        ZooPlanNumber = data.ZooPlanNumber;
        ZooPlanText = zooPlanName;
        Attractiveness = data.Attractiveness;
        Conservation = data.Conservation;
        Reputation = data.Reputation;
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
    public bool HasRequiredValues => Attractiveness is not null && Conservation is not null;
    public bool HasSpecialCards => SpecialCards.Count > 0;
    public Microsoft.Maui.Graphics.Color PlayerTextColor => PlayerColorPresentation.GetText(Color);
    public string ColorText => PlayerColorPresentation.GetName(Color);
    public Microsoft.Maui.Graphics.Color Tint => PlayerColorPresentation.GetBackground(Color);
    public string ZooPlanText { get; }
    public string Subtitle => $"{ColorText} · {ZooPlanText}";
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
    public string NameWithScore => Score is int score ? string.Format(AppResources.ScoreNameFormat, Name, score) : Name;

    internal bool HasSpecialCard(Guid specialCardId)
        => SpecialCards.Any(card => card.Id == specialCardId);
}

public sealed class ArkNovaSpecialCardOptionViewModel(ArkNovaSpecialCardData card, bool isAssignedToTarget, bool isAssignedToOtherPlayer) {
    public ArkNovaSpecialCardData Card { get; } = card;
    public string Name => Card.Name;
    public bool IsAssignedToTarget { get; } = isAssignedToTarget;
    public bool IsAssignedToOtherPlayer { get; } = isAssignedToOtherPlayer;
    public string StatusText => Card.IsArchived ? $"{AppResources.SpecialCardAssignedHere} · {AppResources.Archived}"
        : IsAssignedToTarget ? AppResources.SpecialCardAssignedHere
        : IsAssignedToOtherPlayer ? AppResources.SpecialCardAlreadyAssigned
        : AppResources.SpecialCardAvailable;
}

public enum ArkNovaScoringMode {
    Live,
    HistoryCorrection
}
