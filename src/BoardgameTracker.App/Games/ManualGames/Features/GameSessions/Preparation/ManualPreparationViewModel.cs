using BoardgameTracker.Core.Games.ManualGames;
using System.Collections.ObjectModel;
using System.Globalization;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using BoardgameTracker.App.Presentation.PlayerColors;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Preparation;

public partial class ManualPreparationViewModel : ObservableObject {
    private readonly ManualPreparationQuery _preparationQuery;
    private readonly StartManualGameSessionUseCase _startGameSessionUseCase;
    private readonly ILogger<ManualPreparationViewModel> _logger;

    public ManualPreparationViewModel(ManualPreparationQuery preparationQuery, StartManualGameSessionUseCase startGameSessionUseCase, ILogger<ManualPreparationViewModel> logger) {
        _preparationQuery = preparationQuery;
        _startGameSessionUseCase = startGameSessionUseCase;
        _logger = logger;
    }

    private ManualPreparationData? _data;
    private ManualParticipantViewModel? _colorTarget;
    /// <summary>Keeps the started session ID so retrying navigation cannot create another session.</summary>
    private Guid? _startedSessionId;
    public ObservableCollection<ManualParticipantViewModel> Players { get; } = [];
    public ObservableCollection<ManualColorOption> ColorOptions { get; } = [];
    public string GameKey => _data?.GameKey ?? string.Empty;
    [ObservableProperty]
    public partial string GameName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string BadgeText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string LastSessionText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool LastSessionHasWinners { get; private set; }

    [ObservableProperty]
    public partial bool CapturePlayerOrder { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanStart))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanStart))]
    public partial ManualPreparationSubdialog ActiveSubdialog { get; private set; }

    [ObservableProperty]
    public partial string ColorPickerTitle { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool CanInteract => !IsBusy && ActiveSubdialog == ManualPreparationSubdialog.None;
    public bool CanStart {
        get {
            if (_data is null || !CanInteract || Players.Count != _data.Players.Count)
                return false;
            if (!_data.CapturePlayerColors)
                return true;

            bool allColorsAreValid = Players.All(player => player.Color is PlayerColor color && Enum.IsDefined(color));
            return allColorsAreValid && Players.Select(player => player.Color).Distinct().Count() == Players.Count;
        }
    }

    public async Task LoadAsync(string gameKey, Guid groupId, CancellationToken cancellationToken = default) {
        if (_data is not null || IsBusy)
            return;
        IsBusy = true;
        ErrorMessage = null;
        try {
            ManualPreparationData data = await _preparationQuery.GetAsync(gameKey, groupId, cancellationToken);
            GameName = data.GameName;
            BadgeText = data.BadgeText;
            GroupName = data.GroupName;
            CapturePlayerOrder = data.CapturePlayerOrder;
            LastSessionText = FormatLastSession(data.LastSession);
            LastSessionHasWinners = HasWinnerResult(data.LastSession);
            ManualPreparationPlayer[] ordered = data.CapturePlayerOrder ? data.Players.OrderBy(player => player.DefaultOrder).ToArray()
                : data.Players.OrderBy(player => player.Name, StringComparer.CurrentCulture).ToArray();
            Dictionary<Guid, PlayerColor> assigned = [];
            HashSet<PlayerColor> used = [];
            if (data.CapturePlayerColors) {
                // Reserve all existing valid defaults before filling gaps so later players retain their colors.
                foreach (ManualPreparationPlayer player in ordered)
                    if (player.DefaultColor is PlayerColor color && Enum.IsDefined(color) && used.Add(color))
                        assigned[player.PlayerId] = color;
                foreach (ManualPreparationPlayer player in ordered.Where(player => !assigned.ContainsKey(player.PlayerId))) {
                    PlayerColor color = Enum.GetValues<PlayerColor>().First(color => !used.Contains(color));
                    assigned[player.PlayerId] = color;
                    used.Add(color);
                }
            }
            Players.Clear();
            foreach (ManualPreparationPlayer player in ordered)
                Players.Add(new(player.PlayerId, player.Name) {
                    Color = data.CapturePlayerColors ? assigned[player.PlayerId] : null,
                    CanChooseColor = data.CapturePlayerColors
                });
            _data = data;
            RefreshPositionsAndMoveAvailability();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load manual session preparation.");
            ErrorMessage = AppResources.ManualPreparationInvalid;
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void MoveUp(ManualParticipantViewModel player)
        => Move(player, -1);

    [RelayCommand]
    private void MoveDown(ManualParticipantViewModel player)
        => Move(player, 1);

    public void Move(ManualParticipantViewModel player, int direction) {
        if (!CanInteract || !CapturePlayerOrder || !Players.Contains(player))
            return;
        int source = Players.IndexOf(player);
        int target = source + direction;
        if (target >= 0 && target < Players.Count)
            ReplacePlayers(StartingPlayerRotation.MovePlayer(Players.ToArray(), source, target));
    }

    [RelayCommand]
    public void RotateOrder() {
        if (CanInteract && CapturePlayerOrder && Players.Count > 1)
            ReplacePlayers(StartingPlayerRotation.RotateToStart(Players.ToArray(), 1));
    }

    [RelayCommand]
    public void RotateRandom(Random? random = null) {
        if (!CanInteract || !CapturePlayerOrder || Players.Count < 2)
            return;

        int startIndex = (random ?? Random.Shared).Next(Players.Count);
        ReplacePlayers(StartingPlayerRotation.RotateToStart(Players.ToArray(), startIndex));
    }

    private void ReplacePlayers(IReadOnlyList<ManualParticipantViewModel> players) {
        Players.Clear();
        foreach (ManualParticipantViewModel player in players)
            Players.Add(player);
        RefreshPositionsAndMoveAvailability();
    }

    private void RefreshPositionsAndMoveAvailability() {
        for (int index = 0; index < Players.Count; index++) {
            Players[index].Position = CapturePlayerOrder ? index + 1 : null;
            Players[index].CanMoveUp = CapturePlayerOrder && index > 0;
            Players[index].CanMoveDown = CapturePlayerOrder && index < Players.Count - 1;
        }
        OnPropertyChanged(nameof(CanStart));
    }

    [RelayCommand]
    public void OpenColorPicker(ManualParticipantViewModel player) {
        if (!CanInteract || !Players.Contains(player) || !player.CanChooseColor)
            return;
        _colorTarget = player;
        ColorPickerTitle = string.Format(AppResources.SetColorForGameFormat, GameName) + " · " + player.Name;
        ColorOptions.Clear();
        foreach (PlayerColor color in Enum.GetValues<PlayerColor>())
            ColorOptions.Add(new(color, PlayerColorPresentation.GetName(color), PlayerColorPresentation.GetBackground(color),
                PlayerColorPresentation.GetText(color), color == player.Color));
        ActiveSubdialog = ManualPreparationSubdialog.SelectColor;
    }

    [RelayCommand]
    private void ChooseColor(ManualColorOption option) {
        if (option is not null && ColorOptions.Contains(option))
            SelectColor(option.Color);
    }

    public void SelectColor(PlayerColor color) {
        if (IsBusy || _colorTarget is null || ActiveSubdialog != ManualPreparationSubdialog.SelectColor || !Enum.IsDefined(color))
            return;
        ManualParticipantViewModel? owner = Players.FirstOrDefault(player => player != _colorTarget && player.Color == color);
        PlayerColor? previous = _colorTarget.Color;
        _colorTarget.Color = color;
        if (owner is not null)
            owner.Color = previous;
        CloseColorPicker();
        OnPropertyChanged(nameof(CanStart));
    }

    [RelayCommand]
    public void CloseColorPicker() {
        _colorTarget = null;
        ActiveSubdialog = ManualPreparationSubdialog.None;
    }

    public async Task<Guid?> StartAsync(CancellationToken cancellationToken = default) {
        if (!CanStart || _data is null)
            return null;
        if (_startedSessionId is not null)
            return _startedSessionId;
        IsBusy = true;
        ErrorMessage = null;
        try {
            _startedSessionId = await _startGameSessionUseCase.StartAsync(new(GameKey, _data.GroupId, DateTimeOffset.UtcNow,
                Players.Select(player => new ManualStartingPlayer(player.PlayerId, player.Position, player.Color)).ToArray()), cancellationToken);
            return _startedSessionId;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not start manual session.");
            ErrorMessage = AppResources.ManualPreparationInvalid;
            return null;
        } finally {
            IsBusy = false;
        }
    }

    public static string FormatLastSession(ManualLastSession? session) {
        if (session is null)
            return AppResources.NoPreviousGameSession;
        string date = session.StartedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
        IReadOnlyList<ManualLastPlayer> players = session.Players;
        if (players.Count > 0 && players.All(player => player.Placement.HasValue)
            && (session.ResultMode == ManualResultMode.Placements || players.Any(player => player.Placement > 1)))
            return date + " · " + string.Join(" · ", players.OrderBy(player => player.Placement).ThenBy(player => player.Name)
                .Select(player => player.Placement + ". " + player.Name));
        if (players.Any(player => player.Placement == 1))
            return date + " · " + string.Join(" · ", players.Where(player => player.Placement == 1).Select(player => player.Name));
        if (session.CooperativeWon is bool won) {
            string outcome = won ? AppResources.ManualTogetherWon : AppResources.ManualTogetherLost;
            string points = session.SharedPoints is int shared ? AppResources.ManualSharedPointsLabel + ": " + shared
                : players.All(player => player.Points.HasValue) ? string.Join(" · ", players.Select(player => player.Name + ": " + player.Points)) : string.Empty;
            return date + " · " + outcome + (points.Length > 0 ? " · " + points : string.Empty);
        }
        if (players.Count > 0 && players.All(player => player.Points.HasValue))
            return date + " · " + string.Join(" · ", players.Select(player => player.Name + ": " + player.Points));
        return date;
    }

    public static bool HasWinnerResult(ManualLastSession? session)
        => session is not null
        && session.Players.Any(player => player.Placement == 1)
        && !(session.Players.All(player => player.Placement.HasValue)
            && (session.ResultMode == ManualResultMode.Placements || session.Players.Any(player => player.Placement > 1)));
}

public enum ManualPreparationSubdialog {
    None,
    SelectColor
}
