using BoardgameTracker.Core.Games.ArkNova;

namespace BoardgameTracker.App.Games.ArkNova;

/// <summary>Shared icon-first display for persisted card data, including repeated symbols.</summary>
public sealed class ArkNovaSpecialCardView : ContentView {
    public static readonly BindableProperty CardNameProperty = BindableProperty.Create(nameof(CardName), typeof(string),
        typeof(ArkNovaSpecialCardView), string.Empty, propertyChanged: (bindable, _, _) => ((ArkNovaSpecialCardView)bindable).Refresh());
    public static readonly BindableProperty SymbolsProperty = BindableProperty.Create(nameof(Symbols), typeof(IReadOnlyList<ArkNovaCardSymbol>),
        typeof(ArkNovaSpecialCardView), Array.Empty<ArkNovaCardSymbol>(), propertyChanged: (bindable, _, _) => ((ArkNovaSpecialCardView)bindable).Refresh());
    public string CardName {
        get => (string)GetValue(CardNameProperty);
        set => SetValue(CardNameProperty, value);
    }

    public IReadOnlyList<ArkNovaCardSymbol> Symbols {
        get => (IReadOnlyList<ArkNovaCardSymbol>)GetValue(SymbolsProperty);
        set => SetValue(SymbolsProperty, value);
    }

    private void Refresh() {
        HorizontalStackLayout icons = new() { Spacing = 3, VerticalOptions = LayoutOptions.Center };
        foreach (ArkNovaCardSymbol symbol in Symbols) {
            Image image = new() { Source = ArkNovaCardSymbolPresentation.Image(symbol), WidthRequest = 26, HeightRequest = 26, Aspect = Aspect.AspectFit };
            SemanticProperties.SetDescription(image, ArkNovaCardSymbolPresentation.Name(symbol));
            icons.Add(image);
        }
        Label name = new() { Text = CardName, FontSize = 14, FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center };
        name.SetDynamicResource(Label.TextColorProperty, "TextPrimary");
        Grid grid = new() { ColumnSpacing = Symbols.Count == 0 ? 0 : 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        grid.Add(icons);
        grid.Add(name, 1);
        Content = grid;
    }
}
