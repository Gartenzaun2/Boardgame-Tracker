using BoardgameTracker.Core.Groups;
using BoardgameTracker.App.Presentation.PlayerColors;
using BoardgameTracker.App.Presentation.GameSessions;
using System.Collections.ObjectModel;
using BoardgameTracker.App.Diagnostics;
using BoardgameTracker.App.Games.ArkNova;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Preparation;
using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Setup;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Application.Games.ArkNova.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Preparation;

/// <summary>
/// Holds the non-persisted screen state for preparing an Ark Nova GameSession and
/// delegates persistence to the start-game session Application use case.
/// </summary>
public partial class ArkNovaPreparationViewModel : ObservableObject {
    private static readonly PlayerColor[] AllColors = [.. ArkNovaPlayerColors.Rules.AllowedColors];

    public PreparationClock Clock { get; }

    [ObservableProperty]
    public partial string LastDate { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastGameSession))]
    public partial Guid? LastGameSessionId { get; private set; }

    public bool HasLastGameSession => LastGameSessionId.HasValue;

    private readonly IArkNovaSettingsStore? _settings;
    private readonly ArkNovaPreparationQuery _preparationQuery;
    private readonly StartArkNovaGameSessionUseCase _startGameSessionUseCase;
    private readonly ILogger<ArkNovaPreparationViewModel> _logger;

    public ArkNovaPreparationViewModel(ArkNovaPreparationQuery preparationQuery, StartArkNovaGameSessionUseCase startGameSessionUseCase, ILogger<ArkNovaPreparationViewModel> logger,
        IArkNovaSettingsStore? settings = null) {
        _settings = settings;
        _preparationQuery = preparationQuery;
        _startGameSessionUseCase = startGameSessionUseCase;
        _logger = logger;
        Clock = new(() => CanInteract);
    }

    private IReadOnlyDictionary<int, string> _zooPlanNames = new Dictionary<int, string>();
    private ArkNovaPreparationPlayerViewModel? _zooPlanTargetPlayer;

    public ObservableCollection<ArkNovaManualZooPlanOptionViewModel> ZooPlanOptions { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanStart))]
    public partial ArkNovaPreparationSubdialog ActiveSubdialog { get; private set; }

    public bool CanInteract => !IsBusy && GroupId != Guid.Empty && ActiveSubdialog == ArkNovaPreparationSubdialog.None;

    public ObservableCollection<ArkNovaPreparationPlayerViewModel> Players { get; } = [];

    /// <summary>Marks a fully loaded group so reappearing preserves the draft and incomplete loads can retry.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(CanStart))]
    public partial Guid GroupId { get; private set; }

    [ObservableProperty]
    public partial string GroupName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string LastGameSessionText { get; private set; } = AppResources.NoPreviousGameSession;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanStart), nameof(CanInteract))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial bool PlansDrawn { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool CanStart =>
        CanInteract
        && Players.Count >= ArkNovaGameSessionSetup.MinimumPlayerCount
        && Players.Count <= ArkNovaGame.MaxPlayers
        && Players.All(player => player.SelectedZooPlanNumber is int number && ArkNovaZooPlan.IsValidNumber(number)
            && ArkNovaPlayerColors.Rules.Allows(player.Color))
        && Players.Select(player => player.Color).Distinct().Count() == Players.Count;

    public async Task LoadAsync(Guid groupId, CancellationToken cancellationToken = default) {
        if (IsBusy)
            return;

        try {
            IsBusy = true;
            ErrorMessage = null;
            GroupId = Guid.Empty;

            ArkNovaPreparationData? data = await _preparationQuery.GetPreparationAsync(
                groupId,
                cancellationToken);

            if (data is null) {
                ErrorMessage = AppResources.GroupNotFoundForPreparation;
                return;
            }

            GroupName = data.Group.Name;
            LastGameSessionId = data.LastGameSession?.Id;
            LastDate = data.LastGameSession?.StartedAt.ToLocalTime().ToString("g") ?? AppResources.NoPreviousGameSession;
            LastGameSessionText = FormatLastGameSession(data.LastGameSession);
            Players.Clear();
            PlansDrawn = false;
            CloseZooPlanPicker();
            _zooPlanNames = data.ZooPlanNames;

            if (data.Group.IsArchived) {
                ErrorMessage = AppResources.ArchivedGroupCannotStart;
                return;
            }

            if (data.Group.Players.Count < ArkNovaGameSessionSetup.MinimumPlayerCount || data.Group.Players.Count > ArkNovaGame.MaxPlayers) {
                ErrorMessage = AppResources.ArkNovaPlayerCountError;
                return;
            }

            GroupPlayer[] members = data.Group.Players.ToArray();
            PlayerColor[] assignedColors = AssignColors(members, data.DefaultColors);

            for (int index = 0; index < data.Group.Players.Count; index++) {
                GroupPlayer player = members[index];
                ArkNovaPreparationPlayerViewModel row = new(
                    player.PlayerId,
                    player.Player.Name,
                    index + 1,
                    assignedColors[index]);
                row.Actions = new(
                    new RelayCommand(() => MovePlayer(row, -1), () => row.CanMoveUp),
                    new RelayCommand(() => MovePlayer(row, 1), () => row.CanMoveDown),
                    new RelayCommand(() => ToggleColorPicker(row)));
                Players.Add(row);
            }

            RefreshPositionsAndMoveAvailability();
            GroupId = data.Group.Id;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load Ark Nova preparation for group {GroupId}.", groupId);
            ErrorMessage = UserErrorMessage.Create(
                AppResources.LoadPreparationFailed,
                exception);
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public void DrawZooPlans() {
        // Drawing can replace manual selections while their picker is still open.
        if (IsBusy || GroupId == Guid.Empty || Players.Count == 0)
            return;

        IReadOnlyList<ArkNovaZooPlanDraw> draws = ArkNovaPreparationDraw.Draw(
            [.. Players.Select(player => player.PlayerId)],
            Random.Shared);

        foreach (ArkNovaZooPlanDraw draw in draws) {
            ArkNovaPreparationPlayerViewModel player = Players.Single(
                candidate => candidate.PlayerId == draw.PlayerId);
            player.SetZooPlans(draw.Option1, draw.Option2);
        }

        CloseZooPlanPicker();
        PlansDrawn = true;
        OnPropertyChanged(nameof(CanStart));
    }

    public void SelectZooPlan(ArkNovaPreparationPlayerViewModel player, int optionNumber) {
        ArgumentNullException.ThrowIfNull(player);
        if (!CanInteract || !PlansDrawn || !Players.Contains(player))
            return;
        player.SelectZooPlan(optionNumber);
        OnPropertyChanged(nameof(CanStart));
    }

    [RelayCommand]
    public void OpenZooPlanPicker(ArkNovaPreparationPlayerViewModel player) {
        if (!CanInteract || PlansDrawn || !Players.Contains(player))
            return;
        _zooPlanTargetPlayer = player;
        ZooPlanOptions.Clear();
        foreach (ArkNovaZooPlan plan in ArkNovaZooPlanCatalog.All) {
            ZooPlanOptions.Add(new(plan.Number,
                $"{ArkNovaZooPlanPresentation.GetLabel(plan.Number)} – {_zooPlanNames[plan.Number]}",
                player.SelectedZooPlanNumber == plan.Number,
                Players.Any(other => other.PlayerId != player.PlayerId && other.SelectedZooPlanNumber == plan.Number)));
        }
        ActiveSubdialog = ArkNovaPreparationSubdialog.SelectZooPlan;
    }

    [RelayCommand]
    public void SelectManualZooPlan(ArkNovaManualZooPlanOptionViewModel option) {
        if (IsBusy || GroupId == Guid.Empty || PlansDrawn || ActiveSubdialog != ArkNovaPreparationSubdialog.SelectZooPlan || _zooPlanTargetPlayer is null
            || !ZooPlanOptions.Contains(option))
            return;
        _zooPlanTargetPlayer.SetManualZooPlan(option.Number, option.Title);
        CloseZooPlanPicker();
        OnPropertyChanged(nameof(CanStart));
    }

    [RelayCommand]
    public void CloseZooPlanPicker() {
        ActiveSubdialog = ArkNovaPreparationSubdialog.None;
        _zooPlanTargetPlayer = null;
        ZooPlanOptions.Clear();
    }

    public void RotateToRandomStartingPlayer() {
        if (!CanInteract || Players.Count < 2)
            return;

        int startIndex = Random.Shared.Next(Players.Count);
        IReadOnlyList<ArkNovaPreparationPlayerViewModel> currentOrder = [.. Players];
        IReadOnlyList<ArkNovaPreparationPlayerViewModel> rotated =
            StartingPlayerRotation.RotateToStart(currentOrder, startIndex);

        ReplacePlayers(rotated);
    }

    [RelayCommand]
    public void RotateOrder() {
        if (!CanInteract || Players.Count < 2)
            return;

        IReadOnlyList<ArkNovaPreparationPlayerViewModel> currentOrder = [.. Players];
        IReadOnlyList<ArkNovaPreparationPlayerViewModel> rotated =
            StartingPlayerRotation.RotateToStart(currentOrder, 1);

        ReplacePlayers(rotated);
    }

    [RelayCommand]
    public void ToggleColorPicker(ArkNovaPreparationPlayerViewModel player) {
        ArgumentNullException.ThrowIfNull(player);

        if (!CanInteract || !Players.Contains(player))
            return;

        bool wasOpen = player.Actions?.IsOpen == true;
        foreach (var candidate in Players)
            candidate.Actions?.Close();
        if (!wasOpen)
            player.Actions?.Open(AllColors, player.Color, color => SetColor(player, color));
    }

    public void SetColor(ArkNovaPreparationPlayerViewModel player, PlayerColor color) {
        ArgumentNullException.ThrowIfNull(player);
        if (!CanInteract || !Players.Contains(player))
            return;

        var owner = Players.FirstOrDefault(other => other != player && other.Color == color);
        if (owner is not null)
            owner.Color = player.Color;
        player.Color = color;
        player.Actions?.Close();
        OnPropertyChanged(nameof(CanStart));
    }

    public async Task<Guid?> StartAsync(CancellationToken cancellationToken = default) {
        if (!CanStart || !Clock.IsAvailable)
            return null;

        try {
            IsBusy = true;
            ErrorMessage = null;

            IReadOnlyList<ArkNovaGameSessionSetupPlayer> setupPlayers =
            [
                .. Players.Select(player => new ArkNovaGameSessionSetupPlayer(
                    player.PlayerId,
                    player.Color,
                    player.SelectedZooPlanNumber))
            ];

            StartArkNovaGameSessionCommand command = new(
                GroupId,
                DateTimeOffset.UtcNow,
                setupPlayers, Clock.Draft);

            Guid id = await _startGameSessionUseCase.StartAsync(command, cancellationToken);
            Clock.Complete();
            return id;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not start Ark Nova GameSession for group {GroupId}.", GroupId);
            ErrorMessage = UserErrorMessage.Create(
                AppResources.StartGameFailed,
                exception);
            return null;
        } finally {
            IsBusy = false;
            OnPropertyChanged(nameof(CanStart));
        }
    }

    private string FormatLastGameSession(ArkNovaLastGameSession? lastGameSession) {
        if (lastGameSession is null)
            return string.Empty;

        bool old = _settings?.Get().ScoringDisplayMode == ArkNovaScoringDisplayMode.Old;
        return string.Join(" · ", lastGameSession.Placements.Select(player => {
            string label = $"{player.Placement}. {player.Name}";
            if (player.Attractiveness is not int appeal || player.Conservation is not int conservation)
                return label;

            int points = old ? ArkNovaScoringRules.CalculateOldScore(appeal, conservation)
                : ArkNovaScoringRules.CalculateNewScore(appeal, conservation);
            return $"{label} ({points})";
        }));
    }

    private static PlayerColor[] AssignColors(IReadOnlyList<GroupPlayer> players, IReadOnlyDictionary<Guid, PlayerColor> colors) {
        PlayerColor?[] assigned = new PlayerColor?[players.Count];
        HashSet<PlayerColor> used = [];

        // Reserve valid defaults before filling gaps, including defaults later in the order.
        for (int index = 0; index < players.Count; index++) {
            if (colors.TryGetValue(players[index].PlayerId, out PlayerColor color)
                && ArkNovaPlayerColors.Rules.Allows(color) && used.Add(color))
                assigned[index] = color;
        }

        PlayerColor[] result = new PlayerColor[players.Count];
        for (int index = 0; index < players.Count; index++) {
            result[index] = assigned[index] ?? AllColors.First(color => !used.Contains(color));
            used.Add(result[index]);
        }

        return result;
    }

    private void ReplacePlayers(IReadOnlyList<ArkNovaPreparationPlayerViewModel> orderedPlayers) {
        Players.Clear();

        foreach (ArkNovaPreparationPlayerViewModel player in orderedPlayers)
            Players.Add(player);

        RefreshPositionsAndMoveAvailability();
    }

    [RelayCommand]
    private void SelectZooPlanOption1(ArkNovaPreparationPlayerViewModel player)
        => SelectZooPlan(player, 1);

    [RelayCommand]
    private void SelectZooPlanOption2(ArkNovaPreparationPlayerViewModel player)
        => SelectZooPlan(player, 2);

    public void MovePlayer(ArkNovaPreparationPlayerViewModel player, int offset) {
        int sourceIndex = Players.IndexOf(player);
        int targetIndex = sourceIndex + offset;
        if (!CanInteract || sourceIndex < 0 || offset is not (-1 or 1) || targetIndex < 0 || targetIndex >= Players.Count)
            return;

        ReplacePlayers(StartingPlayerRotation.MovePlayer([.. Players], sourceIndex, targetIndex));
    }

    private void RefreshPositionsAndMoveAvailability() {
        for (int index = 0; index < Players.Count; index++) {
            Players[index].Position = index + 1;
            Players[index].CanMoveUp = index > 0;
            Players[index].CanMoveDown = index < Players.Count - 1;
            Players[index].Actions?.Up?.NotifyCanExecuteChanged();
            Players[index].Actions?.Down?.NotifyCanExecuteChanged();
        }
    }
}

public enum ArkNovaPreparationSubdialog {
    None,
    SelectZooPlan
}

/// <summary>
/// Presentation model for one player tile during Ark Nova preparation. It contains
/// temporary choices that are persisted only after the GameSession starts.
/// </summary>
public partial class ArkNovaPreparationPlayerViewModel(Guid playerId, string name, int position, PlayerColor color) : ObservableObject, IPlayerHeader {
    public PreparationActions? Actions { get; internal set; }

    public string PositionText => Position.ToString();
    public bool HasOrder => true;
    public bool HasColor => true;
    public Guid PlayerId { get; } = playerId;
    public string Name { get; } = name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionText))]
    public partial int Position { get; set; } = position;

    [ObservableProperty]
    public partial bool CanMoveUp { get; set; }

    [ObservableProperty]
    public partial bool CanMoveDown { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ColorName), nameof(ColorBrush), nameof(PlayerTextColor))]
    public partial PlayerColor Color { get; set; } = color;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasZooPlans), nameof(CanChooseManualZooPlan), nameof(HasManualZooPlan), nameof(FirstPlanNumber), nameof(ZooPlanOption1IconSource), nameof(ZooPlanOption1Description))]
    public partial ArkNovaZooPlan? ZooPlanOption1 { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasZooPlans), nameof(CanChooseManualZooPlan), nameof(HasManualZooPlan), nameof(SecondPlanNumber), nameof(ZooPlanOption2IconSource), nameof(ZooPlanOption2Description))]
    public partial ArkNovaZooPlan? ZooPlanOption2 { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZooPlanOption1Description), nameof(ZooPlanOption2Description), nameof(IsZooPlanOption1Selected), nameof(IsZooPlanOption2Selected), nameof(Option1StrokeThickness), nameof(Option2StrokeThickness), nameof(CanChooseManualZooPlan), nameof(HasManualZooPlan), nameof(ManualZooPlanIconSource), nameof(ManualZooPlanLabel))]
    public partial int? SelectedZooPlanNumber { get; private set; }

    public Microsoft.Maui.Graphics.Color PlayerTextColor => PlayerColorPresentation.GetText(Color);

    public string ColorName => PlayerColorPresentation.GetName(Color);

    public Microsoft.Maui.Graphics.Color ColorBrush =>
        PlayerColorPresentation.GetBackground(Color);

    public bool CanChooseManualZooPlan => !HasZooPlans && SelectedZooPlanNumber is null;
    public bool HasManualZooPlan => !HasZooPlans && SelectedZooPlanNumber is not null;
    public string? ManualZooPlanIconSource => SelectedZooPlanNumber is int number
        ? ArkNovaZooPlanPresentation.GetIconSource(number) : null;
    public string? ManualZooPlanLabel => SelectedZooPlanNumber is int number
        ? ArkNovaZooPlanPresentation.GetLabel(number) : null;

    [ObservableProperty]
    public partial string ManualZooPlanDescription { get; private set; } = string.Empty;

    public void SetManualZooPlan(int number, string description) {
        if (HasZooPlans)
            return;
        ArkNovaZooPlan.ValidateNumber(number);
        ManualZooPlanDescription = $"{description} · {AppResources.ZooPlanSelected}";
        SelectedZooPlanNumber = number;
    }

    public int? FirstPlanNumber => ZooPlanOption1?.Number;
    public int? SecondPlanNumber => ZooPlanOption2?.Number;
    public bool HasZooPlans => ZooPlanOption1 is not null && ZooPlanOption2 is not null;
    public string? ZooPlanOption1IconSource =>
        ZooPlanOption1 is null ? null : ArkNovaZooPlanPresentation.GetIconSource(ZooPlanOption1.Number);
    public string? ZooPlanOption2IconSource =>
        ZooPlanOption2 is null ? null : ArkNovaZooPlanPresentation.GetIconSource(ZooPlanOption2.Number);
    public string ZooPlanOption1Description => DescribeOption(ZooPlanOption1, IsZooPlanOption1Selected);
    public string ZooPlanOption2Description => DescribeOption(ZooPlanOption2, IsZooPlanOption2Selected);
    private static string DescribeOption(ArkNovaZooPlan? plan, bool selected)
        => plan is null ? string.Empty
        : string.Format(AppResources.ZooPlanFormat, ArkNovaZooPlanPresentation.GetLabel(plan.Number))
            + (selected ? $" · {AppResources.ZooPlanSelected}" : string.Empty);
    public bool IsZooPlanOption1Selected =>
        SelectedZooPlanNumber.HasValue
        && ZooPlanOption1 is not null
        && ZooPlanOption1.Number == SelectedZooPlanNumber.Value;

    public bool IsZooPlanOption2Selected =>
        SelectedZooPlanNumber.HasValue
        && ZooPlanOption2 is not null
        && ZooPlanOption2.Number == SelectedZooPlanNumber.Value;
    public double Option1StrokeThickness => IsZooPlanOption1Selected ? 3 : 0;
    public double Option2StrokeThickness => IsZooPlanOption2Selected ? 3 : 0;

    public void SetZooPlans(ArkNovaZooPlan option1, ArkNovaZooPlan option2) {
        ZooPlanOption1 = option1;
        ZooPlanOption2 = option2;
        SelectedZooPlanNumber = null;
    }

    public void SelectZooPlan(int optionNumber) {
        ArkNovaZooPlan? selected = optionNumber switch {
            1 => ZooPlanOption1,
            2 => ZooPlanOption2,
            _ => null
        };

        if (selected is null)
            return;

        SelectedZooPlanNumber = selected.Number;
    }
}

public sealed record ArkNovaManualZooPlanOptionViewModel(int Number, string Title, bool IsSelected, bool IsAssignedToOtherPlayer) {
    public string Description => string.Join(" · ", new[] {
        Title,
        IsSelected ? AppResources.ZooPlanSelected : null,
        IsAssignedToOtherPlayer ? AppResources.ZooPlanAssignedToOtherPlayer : null
    }.Where(value => value is not null));
}
