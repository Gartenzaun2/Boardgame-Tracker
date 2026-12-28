using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.App.Resources.Localization;
using Microsoft.Maui.Controls.Shapes;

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
        IsVisible = Breakdown is { Layout: not SessionTimeBreakdownLayout.Hidden };
        if (!IsVisible || Breakdown is not { } breakdown)
            return;

        Children.Add(CreateHeading(breakdown));
        double[] fractions = breakdown.CalculateBarFractions();
        Children.Add(breakdown.Layout == SessionTimeBreakdownLayout.CompactRows
            ? CreateCompactRows(breakdown.Sections, fractions)
            : CreateFullWidthRows(breakdown.Sections, fractions));
    }

    private static View CreateHeading(SessionTimeBreakdown breakdown) {
        Label heading = new() {
            Text = breakdown.Heading,
            VerticalOptions = LayoutOptions.Center,
            LineBreakMode = LineBreakMode.WordWrap
        };
        heading.SetDynamicResource(StyleProperty, "SettingsSectionTitle");
        string explanation = breakdown.GetCompactExplanation();
        if (explanation.Length == 0)
            return heading;

        ImageButton info = new() {
            Source = "icon_info.png",
            Padding = 13,
            VerticalOptions = LayoutOptions.Center
        };
        info.SetDynamicResource(StyleProperty, "IconButton");
        info.SetDynamicResource(IconTint.ColorProperty, "TextSecondary");
        SemanticProperties.SetDescription(info, AppResources.SessionTimeBreakdownInfo);
        info.Clicked += async (_, _) => {
            if (Shell.Current?.CurrentPage is Page owner)
                await AppDialogPage.ShowAsync(owner, AppResources.SessionTimeBreakdownInfo, explanation, AppResources.Ok);
        };
        Grid header = new() {
            ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)],
            HorizontalOptions = LayoutOptions.Start
        };
        header.Add(heading);
        header.Add(info, 1);
        return header;
    }

    private static VerticalStackLayout CreateFullWidthRows(IReadOnlyList<SessionTimeSection> sections, double[] fractions) {
        VerticalStackLayout rows = new() { Spacing = 8 };
        for (int index = 0; index < sections.Count; index++) {
            SessionTimeSection section = sections[index];
            Grid row = new() {
                ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)],
                RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto)],
                ColumnSpacing = 8,
                RowSpacing = 4
            };
            row.Add(CreateLabel(section.Label));
            row.Add(CreateDuration(section.Duration), 1);
            Grid bar = CreateBar(fractions[index], section.ColorResource);
            Grid.SetColumnSpan(bar, 2);
            row.Add(bar, 0, 1);
            rows.Children.Add(row);
        }
        return rows;
    }

    private static Grid CreateCompactRows(IReadOnlyList<SessionTimeSection> sections, double[] fractions) {
        Grid rows = new() {
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)],
            ColumnSpacing = 8,
            RowSpacing = 4
        };
        for (int index = 0; index < sections.Count; index++) {
            SessionTimeSection section = sections[index];
            rows.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            rows.Add(CreateCompactLabel(section), 0, index);
            rows.Add(CreateBar(fractions[index], section.ColorResource), 1, index);
            rows.Add(CreateDuration(section.Duration), 2, index);
        }
        return rows;
    }

    private static View CreateCompactLabel(SessionTimeSection section) {
        if (section.Icon is string source) {
            Image icon = new() {
                Source = source,
                WidthRequest = 18,
                HeightRequest = 18,
                HorizontalOptions = LayoutOptions.Start,
                VerticalOptions = LayoutOptions.Center
            };
            icon.SetDynamicResource(IconTint.ColorProperty, section.ColorResource ?? "TextPrimary");
            AutomationProperties.SetIsInAccessibleTree(icon, true);
            SemanticProperties.SetDescription(icon, section.Label);
            return icon;
        }

        Label label = CreateLabel(section.ShortLabel ?? section.Label);
        if (section.ShortLabel is not null)
            SemanticProperties.SetDescription(label, section.Label);
        else
            label.MaximumWidthRequest = 120;
        return label;
    }

    private static Label CreateLabel(string text)
        => new() { Text = text, LineBreakMode = LineBreakMode.WordWrap, VerticalOptions = LayoutOptions.Center };

    private static Label CreateDuration(TimeSpan duration)
        => new() {
            Text = GameSessionDurationText.Format(duration),
            HorizontalTextAlignment = TextAlignment.End,
            VerticalOptions = LayoutOptions.Center
        };

    private static Grid CreateBar(double fraction, string? colorResource) {
        Grid bar = new() { HeightRequest = 7, VerticalOptions = LayoutOptions.Center };
        AutomationProperties.SetIsInAccessibleTree(bar, false);
        Border track = CreateRoundedBar("SurfaceSecondary");
        if (fraction > 0 && fraction < 1) {
            bar.ColumnDefinitions = [
                new(new GridLength(fraction, GridUnitType.Star)),
                new(new GridLength(1 - fraction, GridUnitType.Star))
            ];
            Grid.SetColumnSpan(track, 2);
        }
        bar.Add(track);
        if (fraction > 0)
            bar.Add(CreateRoundedBar(colorResource ?? "Primary"));
        return bar;
    }

    private static Border CreateRoundedBar(string colorResource) {
        Border bar = new() {
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(3.5) }
        };
        AutomationProperties.SetIsInAccessibleTree(bar, false);
        bar.SetDynamicResource(BackgroundColorProperty, colorResource);
        return bar;
    }
}
