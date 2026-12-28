using BoardgameTracker.App.Games.TerraformingMars;
using BoardgameTracker.App.Features.Games;
using BoardgameTracker.Application.Settings;
using BoardgameTracker.App.Features.Settings;
using BoardgameTracker.App.Persistence.SQLite;
using BoardgameTracker.App.Features.History.Export;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Application.History;
using BoardgameTracker.App.Games.ArkNova;
using BoardgameTracker.App.Games.ManualGames;
using BoardgameTracker.App.Features.Groups.CreateGroup;
using BoardgameTracker.App.Features.Groups.ListGroups;
using BoardgameTracker.App.Features.Groups.EditGroup;
using BoardgameTracker.App.Features.Games.ListGames;
using BoardgameTracker.App.Features.History;
using BoardgameTracker.App.Features.Settings.AppSettings;
using BoardgameTracker.App.Features.Settings.MyGames;
using Microsoft.Maui.Storage;
using BoardgameTracker.App.Features.Settings.Licenses;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Games;
using BoardgameTracker.Application.Groups.Colors;
using BoardgameTracker.App.Features.Groups.Colors;
using BoardgameTracker.App.LiveGames;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Settings.Navigation;
using BoardgameTracker.Application.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using BoardgameTracker.App.Features.Players.ListPlayers;
using BoardgameTracker.App.Features.Players.EditPlayer;
using BoardgameTracker.Application.Players;

namespace BoardgameTracker.App;

/// <summary>
/// Composition root for MAUI, EF Core, Application use cases, queries, pages and view models.
/// </summary>
public static class MauiProgram {
    public static MauiApp CreateMauiApp() {
        MauiAppBuilder builder = MauiApp.CreateBuilder();

        builder.UseMauiApp<App>();
        builder.Logging.AddProvider(new BoardgameTracker.App.Diagnostics.PlatformLogProvider());
#if DEBUG
        builder.Logging.AddDebug();
#endif
        builder.Services.AddSingleton<BoardgameTracker.App.Theming.ThemeManager>();
        builder.ConfigureMauiHandlers(handlers => {
#if ANDROID
            handlers.AddHandler<Shell, BoardgameTracker.App.Platforms.Android.ThemeShellRenderer>();
            handlers.AddHandler<BoardgameTracker.App.Presentation.Controls.NumberWheel, BoardgameTracker.App.Platforms.Android.NumberWheelHandler>();
#elif IOS
            handlers.AddHandler<Shell, BoardgameTracker.App.Platforms.iOS.ThemeShellRenderer>();
            handlers.AddHandler<BoardgameTracker.App.Presentation.Controls.NumberWheel, BoardgameTracker.App.Platforms.iOS.NumberWheelHandler>();
#endif
        });

        string databasePath = Path.Combine(
            FileSystem.AppDataDirectory,
            "boardgame-tracker.db");

        builder.Services.AddBoardgameTrackerSqlite(databasePath);

        builder.Services.AddSingleton<IGameContentLanguageStore, MauiGameContentLanguageStore>();
        builder.Services.AddSingleton<GameContentLanguagePreference>();
        builder.Services.AddTerraformingMars();
        builder.Services.AddArkNova();
        builder.Services.AddManualGames();
        builder.Services.AddSingleton<BgtFormat>();
        builder.Services.AddTransient<HistoryTransferQuery>();
        builder.Services.AddTransient<HistoryTransferUseCase>();
        builder.Services.AddSingleton<HistoryExportFileSaver>();
        builder.Services.AddSingleton<IHistoryExportTarget, SaveHistoryExportTarget>();
        builder.Services.AddSingleton<IHistoryExportTarget, ShareHistoryExportTarget>();
        builder.Services.AddTransient<HistoryExportFlow>();
        builder.Services.AddSingleton<HistoryTransferPersistence>();
        builder.Services.AddSingleton<DatabaseInitializer>();
        builder.Services.AddTransient<RunningSessionQuery>();
        builder.Services.AddSingleton(_ => new LiveGamePreferences(Preferences.Default));
#if LIVE_ACTIVITY
        if (OperatingSystem.IsIOSVersionAtLeast(27))
            builder.Services.AddSingleton<ILiveGameAdapter, IosLiveGameAdapter>();
        else
#endif
            builder.Services.AddSingleton<ILiveGameAdapter, UnavailableLiveGameAdapter>();
        builder.Services.AddSingleton<LiveGameCoordinator>();
        builder.Services.AddTransient<LiveGameNavigation>();

        // App, Shell and cached pages may retain their injected stateless queries.
        builder.Services.AddTransient<GroupsQuery>();
        builder.Services.AddTransient<GamesQuery>();
        builder.Services.AddSingleton<IGameEnabledStore>(_ => new MauiGameEnabledStore(Preferences.Default));
        builder.Services.AddTransient<SetGameEnabledUseCase>();
        builder.Services.AddTransient<MyGamesViewModel>();
        builder.Services.AddTransient<MyGamesPage>();
        builder.Services.AddTransient<StartupNavigationQuery>();
        builder.Services.AddTransient<GamesViewModel>();
        builder.Services.AddTransient<CreatePlayerUseCase>();
        builder.Services.AddTransient<PlayersQuery>();
        builder.Services.AddTransient<EditPlayerUseCase>();
        builder.Services.AddTransient<PlayerListViewModel>();
        builder.Services.AddTransient<PlayerListPage>();
        builder.Services.AddTransient<EditPlayerViewModel>();
        builder.Services.AddTransient<EditPlayerPage>();
        builder.Services.AddTransient<CreateGroupUseCase>();
        builder.Services.AddTransient<ReuseGroupUseCase>();
        builder.Services.AddSingleton<GamePlayerColorCatalog>();
        builder.Services.AddTransient<EditGroupUseCase>();
        builder.Services.AddTransient<AddGroupGameUseCase>();
        builder.Services.AddTransient<RemoveGroupGameUseCase>();
        builder.Services.AddTransient<RunningGameSessionUseCase>();
        builder.Services.AddTransient<OpenGameSessionQuery>();
        builder.Services.AddSingleton<IAppNavigationSettingsStore, MauiAppNavigationSettingsStore>();

        builder.Services.AddTransient<GroupListViewModel>();
        builder.Services.AddTransient<GroupListPage>();
        builder.Services.AddSingleton<GamesPage>();
        builder.Services.AddSingleton<HistoryPage>();
        builder.Services.AddTransient<CompletedGameSessionsQuery>();
        builder.Services.AddTransient<DeleteCompletedGameSessionUseCase>();
        builder.Services.AddTransient<HistoryDeletionFlow>();
        builder.Services.AddTransient<ResultNavigation>();
        builder.Services.AddSingleton<AppSettingsPage>();
        builder.Services.AddSingleton<ILicenseAssetReader, MauiLicenseAssetReader>();
        builder.Services.AddSingleton<LicenseTextService>();
        builder.Services.AddTransient<LicenseListViewModel>();
        builder.Services.AddTransient<LicenseListPage>();
        builder.Services.AddTransient<LicenseDetailViewModel>();
        builder.Services.AddTransient<LicenseDetailPage>();
        builder.Services.AddTransient<CreateGroupViewModel>();
        builder.Services.AddTransient<CreateGroupPage>();
        builder.Services.AddTransient<EditGroupViewModel>();
        builder.Services.AddTransient<EditGroupPage>();

        builder.Services.AddSingleton<INavigationService, ShellNavigationService>();
        builder.Services.AddSingleton<AppShell>();

        return builder.Build();
    }
}
