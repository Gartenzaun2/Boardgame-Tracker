using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Preparation;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Result;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Running;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Scoring;
using BoardgameTracker.App.Games.TerraformingMars.Features.Settings;

namespace BoardgameTracker.App.Games.TerraformingMars;

public static class TerraformingMarsRoutes {
    public static void Register() {
        Routing.RegisterRoute(nameof(TerraformingMarsPreparationPage), typeof(TerraformingMarsPreparationPage));
        Routing.RegisterRoute(nameof(TerraformingMarsRunningPage), typeof(TerraformingMarsRunningPage));
        Routing.RegisterRoute(nameof(TerraformingMarsScoringPage), typeof(TerraformingMarsScoringPage));
        Routing.RegisterRoute(nameof(TerraformingMarsResultPage), typeof(TerraformingMarsResultPage));
        Routing.RegisterRoute(nameof(TerraformingMarsMaterialsPage), typeof(TerraformingMarsMaterialsPage));
        Routing.RegisterRoute(nameof(TerraformingMarsSettingsPage), typeof(TerraformingMarsSettingsPage));
    }
}
