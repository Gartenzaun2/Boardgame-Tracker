using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Presentation.Controls;

/// <summary>Shows the previous result with one native action covering all of its content.</summary>
public sealed class LastGameSessionPreview : Grid {
    public static readonly BindableProperty DateTextProperty = BindableProperty.Create(
        nameof(DateText), typeof(string), typeof(LastGameSessionPreview), string.Empty, propertyChanged: OnPreviewChanged);
    public static readonly BindableProperty ResultTextProperty = BindableProperty.Create(
        nameof(ResultText), typeof(string), typeof(LastGameSessionPreview), string.Empty, propertyChanged: OnPreviewChanged);
    public static readonly BindableProperty HasLastGameSessionProperty = BindableProperty.Create(
        nameof(HasLastGameSession), typeof(bool), typeof(LastGameSessionPreview), false, propertyChanged: OnPreviewChanged);
    public static readonly BindableProperty ShowTrophyProperty = BindableProperty.Create(
        nameof(ShowTrophy), typeof(bool), typeof(LastGameSessionPreview), false, propertyChanged: OnPreviewChanged);

    private readonly Label _heading = new() { FontSize = 13, LineBreakMode = LineBreakMode.WordWrap };
    private readonly Label _result = new() { FontSize = 13, LineBreakMode = LineBreakMode.WordWrap };
    private readonly Grid _resultRow = new() { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)] };
    private readonly Image _trophy = new() { Source = "icon_trophy.png", Margin = new(0, 0, 6, 0) };
    private readonly Image _chevron = new() { Source = "icon_chevron.png" };

    // Keep native activation and focus without inheriting the app's outlined action style.
    private readonly Button _target = new() {
        Style = new Style(typeof(Button)),
        BackgroundColor = Colors.Transparent,
        BorderWidth = 0,
        Padding = 0,
        MinimumHeightRequest = 44
    };

    public LastGameSessionPreview() {
        ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)];
        ColumnSpacing = 6;
        _chevron.SetDynamicResource(StyleProperty, "NavigationChevron");
        _chevron.SetDynamicResource(IconTint.ColorProperty, "TextSecondary");
        _trophy.SetDynamicResource(StyleProperty, "NavigationChevron");
        _resultRow.Add(_trophy);
        _resultRow.Add(_result, 1);
        AutomationProperties.SetIsInAccessibleTree(_result, false);
        VerticalStackLayout text = new() {
            Spacing = 3,
            VerticalOptions = LayoutOptions.Center,
            Children = { _heading, _resultRow }
        };
        Add(text);
        this.Add(_chevron, 1);
        Grid.SetColumnSpan(_target, 2);
        Add(_target);
        UpdatePreview();
    }

    public string DateText {
        get => (string)GetValue(DateTextProperty);
        set => SetValue(DateTextProperty, value);
    }

    public string ResultText {
        get => (string)GetValue(ResultTextProperty);
        set => SetValue(ResultTextProperty, value);
    }

    public bool HasLastGameSession {
        get => (bool)GetValue(HasLastGameSessionProperty);
        set => SetValue(HasLastGameSessionProperty, value);
    }

    public bool ShowTrophy {
        get => (bool)GetValue(ShowTrophyProperty);
        set => SetValue(ShowTrophyProperty, value);
    }

    public event EventHandler Clicked {
        add => _target.Clicked += value;
        remove => _target.Clicked -= value;
    }

    private static void OnPreviewChanged(BindableObject owner, object oldValue, object newValue)
        => ((LastGameSessionPreview)owner).UpdatePreview();

    private void UpdatePreview() {
        string title = AppResources.PreviousGameSection + " ";
        _heading.FormattedText = new FormattedString {
            Spans = { new Span { Text = title }, new Span { Text = DateText, FontAttributes = FontAttributes.Bold } }
        };
        bool hasResult = HasLastGameSession && !string.IsNullOrEmpty(ResultText);
        _result.Text = ResultText;
        _resultRow.IsVisible = hasResult;
        _trophy.IsVisible = hasResult && ShowTrophy;
        _chevron.IsVisible = HasLastGameSession;
        _target.IsVisible = HasLastGameSession;
        AutomationProperties.SetIsInAccessibleTree(_heading, !HasLastGameSession);
        string description = title + DateText;
        if (hasResult)
            description += "\n" + (ShowTrophy ? string.Format(AppResources.PreviousGameWinnerFormat, ResultText) : ResultText);
        SemanticProperties.SetDescription(_target, description);
    }
}
