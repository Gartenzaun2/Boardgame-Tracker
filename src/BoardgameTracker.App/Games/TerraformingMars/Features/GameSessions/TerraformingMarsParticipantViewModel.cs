using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.App.Presentation.PlayerColors;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Core.Players;
using CommunityToolkit.Mvvm.ComponentModel;
using BoardgameTracker.App.Resources.Localization;
using MauiColor = Microsoft.Maui.Graphics.Color;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions;

public partial class TerraformingMarsParticipantViewModel(Guid playerId, string name) : ObservableObject, IPlayerHeader {
    public PreparationActions? Actions { get; internal set; }

    public Guid PlayerId { get; } = playerId;
    public string Name { get; } = name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionText), nameof(HasOrder))]
    public partial int? Position { get; set; }

    public string PositionText => Position?.ToString() ?? string.Empty;
    public bool HasOrder => Position.HasValue;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasColor), nameof(ColorBrush), nameof(PlayerTextColor), nameof(ColorName))]
    public partial PlayerColor? Color { get; set; }
    public bool HasColor => Color.HasValue;
    public MauiColor ColorBrush => Color is PlayerColor color ? PlayerColorPresentation.GetBackground(color) : MauiColor.FromArgb("#00000000");
    public MauiColor PlayerTextColor => Color is PlayerColor color ? PlayerColorPresentation.GetText(color) : MauiColor.FromArgb("#00000000");
    public string ColorName => Color is PlayerColor color ? PlayerColorPresentation.GetName(color) : string.Empty;

    [ObservableProperty]
    public partial bool CanMoveUp { get; set; }

    [ObservableProperty]
    public partial bool CanMoveDown { get; set; }

    [ObservableProperty]
    public partial bool CaptureCorporations { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCorporation), nameof(CorporationText))]
    public partial TerraformingMarsCorporationChoice? Corporation { get; set; }
    public bool HasCorporation => Corporation != null;

    public string CorporationText => Corporation?.Name ?? AppResources.MarsChooseCorporation;
}

public sealed record TerraformingMarsPlanChoice(TerraformingMarsPlanId Id, string Name);
public sealed record TerraformingMarsCorporationChoice(TerraformingMarsCorporationId Id, string Name);
