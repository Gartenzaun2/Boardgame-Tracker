using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Preparation;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Scoring;
using BoardgameTracker.App.LiveGames;
using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Application.Games.TerraformingMars.Persistence;
using BoardgameTracker.Application.Games.TerraformingMars.GameSessions;
using BoardgameTracker.Application.History;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Application.Games.TerraformingMars.History;
using BoardgameTracker.Application.Games.TerraformingMars.History.Transfer;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Features.Groups.Colors;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Result;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Running;
using BoardgameTracker.App.Games.TerraformingMars.Features.Settings;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Groups.Colors;
using Microsoft.Extensions.DependencyInjection;

namespace BoardgameTracker.App.Games.TerraformingMars;

/// <summary>Registers module operations and host entry points without coupling the other games to Terraforming Mars.</summary>
public static class TerraformingMarsServiceCollectionExtensions {
    public static IServiceCollection AddTerraformingMars(this IServiceCollection services) {
        services.AddSingleton(TerraformingMarsCatalog.LoadBuiltIn());
        services.AddSingleton<TerraformingMarsContent>();
        services.AddSingleton<ITerraformingMarsSettings, MauiTerraformingMarsSettings>();
        services.AddSingleton<IDatabaseInitializationStep, TerraformingMarsReferenceDataSeeder>();
        // The host retains this extension. Its stateless dependencies create a new context per operation.
        services.AddSingleton<ILiveGameExtension, TerraformingMarsLiveGameExtension>();
        services.AddTransient<TerraformingMarsGameSessionNavigationHandler>();
        services.AddSingleton<IGameTransferSchema, TerraformingMarsTransferSchema>();
        services.AddSingleton<IGameTransferPersistence>(_ => new TerraformingMarsTransferPersistence(
            AppResources.MarsPlanCategory, AppResources.MarsCorporationCategory));
        services.AddTransient<IGameSessionNavigationHandler, TerraformingMarsGameSessionNavigationHandler>();
        services.AddTransient<IGameSessionResumeHandler, TerraformingMarsGameSessionNavigationHandler>();
        services.AddTransient<IGameSettingsNavigation, TerraformingMarsSettingsNavigation>();
        services.AddSingleton(TerraformingMarsPlayerColors.Rules);
        services.AddSingleton(new GameColorPresentation(TerraformingMarsGame.Key, () => TerraformingMarsGame.Name));
        services.AddTransient<IHistoryDetailsQuery>(provider => new TerraformingMarsHistoryDetailsQuery(
            provider.GetRequiredService<TerraformingMarsContent>(),
            count => count == 1 ? AppResources.MarsOneGeneration : string.Format(AppResources.MarsGenerationCount, count)));
        services.AddTransient<TerraformingMarsPreparationQuery>();
        services.AddTransient<StartTerraformingMarsGameSessionUseCase>();
        services.AddTransient<TerraformingMarsRunningGameSessionUseCase>();
        services.AddTransient<TerraformingMarsSessionQuery>();
        services.AddTransient<TerraformingMarsScoringUseCase>();

        services.AddTransient<TerraformingMarsMaterialsViewModel>();
        services.AddTransient<TerraformingMarsMaterialsPage>();
        services.AddTransient<TerraformingMarsPreparationViewModel>();
        services.AddTransient<TerraformingMarsPreparationPage>();
        services.AddTransient<TerraformingMarsRunningViewModel>();
        services.AddTransient<TerraformingMarsRunningPage>();
        services.AddTransient<TerraformingMarsScoringViewModel>();
        services.AddTransient<TerraformingMarsScoringPage>();
        services.AddTransient<TerraformingMarsResultViewModel>();
        services.AddTransient<TerraformingMarsResultPage>();
        services.AddTransient<TerraformingMarsSettingsViewModel>();
        services.AddTransient<TerraformingMarsSettingsPage>();

        TerraformingMarsRoutes.Register();

        return services;
    }
}
