using System.Collections.ObjectModel;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Features.Games.ListGames;

/// <summary>Lists available games and marks rows that have a navigation handler for the current game key.</summary>
public partial class GamesViewModel : ObservableObject {
    private readonly PlayOverviewQuery _playOverviewQuery;
    private readonly IEnumerable<IGameSessionNavigationHandler> _gameSessionNavigationHandlers;
    private readonly ILogger<GamesViewModel> _logger;

    public GamesViewModel(PlayOverviewQuery playOverviewQuery, IEnumerable<IGameSessionNavigationHandler> gameSessionNavigationHandlers, ILogger<GamesViewModel> logger) {
        _playOverviewQuery = playOverviewQuery;
        _gameSessionNavigationHandlers = gameSessionNavigationHandlers;
        _logger = logger;
    }

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    public ObservableCollection<PlayGameRow> Games { get; } = [];

    public async Task LoadAsync(CancellationToken cancellationToken = default) {
        if (IsBusy)
            return;

        IsBusy = true;
        ErrorMessage = null;

        try {
            IReadOnlyList<PlayGame> games = await _playOverviewQuery.ListAsync(cancellationToken);
            Games.Clear();
            foreach (PlayGame game in games) {
                IGameSessionNavigationHandler? handler = _gameSessionNavigationHandlers.SingleOrDefault(handler => handler.CanHandle(game.Game.Key));
                Games.Add(new(game.Game.Key, game.Game.Name, game.HasOpenSession, handler is not null));
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load games.");
            ErrorMessage = AppResources.LoadGamesFailed;
        } finally {
            IsBusy = false;
        }
    }
}

public sealed record PlayGameRow(string Key, string Name, bool HasOpenSession, bool CanOpen);
