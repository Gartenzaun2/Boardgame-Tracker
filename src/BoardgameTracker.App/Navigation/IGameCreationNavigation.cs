namespace BoardgameTracker.App.Navigation;

/// <summary>Lets the catalog open the manual game editor without knowing its Shell route. The creating module supplies the destination.</summary>
public interface IGameCreationNavigation {
    Task NavigateToCreationAsync();
}
