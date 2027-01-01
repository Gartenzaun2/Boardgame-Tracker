using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.History;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Application.Games.ArkNova.Settings;
using BoardgameTracker.Core.Games.ArkNova;
using CommunityToolkit.Mvvm.ComponentModel;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Core.Players;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;

public partial class ArkNovaPlayerScoringViewModel : ObservableObject {
    private readonly ArkNovaScoringQuery _scoringQuery;
    private readonly ArkNovaScoringUseCase _scoringUseCase;
    private readonly IArkNovaSettingsStore _settingsStore;
    private readonly ILogger<ArkNovaPlayerScoringViewModel> _logger;

    public ArkNovaPlayerScoringViewModel(ArkNovaScoringQuery scoringQuery, ArkNovaScoringUseCase scoringUseCase, IArkNovaSettingsStore settingsStore, ILogger<ArkNovaPlayerScoringViewModel> logger) {
        _scoringQuery = scoringQuery;
        _scoringUseCase = scoringUseCase;
        _settingsStore = settingsStore;
        _logger = logger;
    }

    // MAUI Slider bounds require double values, including when supplied through x:Static.
    public const double ReputationMinimum = ArkNovaScoringRules.MinimumReputation;
    public const double ReputationMaximum = ArkNovaScoringRules.MaximumReputation;

    public ArkNovaHistoryCorrectionDraft? Draft { get; set; }

    /// <summary>Identifies the newest scheduled autosave. Only that operation may clear the field during cleanup.</summary>
    private CancellationTokenSource? _autosaveCancellation;

    /// <summary>Lets the final flush wait for an active write while cancelling only queued or debounced work.</summary>
    private readonly SemaphoreSlim _saveGate = new(1, 1);

    /// <summary>Suppresses autosave while loading populates the score inputs.</summary>
    private bool _isLoading;

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial Guid GameSessionId { get; private set; }

    [ObservableProperty]
    public partial Guid PlayerId { get; private set; }

    [ObservableProperty]
    public partial string DurationText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Name { get; private set; } = string.Empty;

    private static readonly NumberWheelRange AttractivenessRange = new(ArkNovaScoringRules.MinimumAttractiveness, ArkNovaScoringRules.MaximumAttractiveness);
    private static readonly NumberWheelRange ConservationRange = new(ArkNovaScoringRules.MinimumConservation, ArkNovaScoringRules.MaximumConservation);
    private static readonly NumberWheelRange ReputationRange = new(ArkNovaScoringRules.MinimumReputation, ArkNovaScoringRules.MaximumReputation);

    [ObservableProperty]
    public partial string AttractivenessText { get; set; } = string.Empty;
    public int? AttractivenessValue {
        get => ParseWheelValue(AttractivenessText, AttractivenessRange);
        set => AttractivenessText = value?.ToString() ?? string.Empty;
    }

    public bool IsAttractivenessSuggested => string.IsNullOrWhiteSpace(AttractivenessText);
    public string AttractivenessRangeText => $"{AttractivenessRange.Minimum}–{AttractivenessRange.Maximum}";
    public string AttractivenessSuggestion => AttractivenessRange.DisplayedValue(null).ToString();

    [ObservableProperty]
    public partial string ConservationText { get; set; } = string.Empty;
    public int? ConservationValue {
        get => ParseWheelValue(ConservationText, ConservationRange);
        set => ConservationText = value?.ToString() ?? string.Empty;
    }

    public bool IsConservationSuggested => string.IsNullOrWhiteSpace(ConservationText);
    public string ConservationRangeText => $"{ConservationRange.Minimum}–{ConservationRange.Maximum}";
    public string ConservationSuggestion => ConservationRange.DisplayedValue(null).ToString();

    [ObservableProperty]
    public partial string ReputationText { get; set; } = string.Empty;
    public int? ReputationValue {
        get => ParseWheelValue(ReputationText, ReputationRange);
        set => ReputationText = value?.ToString() ?? string.Empty;
    }

    public bool IsReputationSuggested => string.IsNullOrWhiteSpace(ReputationText);
    public string ReputationRangeText => $"{ReputationRange.Minimum}–{ReputationRange.Maximum}";
    public string ReputationSuggestion => ReputationRange.DisplayedValue(null).ToString();
    public double ReputationSliderValue {
        get => ReputationRange.DisplayedValue(ReputationValue);
        set => ReputationValue = (int)Math.Round(value, MidpointRounding.AwayFromZero);
    }

    [ObservableProperty]
    public partial bool IsReputationVisible { get; private set; }

    private ArkNovaScoringDisplayMode _displayMode;

    [ObservableProperty]
    public partial string ScoreText { get; private set; } = "–";
    public string ScoreTitle => IsAttractivenessSuggested || IsConservationSuggested
        ? AppResources.ScorePreview : AppResources.CalculatedPoints;

    [ObservableProperty]
    public partial string? ValidationMessage { get; private set; }

    public bool IsValid => TryReadValues(out _, out _, out _);

    public async Task LoadAsync(Guid gameSessionId, Guid playerId, CancellationToken cancellationToken = default) {
        _isLoading = true;
        try {
            ArkNovaGameSessionPlayer? anSessionPlayer;
            // The correction already owns the session snapshot. Live entry loads the same
            // header context with the player so neither path needs a second session read.
            if (Draft == null) {
                ArkNovaScoringPlayer data = await _scoringQuery.FindSessionPlayerAsync(gameSessionId, playerId, cancellationToken)
                    ?? throw new InvalidOperationException("The scoring player does not exist.");
                anSessionPlayer = data.SessionPlayer;
                GroupName = data.GroupName;
                DurationText = GameSessionDurationText.Scoring(data.Timing);
            } else {
                anSessionPlayer = Draft.Data.Players.SingleOrDefault(candidate => candidate.PlayerId == playerId);
                GroupName = Draft.Data.GameSession.Group.Name;
                DurationText = GameSessionDurationText.Scoring(Draft.Data.GameSession.GetTiming());
            }
            if (anSessionPlayer == null)
                throw new InvalidOperationException("The scoring player does not exist.");

            ArkNovaSettings settings = _settingsStore.Get();
            _displayMode = settings.ScoringDisplayMode;
            GameSessionId = gameSessionId;
            PlayerId = playerId;
            Name = anSessionPlayer.SessionPlayer.Player.Name;
            AttractivenessText = anSessionPlayer.Attractiveness?.ToString() ?? string.Empty;
            ConservationText = anSessionPlayer.Conservation?.ToString() ?? string.Empty;
            ReputationText = anSessionPlayer.Reputation?.ToString() ?? string.Empty;
            IsReputationVisible = settings.CaptureReputation;
            RefreshCalculatedScore();
        } finally {
            _isLoading = false;
        }
    }

    public void ConfirmSuggestedValues() {
        if (IsAttractivenessSuggested)
            AttractivenessValue = AttractivenessRange.DisplayedValue(null);
        if (IsConservationSuggested)
            ConservationValue = ConservationRange.DisplayedValue(null);
    }

    partial void OnAttractivenessTextChanged(string value) {
        OnPropertyChanged(nameof(AttractivenessValue));
        OnPropertyChanged(nameof(IsAttractivenessSuggested));
        OnPropertyChanged(nameof(ScoreTitle));
        ScheduleAutosave();
    }

    partial void OnConservationTextChanged(string value) {
        OnPropertyChanged(nameof(ConservationValue));
        OnPropertyChanged(nameof(IsConservationSuggested));
        OnPropertyChanged(nameof(ScoreTitle));
        ScheduleAutosave();
    }

    partial void OnReputationTextChanged(string value) {
        OnPropertyChanged(nameof(ReputationValue));
        OnPropertyChanged(nameof(ReputationSliderValue));
        OnPropertyChanged(nameof(IsReputationSuggested));
        ScheduleAutosave();
    }

    /// <summary>Stops pending autosaves and validates the latest input for a live write or an in-memory history correction.</summary>
    /// <remarks>
    /// An edit can cancel the delay or the wait for the save gate. Once an autosave enters the gate,
    /// it writes with <c>CancellationToken.None</c>. The flush waits its turn and reads the fields
    /// inside the gate, using the caller's token for both waiting and persistence.
    /// Invalid input sets the validation message and leaves the stored values unchanged.
    /// </remarks>
    /// <example>
    /// A is writing when edit B starts its delay. Leaving the form cancels B's delay, lets A finish
    /// and flushes the current fields. A cannot finish later and overwrite the final edit.
    /// </example>
    public async Task FlushAsync(CancellationToken cancellationToken = default) {
        _autosaveCancellation?.Cancel();
        IsBusy = true;
        try {
            await SaveValuesAsync(cancellationToken, cancellationToken);
        } finally {
            IsBusy = false;
        }
    }

    private async Task SaveValuesAsync(CancellationToken waitToken, CancellationToken saveToken) {
        await _saveGate.WaitAsync(waitToken);
        try {
            if (!TryReadValues(out int? attractiveness, out int? conservation, out int? reputation))
                return;

            if (Draft != null)
                Draft.SetScore(PlayerId, attractiveness, conservation, reputation);
            else
                await _scoringUseCase.SavePlayerScoreAsync(GameSessionId, PlayerId, attractiveness, conservation, reputation, saveToken);
        } finally {
            _saveGate.Release();
        }
    }

    /// <summary>Tracks the latest debounced edit. Loading values must leave this task completed.</summary>
    internal Task PendingAutosave { get; private set; } = Task.CompletedTask;

    private void ScheduleAutosave() {
        if (_isLoading || GameSessionId == Guid.Empty)
            return;

        RefreshCalculatedScore();
        if (Draft != null)
            return;

        _autosaveCancellation?.Cancel();
        CancellationTokenSource autosaveCancellation = new();
        _autosaveCancellation = autosaveCancellation;
        PendingAutosave = AutosaveAfterDelayAsync(autosaveCancellation);
    }

    private async Task AutosaveAfterDelayAsync(CancellationTokenSource autosaveCancellation) {
        try {
            await Task.Delay(450, autosaveCancellation.Token);
            await SaveValuesAsync(autosaveCancellation.Token, CancellationToken.None);
        } catch (OperationCanceledException) when (autosaveCancellation.IsCancellationRequested) {
            // A newer edit or final flush replaces this queued/debounced autosave.
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not autosave Ark Nova player scoring.");
            ValidationMessage = AppResources.CorrectionFailed;
        } finally {
            if (ReferenceEquals(_autosaveCancellation, autosaveCancellation))
                _autosaveCancellation = null;
            autosaveCancellation.Dispose();
        }
    }

    private bool TryReadValues(out int? attractiveness, out int? conservation, out int? reputation) {
        ValidationMessage = null;
        attractiveness = ParseOptional(AttractivenessText);
        conservation = ParseOptional(ConservationText);
        reputation = IsReputationVisible || Draft != null ? ParseOptional(ReputationText) : null;

        if ((!string.IsNullOrWhiteSpace(AttractivenessText) && attractiveness == null)
            || attractiveness is < 0 or > 113) {
            ValidationMessage = AppResources.AttractivenessValidation;
            return false;
        }
        if ((!string.IsNullOrWhiteSpace(ConservationText) && conservation == null)
            || conservation is < 0 or > 41) {
            ValidationMessage = AppResources.ConservationValidation;
            return false;
        }
        if (IsReputationVisible
            && ((!string.IsNullOrWhiteSpace(ReputationText) && reputation == null)
                || reputation is < 1 or > 15)) {
            ValidationMessage = AppResources.ReputationValidation;
            return false;
        }
        if (Draft != null && (attractiveness == null || conservation == null)) {
            ValidationMessage = AppResources.CorrectionInvalid;
            return false;
        }
        return true;
    }

    private void RefreshCalculatedScore() {
        int? attractiveness = IsAttractivenessSuggested ? AttractivenessRange.DisplayedValue(null) : AttractivenessValue;
        int? conservation = IsConservationSuggested ? ConservationRange.DisplayedValue(null) : ConservationValue;
        if (attractiveness is >= 0 and <= 113 && conservation is >= 0 and <= 41) {
            int score = _displayMode == ArkNovaScoringDisplayMode.Old
                ? ArkNovaScoringRules.CalculateOldScore(attractiveness.Value, conservation.Value)
                : ArkNovaScoringRules.CalculateNewScore(attractiveness.Value, conservation.Value);
            ScoreText = score.ToString();
        } else {
            ScoreText = "–";
        }
    }

    private static int? ParseWheelValue(string text, NumberWheelRange range) {
        int? value = ParseOptional(text);
        return value >= range.Minimum && value <= range.Maximum ? value : null;
    }

    private static int? ParseOptional(string? text) {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        return int.TryParse(text, out int value) ? value : null;
    }
}
