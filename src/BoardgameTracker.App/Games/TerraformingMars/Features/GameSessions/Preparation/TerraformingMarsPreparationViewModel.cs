using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Games.TerraformingMars;
using System.Collections.ObjectModel;
using BoardgameTracker.Application.Games.TerraformingMars.GameSessions;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Preparation;

/// <summary>Retains the in-memory roster and preparation clock while refreshing selectable material.</summary>
public partial class TerraformingMarsPreparationViewModel : ObservableObject {
    private readonly TerraformingMarsContent _content;
    private readonly TerraformingMarsCatalog _catalog;
    private readonly ITerraformingMarsSettings _settings;
    private readonly TerraformingMarsPreparationQuery _preparationQuery;
    private readonly StartTerraformingMarsGameSessionUseCase _startGameSessionUseCase;
    private readonly ILogger<TerraformingMarsPreparationViewModel> _logger;

    public TerraformingMarsPreparationViewModel(TerraformingMarsContent content, TerraformingMarsCatalog catalog, ITerraformingMarsSettings settings, TerraformingMarsPreparationQuery preparationQuery, StartTerraformingMarsGameSessionUseCase startGameSessionUseCase, ILogger<TerraformingMarsPreparationViewModel> logger) {
        _preparationQuery = preparationQuery;
        _startGameSessionUseCase = startGameSessionUseCase;
        _logger = logger;
        _content = content;
        _catalog = catalog;
        _settings = settings;
        Clock = new(() => CanEdit && _data != null);
    }

    private TerraformingMarsCorporationChoice[] _corporations = [];
    public IReadOnlyList<TerraformingMarsPlanChoice> Plans { get; private set; } = [];
    public bool HasPlans => Plans.Count > 0;
    public bool NeedsPlan => !HasPlans;
    public string PlanText => Plan?.Name ?? AppResources.MarsChoosePlan;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlanText), nameof(CanStart))]
    public partial TerraformingMarsPlanChoice? Plan { get; set; }

    public PreparationClock Clock { get; }

    [ObservableProperty]
    public partial string LastDate { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastGameSession))]
    public partial Guid? LastGameSessionId { get; private set; }

    public bool HasLastGameSession => LastGameSessionId.HasValue;

    private TerraformingMarsPreparationData? _data;
    private TerraformingMarsPreparationPlayerViewModel? _colorTarget;

    /// <summary>Keeps the started session ID so retrying navigation cannot create another session.</summary>
    private Guid? _startedSessionId;

    public ObservableCollection<TerraformingMarsPreparationPlayerViewModel> Players { get; } = [];
    public string GameKey => _data?.Configuration.Key ?? string.Empty;

    [ObservableProperty]
    public partial string GameName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string BadgeText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string LastSessionText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanStart), nameof(CanEdit))]
    public partial bool IsBusy { get; private set; }

    public bool IsChoosingColor => _colorTarget != null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool CanInteract => !IsBusy;
    public bool CanEdit => CanInteract && !_startedSessionId.HasValue;
    public bool CanStart {
        get {
            if (_data == null || !CanInteract || Players.Count != _data.Group.Players.Count)
                return false;
            if (_startedSessionId.HasValue)
                return true;
            if (Plan == null || _settings.CaptureCorporations && Players.Any(player => player.Corporation == null))
                return false;

            bool allColorsAreValid = Players.All(player => player.Color is PlayerColor color && TerraformingMarsPlayerColors.Rules.Allows(color));
            return allColorsAreValid && Players.Select(player => player.Color).Distinct().Count() == Players.Count;
        }
    }

    public async Task LoadAsync(string gameKey, Guid groupId, CancellationToken cancellationToken = default) {
        if (IsBusy || _startedSessionId != null)
            return;
        IsBusy = true;
        ErrorMessage = null;
        try {
            if (_data != null) {
                await RefreshMaterialAsync(false, cancellationToken);
                return;
            }

            TerraformingMarsPreparationData data = await _preparationQuery.GetAsync(gameKey, groupId, cancellationToken);
            GameName = data.Configuration.Name;
            BadgeText = data.Configuration.BadgeText;
            GroupName = data.Group.Name;
            LastGameSessionId = data.LastGameSession?.GameSession?.Id;
            LastDate = data.LastGameSession?.GameSession.StartedAt.ToLocalTime().ToString("g") ?? AppResources.NoPreviousGameSession;
            LastSessionText = FormatLastSession(data.LastGameSession);

            IReadOnlyList<GroupPlayer> orderedGroupPlayers = data.OrderedPlayers;
            Dictionary<Guid, PlayerColor> colorsByPlayerId = GamePlayerColorRules.AssignPreparationColors(orderedGroupPlayers, data.DefaultColorsByPlayerId, TerraformingMarsPlayerColors.Rules.AllowedColors);

            Players.Clear();
            foreach (GroupPlayer groupPlayer in orderedGroupPlayers) {
                TerraformingMarsPreparationPlayerViewModel row = new(groupPlayer.Player) {
                    Color = colorsByPlayerId[groupPlayer.PlayerId]
                };
                row.Actions = new(
                    new RelayCommand(() => Move(row, -1), () => row.CanMoveUp),
                    new RelayCommand(() => Move(row, 1), () => row.CanMoveDown),
                    new RelayCommand(() => OpenColorPicker(row)));
                Players.Add(row);
            }
            await RefreshMaterialAsync(true, cancellationToken);
            _data = data;
            RefreshPositionsAndMoveAvailability();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load Terraforming Mars session preparation.");
            ErrorMessage = AppResources.MarsPreparationFailed;
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void DrawPlan() {
        if (HasPlans && CanEdit)
            Plan = Plans[Random.Shared.Next(Plans.Count)];
    }

    /// <summary>Rebuilds localized choices after settings changes without replacing the roster.</summary>
    /// <remarks>
    /// Only initial loading selects a sole plan automatically. Later refreshes match plans and
    /// corporations by ID so a renamed choice survives and a disabled choice drops out instead
    /// of silently switching to another item.
    /// </remarks>
    private async Task RefreshMaterialAsync(bool initial, CancellationToken cancellationToken) {
        TerraformingMarsPlan[] plans = await _content.LoadPlansAsync(cancellationToken);
        TerraformingMarsCorporation[] corporations = await _content.LoadCorporationsAsync(cancellationToken);
        Plans = plans.Where(_content.IsSelectable)
            .Select(plan => new TerraformingMarsPlanChoice(plan.Id, _content.Name(plan)))
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(item => item.Id.Value, StringComparer.Ordinal)
            .ToArray();
        if (initial && Plans.Count == 1)
            Plan = Plans[0];
        else
            Plan = Plans.SingleOrDefault(item => item.Id == Plan?.Id);

        OnPropertyChanged(nameof(HasPlans));
        OnPropertyChanged(nameof(NeedsPlan));

        _corporations = corporations.Where(_content.IsSelectable)
            .Select(corporation => new TerraformingMarsCorporationChoice(corporation.Id, _content.Name(corporation)))
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(item => item.Id.Value, StringComparer.Ordinal)
            .ToArray();
        foreach (TerraformingMarsPreparationPlayerViewModel row in Players) {
            row.CaptureCorporations = _settings.CaptureCorporations;
            row.Corporation = _corporations.SingleOrDefault(item => item.Id == row.Corporation?.Id);
        }
        OnPropertyChanged(nameof(CanStart));
    }

    public TerraformingMarsCorporationChoice[] GetAvailableCorporations(TerraformingMarsPreparationPlayerViewModel player) {
        if (!CanEdit || !player.CaptureCorporations || !Players.Contains(player))
            return [];

        return _corporations.Where(choice => _catalog.CanRepeat(choice.Id)
            || !Players.Any(other => other != player && other.Corporation?.Id == choice.Id)).ToArray();
    }

    /// <summary>Cancellation leaves the draft unchanged. Recheck eligibility after the modal dialog closes.</summary>
    public void SelectCorporation(TerraformingMarsPreparationPlayerViewModel player, TerraformingMarsCorporationChoice? choice) {
        if (choice == null || !GetAvailableCorporations(player).Contains(choice))
            return;

        player.Corporation = choice;
        OnPropertyChanged(nameof(CanStart));
    }

    public void Move(TerraformingMarsPreparationPlayerViewModel player, int direction) {
        if (!CanEdit || !Players.Contains(player))
            return;

        int source = Players.IndexOf(player);
        int target = source + direction;
        if (target >= 0 && target < Players.Count)
            ReplacePlayers(StartingPlayerRotation.MovePlayer(Players.ToArray(), source, target));
    }

    [RelayCommand]
    public void RotateOrder() {
        if (CanEdit && Players.Count > 1)
            ReplacePlayers(StartingPlayerRotation.RotateToStart(Players.ToArray(), 1));
    }

    public void RotateRandom(Random? random = null) {
        if (!CanEdit || Players.Count < 2)
            return;

        int startIndex = (random ?? Random.Shared).Next(Players.Count);
        ReplacePlayers(StartingPlayerRotation.RotateToStart(Players.ToArray(), startIndex));
    }

    private void ReplacePlayers(IReadOnlyList<TerraformingMarsPreparationPlayerViewModel> players) {
        Players.Clear();
        foreach (TerraformingMarsPreparationPlayerViewModel player in players)
            Players.Add(player);
        RefreshPositionsAndMoveAvailability();
    }

    private void RefreshPositionsAndMoveAvailability() {
        for (int index = 0; index < Players.Count; index++) {
            Players[index].Position = index + 1;
            Players[index].CanMoveUp = index > 0;
            Players[index].CanMoveDown = index < Players.Count - 1;
            Players[index].Actions?.Up?.NotifyCanExecuteChanged();
            Players[index].Actions?.Down?.NotifyCanExecuteChanged();
        }
        OnPropertyChanged(nameof(CanStart));
    }

    public void OpenColorPicker(TerraformingMarsPreparationPlayerViewModel? player) {
        if (!CanEdit || player == null || !Players.Contains(player))
            return;

        bool wasOpen = _colorTarget == player;
        CloseColorPicker();
        if (wasOpen)
            return;

        _colorTarget = player;
        player.Actions?.Open(TerraformingMarsPlayerColors.Rules.AllowedColors.ToArray(), player.Color, SelectColor);
    }

    public void SelectColor(PlayerColor color) {
        if (!CanEdit || _colorTarget == null || !TerraformingMarsPlayerColors.Rules.Allows(color))
            return;

        TerraformingMarsPreparationPlayerViewModel? owner = Players.FirstOrDefault(player => player != _colorTarget && player.Color == color);
        PlayerColor? previous = _colorTarget.Color;
        _colorTarget.Color = color;
        if (owner != null)
            owner.Color = previous;
        CloseColorPicker();
        OnPropertyChanged(nameof(CanStart));
    }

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
                Players.Select(player => new TerraformingMarsStartingPlayer(player.PlayerId, player.Position, player.Color, player.Corporation?.Id)).ToArray(), Plan!.Id, Clock.Draft), cancellationToken);
            Clock.Complete();
            return _startedSessionId;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not start Terraforming Mars session.");
            ErrorMessage = AppResources.MarsPreparationFailed;
            return null;
        } finally {
            IsBusy = false;
        }
    }

    public static string FormatLastSession(TerraformingMarsGameSession? terraformingMarsSession) {
        if (terraformingMarsSession == null)
            return string.Empty;

        static string Describe(GameSessionPlayer sessionPlayer)
            => sessionPlayer.Points is int points ? $"{sessionPlayer.Player.Name} ({points})" : sessionPlayer.Player.Name;

        return string.Join(" · ", terraformingMarsSession.GameSession.Players
            .OrderBy(sessionPlayer => sessionPlayer.Placement)
            .ThenBy(sessionPlayer => sessionPlayer.Player.Name)
            .Select(sessionPlayer => $"{sessionPlayer.Placement}. {Describe(sessionPlayer)}"));
    }
}
