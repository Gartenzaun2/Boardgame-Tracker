using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Games.ManualGames;
using System.Collections.ObjectModel;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using BoardgameTracker.App.Presentation.PlayerColors;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Preparation;

/// <summary>Builds a manual game's starting roster and optional preparation clock in memory, then hands them to the start operation together.</summary>
public partial class ManualPreparationViewModel : ObservableObject {
    public PreparationClock Clock { get; }

    [ObservableProperty]
    public partial string LastDate { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastGameSession))]
    public partial Guid? LastGameSessionId { get; private set; }

    public bool HasLastGameSession => LastGameSessionId.HasValue;

    private readonly ManualPreparationQuery _preparationQuery;
    private readonly StartManualGameSessionUseCase _startGameSessionUseCase;
    private readonly ILogger<ManualPreparationViewModel> _logger;

    public ManualPreparationViewModel(ManualPreparationQuery preparationQuery, StartManualGameSessionUseCase startGameSessionUseCase, ILogger<ManualPreparationViewModel> logger) {
        _preparationQuery = preparationQuery;
        _startGameSessionUseCase = startGameSessionUseCase;
        _logger = logger;
        Clock = new(() => CanInteract && _data is not null);
    }

    private ManualPreparationData? _data;
    private ManualParticipantViewModel? _colorTarget;
    /// <summary>Keeps the started session ID so retrying navigation cannot create another session.</summary>
    private Guid? _startedSessionId;
    public ObservableCollection<ManualParticipantViewModel> Players { get; } = [];
    public string GameKey => _data?.Configuration.Game.Key ?? string.Empty;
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

    public bool IsChoosingColor => _colorTarget is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool CanInteract => !IsBusy;
    public bool CanStart {
        get {
            if (_data is null || !CanInteract || Players.Count != _data.Group.Players.Count)
                return false;
            if (!_data.Configuration.CapturePlayerColors)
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
            GameName = data.Configuration.Game.Name;
            BadgeText = data.Configuration.Game.BadgeText;
            GroupName = data.Group.Name;
            CapturePlayerOrder = data.Configuration.CapturePlayerOrder;
            LastGameSessionId = data.LastGameSession?.Session?.Id;
            LastDate = data.LastGameSession?.Session.StartedAt.ToLocalTime().ToString("g") ?? AppResources.NoPreviousGameSession;
            LastSessionText = FormatLastSession(data.LastGameSession);
            LastSessionHasWinners = HasWinnerResult(data.LastGameSession);
            GroupPlayer[] ordered = data.Configuration.CapturePlayerOrder ? data.Group.Players.OrderBy(player => player.DefaultOrder).ToArray()
                : data.Group.Players.OrderBy(player => player.Player.Name, StringComparer.CurrentCulture).ToArray();
            Dictionary<Guid, PlayerColor> assigned = [];
            HashSet<PlayerColor> used = [];
            if (data.Configuration.CapturePlayerColors) {
                // Reserve all existing valid defaults before filling gaps so later players retain their colors.
                foreach (GroupPlayer player in ordered)
                    if (data.DefaultColors.TryGetValue(player.PlayerId, out PlayerColor color) && Enum.IsDefined(color) && used.Add(color))
                        assigned[player.PlayerId] = color;
                foreach (GroupPlayer player in ordered.Where(player => !assigned.ContainsKey(player.PlayerId))) {
                    PlayerColor color = Enum.GetValues<PlayerColor>().First(color => !used.Contains(color));
                    assigned[player.PlayerId] = color;
                    used.Add(color);
                }
            }
            Players.Clear();
            foreach (GroupPlayer player in ordered) {
                ManualParticipantViewModel row = new(player.PlayerId, player.Player.Name) {
                    Color = data.Configuration.CapturePlayerColors ? assigned[player.PlayerId] : null,
                    CanChooseColor = data.Configuration.CapturePlayerColors
                };
                row.Actions = new(
                    CapturePlayerOrder ? new RelayCommand(() => Move(row, -1), () => row.CanMoveUp) : null,
                    CapturePlayerOrder ? new RelayCommand(() => Move(row, 1), () => row.CanMoveDown) : null,
                    row.CanChooseColor ? new RelayCommand(() => OpenColorPicker(row)) : null);
                Players.Add(row);
            }
            _data = data;
            RefreshPositionsAndMoveAvailability();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load manual session preparation.");
            ErrorMessage = AppResources.ManualPreparationInvalid;
        } finally {
            IsBusy = false;
        }
    }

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
            Players[index].Actions?.Up?.NotifyCanExecuteChanged();
            Players[index].Actions?.Down?.NotifyCanExecuteChanged();
        }
        OnPropertyChanged(nameof(CanStart));
    }

    [RelayCommand]
    public void OpenColorPicker(ManualParticipantViewModel player) {
        if (!CanInteract || !Players.Contains(player) || !player.CanChooseColor)
            return;
        bool wasOpen = _colorTarget == player;
        CloseColorPicker();
        if (wasOpen)
            return;

        _colorTarget = player;
        player.Actions?.Open(Enum.GetValues<PlayerColor>(), player.Color, SelectColor);
    }

    public void SelectColor(PlayerColor color) {
        if (IsBusy || _colorTarget is null || !Enum.IsDefined(color))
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
        _colorTarget?.Actions?.Close();
        _colorTarget = null;
    }

    public async Task<Guid?> StartAsync(CancellationToken cancellationToken = default) {
        if (!CanStart || _data is null)
            return null;
        if (_startedSessionId is not null)
            return _startedSessionId;
        IsBusy = true;
        ErrorMessage = null;
        try {
            _startedSessionId = await _startGameSessionUseCase.StartAsync(new(GameKey, _data.Group.Id, DateTimeOffset.UtcNow,
                Players.Select(player => new ManualStartingPlayer(player.PlayerId, player.Position, player.Color)).ToArray(), Clock.Draft), cancellationToken);
            Clock.Complete();
            return _startedSessionId;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not start manual session.");
            ErrorMessage = AppResources.ManualPreparationInvalid;
            return null;
        } finally {
            IsBusy = false;
        }
    }

    public static string FormatLastSession(ManualGameSession? session) {
        if (session is null)
            return string.Empty;

        static string Describe(GameSessionPlayer player)
            => player.Manual?.Points is int points ? $"{player.Player.Name} ({points})" : player.Player.Name;

        var players = session.Session.Players;
        if (HasWinnerResult(session))
            return string.Join(" · ", players.Where(player => player.Placement == 1).Select(Describe));
        if (players.Count > 0 && players.All(player => player.Placement.HasValue))
            return string.Join(" · ", players.OrderBy(player => player.Placement).ThenBy(player => player.Player.Name)
                .Select(player => $"{player.Placement}. {Describe(player)}"));

        string scores = string.Join(" · ", players.Where(player => player.Manual?.Points is not null).Select(Describe));
        if (session.CooperativeWon is not bool won)
            return scores;

        string outcome = won ? AppResources.ManualTogetherWon : AppResources.ManualTogetherLost;
        if (session.SharedPoints is int shared)
            return $"{outcome} ({shared})";
        return scores.Length == 0 ? outcome : $"{outcome} · {scores}";
    }

    public static bool HasWinnerResult(ManualGameSession? session)
        => session is not null
        && session.Session.Players.Any(player => player.Placement == 1)
        && !(session.Session.Players.All(player => player.Placement.HasValue)
            && (session.ScoringRulesSnapshot.ResultMode == ManualResultMode.Placements || session.Session.Players.Any(player => player.Placement > 1)));
}
