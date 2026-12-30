using BoardgameTracker.Core.Games;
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
    private readonly ManualPreparationQuery _preparationQuery;
    private readonly StartManualGameSessionUseCase _startGameSessionUseCase;
    private readonly ILogger<ManualPreparationViewModel> _logger;

    public ManualPreparationViewModel(ManualPreparationQuery preparationQuery, StartManualGameSessionUseCase startGameSessionUseCase, ILogger<ManualPreparationViewModel> logger) {
        _preparationQuery = preparationQuery;
        _startGameSessionUseCase = startGameSessionUseCase;
        _logger = logger;
        Clock = new(() => CanInteract && _data != null);
    }

    public PreparationClock Clock { get; }

    [ObservableProperty]
    public partial string LastDate { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastGameSession))]
    public partial Guid? LastGameSessionId { get; private set; }

    public bool HasLastGameSession => LastGameSessionId.HasValue;

    private ManualPreparationData? _data;
    private ManualPreparationPlayerViewModel? _colorTarget;
    /// <summary>Keeps the started session ID so retrying navigation cannot create another session.</summary>
    private Guid? _startedSessionId;
    public ObservableCollection<ManualPreparationPlayerViewModel> Players { get; } = [];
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

    public bool IsChoosingColor => _colorTarget != null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool CanInteract => !IsBusy;
    public bool CanStart {
        get {
            if (_data == null || !CanInteract || Players.Count != _data.Group.Players.Count)
                return false;
            if (!_data.Configuration.CapturePlayerColors)
                return true;

            bool allColorsAreValid = Players.All(player => player.Color is PlayerColor color && Enum.IsDefined(color));
            return allColorsAreValid && Players.Select(player => player.Color).Distinct().Count() == Players.Count;
        }
    }

    public async Task LoadAsync(string gameKey, Guid groupId, CancellationToken cancellationToken = default) {
        if (_data != null || IsBusy)
            return;
        IsBusy = true;
        ErrorMessage = null;
        try {
            ManualPreparationData data = await _preparationQuery.GetAsync(gameKey, groupId, cancellationToken);
            GameName = data.Configuration.Game.Name;
            BadgeText = data.Configuration.Game.BadgeText;
            GroupName = data.Group.Name;
            CapturePlayerOrder = data.Configuration.CapturePlayerOrder;
            LastGameSessionId = data.LastGameSession?.GameSession?.Id;
            LastDate = data.LastGameSession?.GameSession.StartedAt.ToLocalTime().ToString("g") ?? AppResources.NoPreviousGameSession;
            LastSessionText = FormatLastSession(data.LastGameSession);
            LastSessionHasWinners = HasWinnerResult(data.LastGameSession);

            IReadOnlyList<GroupPlayer> orderedGroupPlayers;
            if (data.Configuration.CapturePlayerOrder)
                orderedGroupPlayers = data.OrderedPlayers;
            else
                orderedGroupPlayers = [.. data.Group.Players.OrderBy(groupPlayer => groupPlayer.Player.Name, StringComparer.CurrentCulture)];

            Dictionary<Guid, PlayerColor> colorsByPlayerId = [];
            if (data.Configuration.CapturePlayerColors)
                colorsByPlayerId = GamePlayerColorRules.AssignPreparationColors(orderedGroupPlayers, data.DefaultColorsByPlayerId, Enum.GetValues<PlayerColor>());

            Players.Clear();
            foreach (GroupPlayer groupPlayer in orderedGroupPlayers) {
                ManualPreparationPlayerViewModel row = new(groupPlayer.Player) {
                    Color = data.Configuration.CapturePlayerColors ? colorsByPlayerId[groupPlayer.PlayerId] : null,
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

    public void Move(ManualPreparationPlayerViewModel player, int direction) {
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

    private void ReplacePlayers(IReadOnlyList<ManualPreparationPlayerViewModel> players) {
        Players.Clear();
        foreach (ManualPreparationPlayerViewModel player in players)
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
    public void OpenColorPicker(ManualPreparationPlayerViewModel player) {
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
        if (IsBusy || _colorTarget == null || !Enum.IsDefined(color))
            return;
        ManualPreparationPlayerViewModel? owner = Players.FirstOrDefault(player => player != _colorTarget && player.Color == color);
        PlayerColor? previous = _colorTarget.Color;
        _colorTarget.Color = color;
        if (owner != null)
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
        if (!CanStart || _data == null)
            return null;

        if (_startedSessionId != null)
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

    public static string FormatLastSession(ManualGameSession? manualGameSession) {
        if (manualGameSession == null)
            return string.Empty;

        static string Describe(GameSessionPlayer sessionPlayer)
            => sessionPlayer.Points is int points ? $"{sessionPlayer.Player.Name} ({points})" : sessionPlayer.Player.Name;

        IReadOnlyCollection<GameSessionPlayer> sessionPlayers = manualGameSession.GameSession.Players;
        if (HasWinnerResult(manualGameSession))
            return string.Join(" · ", sessionPlayers.Where(sessionPlayer => sessionPlayer.Placement == 1).Select(Describe));
        if (sessionPlayers.Count > 0 && sessionPlayers.All(sessionPlayer => sessionPlayer.Placement.HasValue))
            return string.Join(" · ", sessionPlayers.OrderBy(sessionPlayer => sessionPlayer.Placement).ThenBy(sessionPlayer => sessionPlayer.Player.Name)
                .Select(sessionPlayer => $"{sessionPlayer.Placement}. {Describe(sessionPlayer)}"));

        string scores = string.Join(" · ", sessionPlayers.Where(sessionPlayer => sessionPlayer.Points != null).Select(Describe));
        if (manualGameSession.CooperativeWon is not bool won)
            return scores;

        string outcome = won ? AppResources.ManualTogetherWon : AppResources.ManualTogetherLost;
        if (manualGameSession.SharedPoints is int shared)
            return $"{outcome} ({shared})";
        return scores.Length == 0 ? outcome : $"{outcome} · {scores}";
    }

    public static bool HasWinnerResult(ManualGameSession? manualGameSession)
        => manualGameSession != null
        && manualGameSession.GameSession.Players.Any(sessionPlayer => sessionPlayer.Placement == 1)
        && !(manualGameSession.GameSession.Players.All(sessionPlayer => sessionPlayer.Placement.HasValue)
            && (manualGameSession.ScoringRulesSnapshot.ResultMode == ManualResultMode.Placements || manualGameSession.GameSession.Players.Any(sessionPlayer => sessionPlayer.Placement > 1)));
}
