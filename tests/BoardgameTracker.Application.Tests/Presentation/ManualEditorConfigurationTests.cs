using System.Xml.Linq;
using BoardgameTracker.App.Games.ManualGames.Features.Settings;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class ManualEditorConfigurationTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "Scoring modes control visible options without resetting preferences")]
    [InlineData(ManualResultMode.None, ManualPointsMode.None, false, false, false)]
    [InlineData(ManualResultMode.None, ManualPointsMode.PerPlayer, true, false, false)]
    [InlineData(ManualResultMode.Cooperative, ManualPointsMode.Shared, true, false, false)]
    [InlineData(ManualResultMode.Cooperative, ManualPointsMode.None, false, false, false)]
    [InlineData(ManualResultMode.Winner, ManualPointsMode.None, false, true, false)]
    [InlineData(ManualResultMode.Winner, ManualPointsMode.PerPlayer, true, true, true)]
    [InlineData(ManualResultMode.Placements, ManualPointsMode.PerPlayer, true, true, true)]
    public async Task UpdateVisibleScoringOptionsAsync(ManualResultMode result, ManualPointsMode points, bool negative, bool ties, bool derivation) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameEnabledStoreFake store = new();
        ManualGameEditorViewModel editor = new(new(db, store), new(db, store), new(db, store), new EditorNavigationFake(), NullLogger<ManualGameEditorViewModel>.Instance);
        await editor.LoadAsync(null, Token);
        Assert.Equal(ManualResultMode.Placements, editor.ResultMode);
        Assert.Equal(ManualPointsMode.PerPlayer, editor.PointsMode);
        Assert.True(editor.AllowNegativePoints);
        Assert.True(editor.AllowTies);
        Assert.Equal(ManualPointsResultMode.Highest, editor.PointsResultMode);

        editor.ResultMode = result;
        editor.PointsMode = points;
        Assert.Equal(negative, editor.ShowNegativePoints);
        Assert.Equal(ties, editor.ShowTies);
        Assert.Equal(derivation, editor.ShowPointsResult);
        Assert.Equal(result == ManualResultMode.Cooperative ? 3 : 2, editor.PointsChoices.Count);
        Assert.True(editor.AllowNegativePoints);
        Assert.True(editor.AllowTies);
        Assert.Equal(ManualPointsResultMode.Highest, editor.PointsResultMode);
    }

    [Fact(DisplayName = "Leaving cooperative scoring resets shared points and notifies the affected bindings")]
    public async Task ResetSharedPointsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameEnabledStoreFake store = new();
        ManualGameEditorViewModel editor = new(new(db, store), new(db, store), new(db, store), new EditorNavigationFake(), NullLogger<ManualGameEditorViewModel>.Instance);
        await editor.LoadAsync(null, Token);
        editor.ResultMode = ManualResultMode.Cooperative;
        editor.PointsMode = ManualPointsMode.Shared;
        Assert.Equal(ManualPointsMode.Shared, editor.PointsMode);
        List<string?> changes = [];
        editor.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        editor.ResultMode = ManualResultMode.Winner;

        Assert.Equal(ManualPointsMode.PerPlayer, editor.PointsMode);
        Assert.Contains(nameof(editor.PointsChoices), changes);
        Assert.Contains(nameof(editor.PointsModeText), changes);
        Assert.Contains(nameof(editor.ShowPointsResult), changes);
    }

    [Fact(DisplayName = "Settings use three lookups and hide dependent rows")]
    public void SettingsUseThreeLookupsAndHideDependentRows() {
        XDocument page = AppPageHeaderTests.ReadPage("ManualGameEditorPage");
        Assert.Equal(3, page.Descendants().Count(element => (string?)element.Attribute("Style") == "{StaticResource SettingsLookup}"));
        foreach ((string label, string visibility) in new[] { ("AllowNegativePoints", "ShowNegativePoints"), ("AllowTies", "ShowTies"), ("ResultFromPoints", "ShowPointsResult") }) {
            string resource = "{x:Static res:AppResources." + label + "}";
            XElement row;
            if (label == "ResultFromPoints") {
                XElement item = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Text") == resource);
                row = item.Ancestors().First(element => element.Name.LocalName == "Grid");
                Assert.Equal("{StaticResource SettingsRow}", (string?)row.Attribute("Style"));
            } else {
                row = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Title") == resource);
                Assert.Equal("SettingsSwitchRow", row.Name.LocalName);
                Assert.Equal("{Binding " + label + "}", (string?)Assert.Single(row.Elements()).Attribute("IsToggled"));
            }
            Assert.Equal("{Binding " + visibility + "}", (string?)row.Attribute("IsVisible"));
            Assert.Null(row.Attribute("IsEnabled"));
        }
        XElement info = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Clicked") == "OnResultModeInfoClicked");
        Assert.Equal("{StaticResource IconButton}", (string?)info.Attribute("Style"));
        Assert.Equal("FlexLayout", info.Parent!.Name.LocalName);
        Assert.Equal("{x:Static res:AppResources.ManualResultModeLabel}", (string?)info.PreviousNode!.Parent!.Elements().First().Attribute("Text"));
        Assert.NotNull(info.Attribute("SemanticProperties.Description"));
        string[] sections = ["SettingsGeneral", "Scoring", "ManualPreparationSettings"];
        XElement[] headings = page.Descendants().Where(element => (string?)element.Attribute("Style") == "{StaticResource SettingsSectionTitle}").ToArray();
        Assert.Equal(sections.Select(section => "{x:Static res:AppResources." + section + "}"), headings.Select(element => (string?)element.Attribute("Text")));
        Assert.All(headings, heading => Assert.Empty(heading.Elements()));
        Assert.All(headings, heading => Assert.Contains(heading.Ancestors(), element => element.Name.LocalName == "ScrollView"));
        Assert.DoesNotContain(page.Descendants(), element => element.Name.LocalName == "TapGestureRecognizer");
        XElement chevron = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Source") == "icon_chevron.png");
        XElement palette = chevron.Parent!;
        Assert.Equal("{Binding CapturePlayerColors}", (string?)palette.Attribute("IsVisible"));
        Assert.Contains(palette.Elements(), element => (string?)element.Attribute("Text") == "{Binding ColorCount}");
        Assert.Contains(palette.Elements(), element => (string?)element.Attribute("Clicked") == "OnAllowedColorsClicked");
        foreach (string option in new[] { "CapturePlayerOrder", "CapturePlayerColors" }) {
            XElement control = Assert.Single(page.Descendants(), element => (string?)element.Attribute("IsToggled") == "{Binding " + option + "}");
            Assert.Equal("SettingsSwitchRow", control.Parent!.Name.LocalName);
            Assert.Equal("{x:Static res:AppResources." + option + "}", (string?)control.Parent.Attribute("Title"));
        }
    }

    [Theory(DisplayName = "Lookups stay beside labels and allow rows to grow")]
    [InlineData("ResultModeText")]
    [InlineData("PointsModeText")]
    [InlineData("PointsResultModeText")]
    public void LookupsStayBesideLabelsAndAllowRowsToGrow(string binding) {
        XDocument page = AppPageHeaderTests.ReadPage("ManualGameEditorPage");
        XElement lookup = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Text") == "{Binding " + binding + "}");
        XElement host = lookup.Parent!;
        XElement row = host.Parent!;
        Assert.Equal("1", (string?)host.Attribute("Grid.Column"));
        Assert.Null(host.Attribute("Grid.Row"));
        Assert.Null(host.Attribute("Grid.ColumnSpan"));
        Assert.Equal("{StaticResource SettingsLookupHost}", (string?)host.Attribute("Style"));
        Assert.Equal("{StaticResource SettingsLookup}", (string?)lookup.Attribute("Style"));
        Assert.Equal("*,Auto", (string?)row.Attribute("ColumnDefinitions"));
        Assert.Equal("{StaticResource SettingsRow}", (string?)row.Attribute("Style"));
        Assert.Null(row.Attribute("RowDefinitions"));
        Assert.Contains(row.Descendants(), element => element.Name.LocalName == "Label");
        foreach (XElement element in row.DescendantsAndSelf()) {
            Assert.Null(element.Attribute("HeightRequest"));
            Assert.Null(element.Attribute("MaximumHeightRequest"));
            Assert.Null(element.Attribute("MaxLines"));
        }
        Assert.DoesNotContain(row.Descendants(), element => (string?)element.Attribute("Wrap") == "Wrap");
    }

    [Fact(DisplayName = "Result information explains every mode and preserves the draft")]
    public async Task ResultInformationExplainsEveryModePreservesDraftAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameEnabledStoreFake store = new();
        ManualGameEditorViewModel editor = new(new(db, store), new(db, store), new(db, store), new EditorNavigationFake(), NullLogger<ManualGameEditorViewModel>.Instance);
        await editor.LoadAsync(null, Token);
        EventBoundaryTestHost page = EventBoundaryTests.Create("ManualGameEditorPage.xaml.cs", manualEditor: editor);
        foreach (ManualResultMode mode in Enum.GetValues<ManualResultMode>()) {
            editor.ResultMode = mode;
            await page.InvokeAsync("OnResultModeInfoClicked");
            Assert.Equal(AppResources.ManualResultModeInfo, page.Messages.Last());
            Assert.False(editor.IsModalDialogOpen);
            Assert.Equal(mode, editor.ResultMode);
        }
        foreach (string label in editor.ResultChoices)
            Assert.Contains(label, AppResources.ManualResultModeInfo);
        await page.InvokeAsync("OnResultModeClicked");
        Assert.Equal(ManualResultMode.Cooperative, editor.ResultMode);
        Assert.True(page.ResultChoiceWasModal);
        Assert.False(editor.IsModalDialogOpen);
    }
}
