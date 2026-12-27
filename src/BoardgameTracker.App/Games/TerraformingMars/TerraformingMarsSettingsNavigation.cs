using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.App.Games.TerraformingMars.Features.Settings;
using BoardgameTracker.App.Navigation;

namespace BoardgameTracker.App.Games.TerraformingMars;

public sealed class TerraformingMarsSettingsNavigation : IGameSettingsNavigation {
    public bool CanHandle(string gameKey)
        => gameKey == TerraformingMarsGame.Key;

    public Task OpenAsync(string gameKey)
        => Shell.Current.GoToAsync(nameof(TerraformingMarsSettingsPage), false);
}
