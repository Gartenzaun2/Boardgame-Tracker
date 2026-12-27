using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Games.TerraformingMars;
using System.Collections.ObjectModel;
using System.Globalization;
using BoardgameTracker.Application.Games.TerraformingMars.GameSessions;
using BoardgameTracker.App.Presentation.PlayerColors;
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
    private TerraformingMarsMaterialChoice[] _corporations = [];
    public IReadOnlyList<TerraformingMarsMaterialChoice> Plans { get; private set; } = [];
    public bool HasPlans => Plans.Count > 0;
    public bool NeedsPlan => !HasPlans;
    public string PlanText => Plan?.Name ?? AppResources.MarsChoosePlan;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlanText), nameof(CanStart))]
    public partial TerraformingMarsMaterialChoice? Plan { get; set; }

    [RelayCommand]
    private void DrawPlan() {
        if (HasPlans && CanEdit)
            Plan = Plans[Random.Shared.Next(Plans.Count)];
    }

    private async Task RefreshMaterialAsync(bool initial, CancellationToken token) {
        TerraformingMarsMaterial[] materials = await _content.LoadAsync(token);
        TerraformingMarsMaterialChoice[] Choices(TerraformingMarsMaterialKind kind)
            => materials.Where(item => item.Kind == kind && _content.IsSelectable(item))
                .Select(item => new TerraformingMarsMaterialChoice(item.Id, _content.Name(item)))
                .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(item => item.Id, StringComparer.Ordinal).ToArray();

        Plans = Choices(TerraformingMarsMaterialKind.Plan);
        Plan = initial && Plans.Count == 1 ? Plans[0] : Plans.SingleOrDefault(item => item.Id == Plan?.Id);
        OnPropertyChanged(nameof(HasPlans));
        OnPropertyChanged(nameof(NeedsPlan));
        _corporations = Choices(TerraformingMarsMaterialKind.Corporation);
        foreach (TerraformingMarsParticipantViewModel row in Players) {
            row.CaptureCorporations = _settings.CaptureCorporations;
            row.Corporation = _corporations.SingleOrDefault(item => item.Id == row.Corporation?.Id);
            row.Search = string.Empty;
            row.Suggestions = [];
        }
        OnPropertyChanged(nameof(CanStart));
    }

    private void RefreshSuggestions() {
        foreach (TerraformingMarsParticipantViewModel row in Players) {
            string query = row.Search.Trim();
            row.Suggestions = query.Length == 0 ? [] : _corporations
                .Where(item => item.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                    && (_catalog.CanRepeat(item.Id) || !Players.Any(other => other != row && other.Corporation?.Id == item.Id)))
                .OrderByDescending(item => item.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        }
        OnPropertyChanged(nameof(CanStart));
    }

    public PreparationClock Clock { get; }

    [ObservableProperty]
    public partial string LastDate { get; private set; } = string.Empty;

    private readonly TerraformingMarsPreparationQuery _preparationQuery;
    private readonly StartTerraformingMarsGameSessionUseCase _startGameSessionUseCase;
    private readonly ILogger<TerraformingMarsPreparationViewModel> _logger;

    public TerraformingMarsPreparationViewModel(TerraformingMarsContent content, TerraformingMarsCatalog catalog, ITerraformingMarsSettings settings,
        TerraformingMarsPreparationQuery preparationQuery, StartTerraformingMarsGameSessionUseCase startGameSessionUseCase, ILogger<TerraformingMarsPreparationViewModel> logger) {
        _preparationQuery = preparationQuery;
        _startGameSessionUseCase = startGameSessionUseCase;
        _logger = logger;
        _content = content;
        _catalog = catalog;
        _settings = settings;
        Clock = new(() => CanEdit && _data is not null);
    }

    private TerraformingMarsPreparationData? _data;
    private TerraformingMarsParticipantViewModel? _colorTarget;
    /// <summary>Keeps the started session ID so retrying navigation cannot create another session.</summary>
    private Guid? _startedSessionId;
    public ObservableCollection<TerraformingMarsParticipantViewModel> Players { get; } = [];
    public string GameKey => _data?.Configuration.Key ?? string.Empty;
    [ObservableProperty]
    public partial string GameName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string BadgeText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview))]
    public partial string LastSessionText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanStart), nameof(CanEdit))]
    public partial bool IsBusy { get; private set; }

    public bool IsChoosingColor => _colorTarget is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }
    public bool HasPreview => LastSessionText.Length > 0;
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool CanInteract => !IsBusy;
    public bool CanEdit => CanInteract && !_startedSessionId.HasValue;
    public bool CanStart {
        get {
            if (_data is null || !CanInteract || Players.Count != _data.Group.Players.Count)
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
            LastDate = data.LastGameSession?.Session.StartedAt.ToLocalTime().ToString("d", CultureInfo.CurrentCulture) ?? AppResources.NoPreviousGameSession;
            LastSessionText = FormatLastSession(data.LastGameSession);
            GroupPlayer[] ordered = [.. data.Group.Players.OrderBy(player => player.DefaultOrder)];
            Dictionary<Guid, PlayerColor> assigned = [];
            HashSet<PlayerColor> used = [];
            // Reserve all existing valid defaults before filling gaps so later players retain their colors.
            foreach (GroupPlayer player in ordered)
                if (data.DefaultColors.TryGetValue(player.PlayerId, out PlayerColor color) && TerraformingMarsPlayerColors.Rules.Allows(color) && used.Add(color))
                    assigned[player.PlayerId] = color;
            foreach (GroupPlayer player in ordered.Where(player => !assigned.ContainsKey(player.PlayerId))) {
                PlayerColor color = TerraformingMarsPlayerColors.Rules.AllowedColors.First(color => !used.Contains(color));
                assigned[player.PlayerId] = color;
                used.Add(color);
            }
            Players.Clear();
            foreach (GroupPlayer player in ordered) {
                TerraformingMarsParticipantViewModel row = new(player.PlayerId, player.Player.Name) {
                    Color = assigned[player.PlayerId],
                    RefreshSuggestions = RefreshSuggestions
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

    public void Move(TerraformingMarsParticipantViewModel player, int direction) {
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

    [RelayCommand]
    public void RotateRandom(Random? random = null) {
        if (!CanEdit || Players.Count < 2)
            return;

        int startIndex = (random ?? Random.Shared).Next(Players.Count);
        ReplacePlayers(StartingPlayerRotation.RotateToStart(Players.ToArray(), startIndex));
    }

    private void ReplacePlayers(IReadOnlyList<TerraformingMarsParticipantViewModel> players) {
        Players.Clear();
        foreach (TerraformingMarsParticipantViewModel player in players)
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

    [RelayCommand]
    public void OpenColorPicker(TerraformingMarsParticipantViewModel player) {
        if (!CanEdit || !Players.Contains(player))
            return;
        bool wasOpen = _colorTarget == player;
        CloseColorPicker();
        if (wasOpen)
            return;

        _colorTarget = player;
        player.Actions?.Open(TerraformingMarsPlayerColors.Rules.AllowedColors.ToArray(), player.Color, SelectColor);
    }

    public void SelectColor(PlayerColor color) {
        if (!CanEdit || _colorTarget is null || !TerraformingMarsPlayerColors.Rules.Allows(color))
            return;
        TerraformingMarsParticipantViewModel? owner = Players.FirstOrDefault(player => player != _colorTarget && player.Color == color);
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

    public static string FormatLastSession(TerraformingMarsGameSession? session) {
        if (session is null)
            return string.Empty;

        static string Describe(GameSessionPlayer player)
            => player.TerraformingMars?.Points is int points ? $"{player.Player.Name} ({points})" : player.Player.Name;

        var players = session.Session.Players;
        return string.Join(" · ", players.OrderBy(player => player.Placement).ThenBy(player => player.Player.Name)
            .Select(player => $"{player.Placement}. {Describe(player)}"));
    }
}
