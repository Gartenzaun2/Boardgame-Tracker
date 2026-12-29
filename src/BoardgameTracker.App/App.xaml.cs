using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Settings.Navigation;
using BoardgameTracker.Application.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App;

/// <summary>
/// MAUI application bootstrap. It initializes the database before showing the Shell
/// and restores the last explicit navigation context when possible.
/// </summary>
public partial class App : Microsoft.Maui.Controls.Application {
    private readonly IServiceProvider _services;
    private readonly IAppNavigationSettingsStore _navigationSettingsStore;
    private readonly StartupNavigationQuery _startupNavigation;
    private readonly DatabaseInitializer _databaseInitializer;
    private readonly ILogger<App> _logger;
    private readonly IEnumerable<IGameSessionResumeHandler> _resumeHandlers;

    public App(
        IServiceProvider services,
        DatabaseInitializer databaseInitializer,
        ILogger<App> logger,
        BoardgameTracker.App.Theming.ThemeManager themes,
        IAppNavigationSettingsStore settings,
        IEnumerable<IGameSessionResumeHandler> resumeHandlers,
        StartupNavigationQuery startupNavigation) {
        InitializeComponent();
        themes.Apply(settings.Get().Theme, persist: false);
        // AppShell is constructed after InitializeComponent and theme application.
        // Resolving it lazily preserves resource/lifecycle ordering for its pages.
        _services = services;
        _navigationSettingsStore = settings;
        _startupNavigation = startupNavigation;
        _databaseInitializer = databaseInitializer;
        _logger = logger;
        _resumeHandlers = resumeHandlers;
    }

    /// <summary>MAUI requests a window at activation; show startup feedback and defer database/Shell initialization until it activates.</summary>
    protected override Window CreateWindow(IActivationState? activationState) {
        Window window = new(CreateStartupPage());

        async void OnActivated(object? sender, EventArgs args) {
            window.Activated -= OnActivated;
            await InitializeApplicationAsync(window);
        }

        window.Activated += OnActivated;
        window.Resumed += (_, _) => _ = _services.GetRequiredService<LiveGames.LiveGameCoordinator>().RefreshAsync();
        return window;
    }

    /// <summary>Stores the latest live display request that has not yet started navigation.</summary>
    private Guid? _pendingLiveGame;
    /// <summary>Becomes available to incoming requests after the initial navigation has finished.</summary>
    private AppShell? _readyShell;
    /// <summary>Gives one loop responsibility for opening requests that arrive across navigation awaits.</summary>
    private bool _openingLiveGame;

    /// <summary>Accepts a live game link even while the application is starting.</summary>
    /// <remarks>
    /// A request pending at startup route selection takes precedence over session restoration.
    /// If a link arrives during restoration, <c>NavigationReady</c> picks it up afterwards.
    /// While one link opens, later links replace the pending ID and the active loop opens the latest one.
    /// </remarks>
    internal void OpenLiveGame(Guid id) {
        _pendingLiveGame = id;
        if (_readyShell is not null)
            _ = OpenPendingAsync(_readyShell);
    }

    private async Task<bool> OpenPendingAsync(AppShell shell) {
        if (_openingLiveGame)
            return false;
        _openingLiveGame = true;
        bool opened = false;
        try {
            while (_pendingLiveGame is Guid id) {
                _pendingLiveGame = null;
                try {
                    opened |= await _services.GetRequiredService<LiveGames.LiveGameNavigation>().OpenAsync(shell, id);
                } catch (Exception exception) {
                    _logger.LogWarning(exception, "Could not open the requested live game.");
                }
            }
        } finally {
            _openingLiveGame = false;
        }
        return opened;
    }

    private void NavigationReady(AppShell shell) {
        shell.EnableNavigationMemory();
        _readyShell = shell;
        if (_pendingLiveGame.HasValue)
            _ = OpenPendingAsync(shell);
    }

    private async Task InitializeApplicationAsync(Window window) {
        string stage = "database initialization";
        try {
            await _databaseInitializer.InitializeAsync();
            _ = _services.GetRequiredService<LiveGames.LiveGameCoordinator>().RestoreAsync();
            stage = "Shell creation";
            AppShell shell = _services.GetRequiredService<AppShell>();

            AppNavigationSettings state = _navigationSettingsStore.Get();

            stage = "startup navigation resolution";
            StartupNavigation startup = await _startupNavigation.ResolveAsync(state);
            window.Page = shell;
            if (_pendingLiveGame.HasValue) {
                if (!await OpenPendingAsync(shell))
                    await shell.NavigateToMainSectionAsync(AppMainSection.Play, remember: false);
                NavigationReady(shell);
                return;
            }
            if (startup.Resume is OpenGameSession rememberedGameSession) {
                IGameSessionResumeHandler? handler = _resumeHandlers.FirstOrDefault(candidate => candidate.CanHandle(rememberedGameSession.GameKey));
                if (handler is not null) {
                    stage = "session restoration";
                    await handler.ResumeAsync(shell, rememberedGameSession);
                    NavigationReady(shell);
                    return;
                }

                state = state with { LastGameSessionId = null };
                _navigationSettingsStore.Save(state);
            }

            stage = "main section navigation";
            await shell.NavigateToMainSectionAsync(startup.Section, remember: false);
            NavigationReady(shell);
        } catch (Exception exception) {
            _logger.LogCritical(exception, "Application startup failed during {StartupStage}.", stage);
            window.Page = CreateStartupErrorPage(window, exception);
        }
    }

    private static ContentPage CreateStartupPage()
        => new() {
            Content = new Grid {
                Children = {
                    new VerticalStackLayout {
                        HorizontalOptions = LayoutOptions.Center,
                        VerticalOptions = LayoutOptions.Center,
                        Spacing = 16,
                        Children = {
                            new ActivityIndicator {
                                IsRunning = true,
                                WidthRequest = 32,
                                HeightRequest = 32
                            },
                            new Label {
                                Text = AppResources.Initializing,
                                HorizontalTextAlignment = TextAlignment.Center
                            }
                        }
                    }
                }
            }
        };

    private ContentPage CreateStartupErrorPage(Window window, Exception exception) {
        VerticalStackLayout content = new() {
            VerticalOptions = LayoutOptions.Center,
            Spacing = 12,
            Children = {
                new Label {
                    Text = AppResources.StartupErrorTitle,
                    FontSize = 24,
                    FontAttributes = FontAttributes.Bold
                },
                new Label { Text = AppResources.StartupErrorMessage }
            }
        };

        Button retryButton = new() {
            Text = AppResources.Retry,
            HorizontalOptions = LayoutOptions.Start
        };
        retryButton.Clicked += async (_, _) => {
            retryButton.IsEnabled = false;
            window.Page = CreateStartupPage();
            await InitializeApplicationAsync(window);
        };
        content.Children.Add(retryButton);

#if DEBUG
        content.Children.Add(new Label {
            Text = AppResources.TechnicalDetails,
            FontAttributes = FontAttributes.Bold,
            Margin = new Thickness(0, 12, 0, 0)
        });
        content.Children.Add(new ScrollView {
            MaximumHeightRequest = 260,
            Content = new Label {
                Text = exception.ToString(),
                FontSize = 11
            }
        });
#endif

        return new ContentPage {
            Padding = 24,
            Content = content
        };
    }
}
