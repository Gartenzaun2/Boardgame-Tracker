using BoardgameTracker.App.Presentation.GameSessions;

namespace BoardgameTracker.App.Presentation.Controls;

/// <summary>Displays aligned durations and proportionate bars for the supplied session sections.</summary>
public sealed class SessionTimeBreakdownView : VerticalStackLayout {
    public static readonly BindableProperty BreakdownProperty = BindableProperty.Create(
        nameof(Breakdown), typeof(SessionTimeBreakdown), typeof(SessionTimeBreakdownView),
        propertyChanged: (owner, _, _) => ((SessionTimeBreakdownView)owner).UpdateBreakdown());

    public SessionTimeBreakdownView() {
        IsVisible = false;
        Spacing = 6;
    }

    public SessionTimeBreakdown? Breakdown {
        get => (SessionTimeBreakdown?)GetValue(BreakdownProperty);
        set => SetValue(BreakdownProperty, value);
    }

    private void UpdateBreakdown() {
        Children.Clear();
        IsVisible = Breakdown is { Sections.Count: > 0 };
        if (Breakdown is not { Sections.Count: > 0 } breakdown)
            return;

        Label heading = new() { Text = breakdown.Heading };
        heading.SetDynamicResource(StyleProperty, "SettingsSectionTitle");
        Children.Add(heading);

        // All rows share one auto-sized value column. The label can wrap independently of the bar.
        Grid rows = new() {
            ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Star)],
            ColumnSpacing = 8,
            RowSpacing = 6
        };
        double[] fractions = breakdown.CalculateBarFractions();
        for (int index = 0; index < breakdown.Sections.Count; index++) {
            SessionTimeSection section = breakdown.Sections[index];
            rows.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            rows.Add(new Label {
                Text = section.Label,
                LineBreakMode = LineBreakMode.WordWrap,
                VerticalOptions = LayoutOptions.Center
            }, 0, index);
            rows.Add(new Label {
                Text = GameSessionDurationText.Format(section.Duration),
                HorizontalTextAlignment = TextAlignment.End,
                VerticalOptions = LayoutOptions.Center
            }, 1, index);
            rows.Add(CreateBar(fractions[index], section.ColorResource), 2, index);
        }
        Children.Add(rows);
    }

    private static Grid CreateBar(double fraction, string? colorResource) {
        Grid bar = new() { HeightRequest = 6, VerticalOptions = LayoutOptions.Center };
        AutomationProperties.SetIsInAccessibleTree(bar, false);
        bar.SetDynamicResource(BackgroundColorProperty, "SurfaceSecondary");
        if (fraction > 0) {
            bar.ColumnDefinitions = [
                new(new GridLength(fraction, GridUnitType.Star)),
                new(new GridLength(1 - fraction, GridUnitType.Star))
            ];
            BoxView fill = new();
            AutomationProperties.SetIsInAccessibleTree(fill, false);
            fill.SetDynamicResource(BoxView.ColorProperty, colorResource ?? "Primary");
            bar.Add(fill);
        }
        return bar;
    }
}
