using BoardgameTracker.Core.Names;
using BoardgameTracker.Core.Players;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games;
using BoardgameTracker.Application.Games.ManualGames;
using BoardgameTracker.Core.Games.ManualGames;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ManualGames.Features.Settings;

/// <summary>
/// 1. Initialize a new game draft or load existing settings once so modal choices preserve edits.
/// 2. Edit capture options in memory; enablement is an independent immediate preference write.
/// 3. Save the configuration or delete only after the Page's explicit confirmation and the
///    Application's session check. Freeze completed writes and retry departure without writing again.
/// </summary>
public partial class ManualGameEditorViewModel : ObservableObject {
    private readonly ManualGameQuery _manualGameQuery;
    private readonly ManualGameUseCase _manualGameUseCase;
    private readonly SetGameEnabledUseCase _setGameEnabledUseCase;
    private readonly INavigationService _navigationService;
    private readonly ILogger<ManualGameEditorViewModel> _logger;

    private readonly BoardgameTracker.App.LiveGames.LiveGameCoordinator? _liveGames;

    public ManualGameEditorViewModel(ManualGameQuery manualGameQuery, ManualGameUseCase manualGameUseCase, SetGameEnabledUseCase setGameEnabledUseCase, INavigationService navigationService, ILogger<ManualGameEditorViewModel> logger,
        BoardgameTracker.App.LiveGames.LiveGameCoordinator? liveGames = null) {
        _manualGameQuery = manualGameQuery;
        _liveGames = liveGames;
        _manualGameUseCase = manualGameUseCase;
        _setGameEnabledUseCase = setGameEnabledUseCase;
        _navigationService = navigationService;
        _logger = logger;
    }

    private Guid? _gameId;
    private string? _gameKey;

    /// <summary>Successful initialization must survive modal dismissal without overwriting unsaved settings.</summary>
    private bool _isInitialLoadCompleted;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanEdit))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(GoBackCommand))]
    public partial bool IsBusy { get; private set; }
    private bool IsNotBusy => !IsBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanEdit))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(GoBackCommand))]
    public partial bool IsModalDialogOpen { get; set; }

    /// <summary>A completed save or deletion freezes the editor; departure retries must never repeat the write.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit), nameof(CanDelete), nameof(SaveText))]
    public partial bool IsSaveCompleted { get; private set; }

    public bool CanInteract => IsNotBusy && !IsModalDialogOpen;
    public bool CanEdit => _isInitialLoadCompleted && CanInteract && !IsSaveCompleted;
    private bool CanSave => _isInitialLoadCompleted && CanInteract;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(HeaderBadge), nameof(CanDelete))]
    public partial bool IsEditing { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    [ObservableProperty]
    public partial string GameName { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeaderBadge))]
    public partial string BadgeText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MinimumPlayers { get; set; } = "1";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MinimumColors), nameof(HasTooFewColors), nameof(ColorHint))]
    public partial string MaximumPlayers { get; set; } = "4";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResultModeText), nameof(PointsChoices), nameof(ShowTies), nameof(ShowPointsResult))]
    public partial ManualResultMode ResultMode { get; set; } = ManualResultMode.Placements;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PointsModeText), nameof(ShowNegativePoints), nameof(ShowPointsResult))]
    public partial ManualPointsMode PointsMode { get; set; } = ManualPointsMode.PerPlayer;

    [ObservableProperty]
    public partial bool AllowNegativePoints { get; set; } = true;

    [ObservableProperty]
    public partial bool AllowTies { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PointsResultModeText))]
    public partial ManualPointsResultMode PointsResultMode { get; set; } = ManualPointsResultMode.Highest;

    public bool ShowNegativePoints => PointsMode != ManualPointsMode.None;
    public bool ShowTies => ResultMode is ManualResultMode.Winner or ManualResultMode.Placements;
    public bool ShowPointsResult => ShowTies && PointsMode == ManualPointsMode.PerPlayer;

    partial void OnResultModeChanged(ManualResultMode value) {
        if (value != ManualResultMode.Cooperative && PointsMode == ManualPointsMode.Shared)
            PointsMode = ManualPointsMode.PerPlayer;
    }

    [ObservableProperty]
    public partial bool CapturePlayerOrder { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTooFewColors))]
    public partial bool CapturePlayerColors { get; set; }

    /// <summary>The editor starts with the stored palette or the full catalog. Only Save writes it to the game.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ColorCount), nameof(HasTooFewColors))]
    public partial IReadOnlyList<PlayerColor> AllowedColors { get; private set; } = Enum.GetValues<PlayerColor>();

    public int MinimumColors => int.TryParse(MaximumPlayers, out int max) && max is >= 1 and <= 12 ? max : 1;
    public bool HasTooFewColors => CapturePlayerColors && AllowedColors.Count < MinimumColors;
    public string ColorHint => string.Format(AppResources.ManualColorMinimum, MinimumColors);
    public string ColorCount => FormatColorCount(AllowedColors.Count);

    public static string FormatColorCount(int count)
        => string.Format(AppResources.ManualColorCount, count, Enum.GetValues<PlayerColor>().Length);

    public void ApplyColors(IEnumerable<PlayerColor> selection) {
        PlayerColor[] colors = Enum.GetValues<PlayerColor>().Intersect(selection).ToArray();
        if (CanEdit && colors.Length >= MinimumColors)
            AllowedColors = colors;
    }

    [ObservableProperty]
    public partial bool IsEnabled { get; private set; } = true;

    [ObservableProperty]
    public partial bool IsEnablementLocked { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDelete))]
    public partial bool HasGameSessions { get; private set; }
    public bool CanDelete => _isInitialLoadCompleted && IsEditing && !HasGameSessions && !IsSaveCompleted;

    public string? DeletionWarning { get; private set; }

    #region Localized UI Text

    public string Title => IsEditing ? AppResources.Settings : AppResources.CreateManualGame;
    public string HeaderBadge => IsEditing ? BadgeText : string.Empty;
    public string SaveText => IsSaveCompleted ? AppResources.Done : AppResources.Save;
    public string ResultModeText => ResultChoices[(int)ResultMode];
    public string PointsModeText => PointsChoices[(int)PointsMode];
    public string PointsResultModeText => PointsResultChoices[(int)PointsResultMode];
    public IReadOnlyList<string> ResultChoices => [AppResources.ManualRecordOnly, AppResources.ManualCooperative, AppResources.ManualWinner, AppResources.ManualPlacements];
    public IReadOnlyList<string> PointsChoices => ResultMode == ManualResultMode.Cooperative
        ? [AppResources.ManualNoPoints, AppResources.ManualPerPlayerPoints, AppResources.ManualSharedPoints]
        : [AppResources.ManualNoPoints, AppResources.ManualPerPlayerPoints];
    public IReadOnlyList<string> PointsResultChoices => [AppResources.ManualResult, AppResources.HighestPointsWin, AppResources.LowestPointsWin];

    #endregion

    public async Task LoadAsync(string? gameKey, CancellationToken cancellationToken = default) {
        if (_isInitialLoadCompleted || IsBusy)
            return;
        if (gameKey == null) {
            CompleteInitialization();
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        try {
            ManualGameDetails details = await _manualGameQuery.GetEditDetailsAsync(gameKey, cancellationToken)
                ?? throw new ManualGameValidationException(ManualGameError.NotFound);

            _gameId = details.Configuration.GameId;
            _gameKey = details.Configuration.Game.Key;
            IsEditing = true;
            GameName = details.Configuration.Game.Name;
            BadgeText = details.Configuration.Game.BadgeText;
            MinimumPlayers = details.Configuration.Game.MinPlayers.ToString();
            MaximumPlayers = details.Configuration.Game.MaxPlayers.ToString();

            ResultMode = details.Configuration.ResultMode;
            PointsMode = details.Configuration.PointsMode;
            AllowNegativePoints = details.Configuration.AllowNegativePoints;
            AllowTies = details.Configuration.AllowTies;
            PointsResultMode = details.Configuration.PointsResultMode;
            CapturePlayerOrder = details.Configuration.CapturePlayerOrder;
            CapturePlayerColors = details.Configuration.CapturePlayerColors;

            AllowedColors = details.Configuration.AllowedColors;
            HasGameSessions = details.HasGameSessions;

            IsEnabled = details.IsEnabled;
            IsEnablementLocked = details.HasOpenGameSessions;

            CompleteInitialization();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load manual game settings.");
            ErrorMessage = AppResources.ManualLoadFailed;
        } finally {
            IsBusy = false;
        }
    }

    private void CompleteInitialization() {
        _isInitialLoadCompleted = true;
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanDelete));
        SaveCommand.NotifyCanExecuteChanged();
    }

    /// <returns>True when saving and departure succeed; a navigation retry skips the completed write.</returns>
    [RelayCommand(CanExecute = nameof(CanSave))]
    public async Task<bool> SaveAsync(CancellationToken cancellationToken = default) {
        if (!CanSave)
            return false;

        IsBusy = true;
        ErrorMessage = null;

        try {
            if (!IsSaveCompleted) {
                if (string.IsNullOrWhiteSpace(GameName) || GameName.Trim().Length > EntityName.MaximumLength || string.IsNullOrWhiteSpace(BadgeText)
                    || !int.TryParse(MinimumPlayers, out int min) || !int.TryParse(MaximumPlayers, out int max)
                    || min < 1 || max < min || max > 12) {
                    ErrorMessage = AppResources.ManualFieldsInvalid;
                    return false;
                }

                if (HasTooFewColors)
                    return false;

                ManualGameOptions options = new(ResultMode, PointsMode, AllowNegativePoints, AllowTies,
                    PointsResultMode, CapturePlayerOrder, CapturePlayerColors, AllowedColors);
                _gameId = await _manualGameUseCase.SaveAsync(new(_gameId, GameName, BadgeText, min, max, options), cancellationToken);
                IsSaveCompleted = true;
                if (_liveGames != null)
                    await _liveGames.RefreshAsync();
            }

            return await NavigateFromEditorAsync();
        } catch (ManualGameValidationException exception) {
            ErrorMessage = ValidationMessage(exception.Error);
            return false;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not save manual game.");
            ErrorMessage = AppResources.ManualSaveFailed;
            return false;
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanInteract))]
    private async Task GoBackAsync() {
        if (!CanInteract)
            return;

        IsBusy = true;
        ErrorMessage = null;

        try {
            await NavigateFromEditorAsync();
        } finally {
            IsBusy = false;
        }
    }

    private async Task<bool> NavigateFromEditorAsync() {
        try {
            await _navigationService.GoBackAsync();
            return true;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not leave manual game settings.");
            ErrorMessage = AppResources.NavigationFailed;
            return false;
        }
    }

    public async Task SetEnabledAsync(bool isEnabled, CancellationToken cancellationToken = default) {
        if (!CanEdit || _gameKey == null || IsEnabled == isEnabled)
            return;

        IsBusy = true;
        ErrorMessage = null;

        try {
            GameEnablement state = await _setGameEnabledUseCase.SetEnabledAsync(_gameKey, isEnabled, cancellationToken);
            IsEnabled = state.IsEnabled;
            IsEnablementLocked = state.HasOpenGameSessions;
        } catch (GameEnablementBlockedException) {
            IsEnabled = true;
            IsEnablementLocked = true;
            ErrorMessage = AppResources.GameDisableBlocked;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not change manual game enablement.");
            ErrorMessage = AppResources.GameActivationSaveFailed;
        } finally {
            OnPropertyChanged(nameof(IsEnabled));
            IsBusy = false;
        }
    }

    /// <returns>True when refreshed data allows deletion; false when unavailable, busy, blocked by sessions, or the check fails.</returns>
    public async Task<bool> RefreshDeleteEligibilityAsync(CancellationToken cancellationToken = default) {
        if (!CanEdit || _gameKey == null)
            return false;

        IsBusy = true;
        ErrorMessage = null;

        try {
            ManualGameDetails? details = await _manualGameQuery.GetEditDetailsAsync(_gameKey, cancellationToken);
            if (details == null)
                return false;
            HasGameSessions = details.HasGameSessions;
            return CanDelete;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not check manual game deletion.");
            ErrorMessage = AppResources.ManualDeleteFailed;
            return false;
        } finally {
            IsBusy = false;
        }
    }

    /// <returns>True after deletion, including a preference-cleanup warning; false when blocked, invalid or deletion fails.</returns>
    public async Task<bool> DeleteAsync(CancellationToken cancellationToken = default) {
        if (!CanEdit || !CanDelete || _gameId is not Guid id)
            return false;

        IsBusy = true;
        ErrorMessage = null;
        DeletionWarning = null;

        try {
            await _manualGameUseCase.DeleteAsync(id, cancellationToken);
            IsSaveCompleted = true;
            return true;
        } catch (ManualGamePreferenceCleanupException exception) {
            _logger.LogWarning(exception, "Manual game {GameId} was deleted, but visibility cleanup failed.", exception.GameId);
            DeletionWarning = AppResources.ManualPreferenceCleanupFailed;
            IsSaveCompleted = true;
            return true;
        } catch (ManualGameValidationException exception) {
            if (exception.Error == ManualGameError.HasSessions)
                HasGameSessions = true;
            ErrorMessage = ValidationMessage(exception.Error);
            return false;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not delete manual game.");
            ErrorMessage = AppResources.ManualDeleteFailed;
            return false;
        } finally {
            IsBusy = false;
        }
    }

    public void ReportDialogFailure(Exception exception) {
        _logger.LogError(exception, "Could not present manual game settings dialog.");
        ErrorMessage = AppResources.NavigationFailed;
    }

    private static string ValidationMessage(ManualGameError error)
        => error switch {
            ManualGameError.DuplicateName => AppResources.ManualDuplicateName,
            ManualGameError.MaximumLocked => AppResources.ManualMaximumLocked,
            ManualGameError.AssignedGroups => AppResources.ManualAssignedGroups,
            ManualGameError.HasSessions => AppResources.ManualDeleteBlocked,
            ManualGameError.BadgeTooLong => AppResources.ManualBadgeTooLong,
            _ => AppResources.ManualLoadFailed
        };
}
