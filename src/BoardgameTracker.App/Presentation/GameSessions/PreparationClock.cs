using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BoardgameTracker.App.Presentation.GameSessions;

/// <summary>Owned by one draft. Only a successful save consumes the immutable snapshot.</summary>
public partial class PreparationClock(Func<bool> canEdit) : ObservableObject {
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Timing), nameof(Icon), nameof(Description))]
    public partial PreparationTiming? Draft { get; private set; }

    public GameSessionTiming? Timing => Draft?.Timing;
    public string Icon => Draft is null ? "icon_hourglass_play.png" : "icon_hourglass_reset.png";
    public string Description => Draft is null ? AppResources.StartTimer : AppResources.ResetTimer;

    [ObservableProperty]
    public partial bool IsAvailable { get; private set; } = true;

    [RelayCommand]
    private void StartOrReset() {
        if (IsAvailable && canEdit())
            Draft = Draft is null ? new(DateTimeOffset.UtcNow) : null;
    }

    [RelayCommand]
    private void TogglePause() {
        if (!IsAvailable || !canEdit() || Draft is null)
            return;

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (now >= Draft.ModifiedAt)
            Draft = Draft.TogglePause(now);
    }

    public void Complete() {
        IsAvailable = false;
        Draft = null;
    }
}
