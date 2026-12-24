namespace BoardgameTracker.App.Presentation.Controls;

/// <summary>Both spans wrap together and inherit the card's foreground.</summary>
public sealed class PlayerName : Label {
    public static readonly BindableProperty PlayerProperty = BindableProperty.Create(nameof(Player), typeof(string),
        typeof(PlayerName), string.Empty, propertyChanged: UpdateText);
    public static readonly BindableProperty ColorNameProperty = BindableProperty.Create(nameof(ColorName), typeof(string),
        typeof(PlayerName), string.Empty, propertyChanged: UpdateText);

    public string Player { get => (string)GetValue(PlayerProperty); set => SetValue(PlayerProperty, value); }
    public string ColorName { get => (string)GetValue(ColorNameProperty); set => SetValue(ColorNameProperty, value); }

    private static void UpdateText(BindableObject view, object oldValue, object newValue) {
        PlayerName label = (PlayerName)view;
        FormattedString text = new();
        text.Spans.Add(new Span { Text = label.Player, FontAttributes = FontAttributes.Bold, FontSize = 16 });
        if (!string.IsNullOrEmpty(label.ColorName))
            text.Spans.Add(new Span { Text = $" ({label.ColorName})", FontAttributes = FontAttributes.None, FontSize = 12 });
        label.FormattedText = text;
    }
}
