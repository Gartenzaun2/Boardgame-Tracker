using BoardgameTracker.Core.Games;
using System.Collections.ObjectModel;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Features.Games.ListGames;

/// <summary>Lists available games and marks rows that have a navigation handler for the current game key.</summary>
public partial class GamesViewModel : ObservableObject {
    private readonly GamesQuery _gamesQuery;
    private readonly IEnumerable<IGameSessionNavigationHandler> _gameSessionNavigationHandlers;
    private readonly ILogger<GamesViewModel> _logger;

    public GamesViewModel(GamesQuery gamesQuery, IEnumerable<IGameSessionNavigationHandler> gameSessionNavigationHandlers, ILogger<GamesViewModel> logger) {
        _gamesQuery = gamesQuery;
        _gameSessionNavigationHandlers = gameSessionNavigationHandlers;
        _logger = logger;
    }

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public ObservableCollection<GameSelectionRow> Games { get; } = [];

    public async Task LoadAsync(CancellationToken cancellationToken = default) {
        if (IsBusy)
            return;

        IsBusy = true;
        ErrorMessage = null;

        try {
            IReadOnlyList<GameSelectionOverview> games = await _gamesQuery.ListEnabledForSelectionAsync(cancellationToken);
            Games.Clear();
            foreach (GameSelectionOverview game in games) {
                IGameSessionNavigationHandler? handler = _gameSessionNavigationHandlers.SingleOrDefault(handler => handler.CanHandle(game.Game.Key));
                Games.Add(new(game.Game, game.HasOpenGameSessions, handler != null));
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load games.");
            ErrorMessage = AppResources.LoadGamesFailed;
        } finally {
            IsBusy = false;
        }
    }
}

public sealed class GameSelectionRow(Game game, bool hasOpenGameSessions, bool canOpen) {
    public string Key => game.Key;
    public string Name => game.Name;
    public bool HasOpenGameSessions => hasOpenGameSessions;
    public bool CanOpen => canOpen;
}
