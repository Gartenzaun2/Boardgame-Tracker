using System.Xml.Linq;
using BoardgameTracker.App.Games.ManualGames.Features.Settings;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class ManualEditorConfigurationTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(ManualResultMode.None, ManualPointsMode.None, false, false, false)]
    [InlineData(ManualResultMode.None, ManualPointsMode.PerPlayer, true, false, false)]
    [InlineData(ManualResultMode.Cooperative, ManualPointsMode.Shared, true, false, false)]
    [InlineData(ManualResultMode.Cooperative, ManualPointsMode.None, false, false, false)]
    [InlineData(ManualResultMode.Winner, ManualPointsMode.None, false, true, false)]
    [InlineData(ManualResultMode.Winner, ManualPointsMode.PerPlayer, true, true, true)]
    [InlineData(ManualResultMode.Placements, ManualPointsMode.PerPlayer, true, true, true)]
    public async Task Context_UpdatesVisibleOptionsAndSharedChoice(ManualResultMode result, ManualPointsMode points, bool negative, bool ties, bool derivation) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        TestGameEnabledStore store = new();
        ManualGameEditorViewModel editor = new(new(db, store), new(db, store), new(db, store), new EditorNavigationFake(), NullLogger<ManualGameEditorViewModel>.Instance);
        await editor.LoadAsync(null, Token);
        Assert.Equal(ManualResultMode.Placements, editor.ResultMode);
        Assert.Equal(ManualPointsMode.PerPlayer, editor.PointsMode);
        Assert.True(editor.AllowNegativePoints && editor.AllowTies);
        Assert.Equal(ManualPointsResultMode.Highest, editor.PointsResultMode);
        List<string?> changes = [];
        editor.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        editor.ResultMode = result;
        editor.PointsMode = points;
        Assert.Equal(negative, editor.ShowNegativePoints);
        Assert.Equal(ties, editor.ShowTies);
        Assert.Equal(derivation, editor.ShowPointsResult);
        Assert.Equal(result == ManualResultMode.Cooperative ? 3 : 2, editor.PointsChoices.Count);
        Assert.True(editor.AllowNegativePoints && editor.AllowTies);
        Assert.Equal(ManualPointsResultMode.Highest, editor.PointsResultMode);
        editor.ResultMode = ManualResultMode.Cooperative;
        editor.PointsMode = ManualPointsMode.Shared;
        changes.Clear();
        editor.ResultMode = ManualResultMode.Winner;
        Assert.Equal(ManualPointsMode.PerPlayer, editor.PointsMode);
        Assert.Contains(nameof(editor.PointsChoices), changes);
        Assert.Contains(nameof(editor.PointsModeText), changes);
        Assert.Contains(nameof(editor.ShowPointsResult), changes);
    }

    [Fact]
    public void Settings_UseThreeLookupsAndHideDependentRows() {
        XDocument page = AppPageHeaderTests.ReadPage("ManualScoringSettingsPage");
        Assert.Equal(3, page.Descendants().Count(element => element.Name.LocalName == "Button"));
        foreach ((string label, string visibility) in new[] { ("AllowNegativePoints", "ShowNegativePoints"), ("AllowTies", "ShowTies"), ("ResultFromPoints", "ShowPointsResult") }) {
            XElement item = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Text") == "{x:Static res:AppResources." + label + "}");
            XElement row = item.Ancestors().First(element => element.Name.LocalName == "Grid");
            Assert.Equal("{Binding " + visibility + "}", (string?)row.Attribute("IsVisible"));
            Assert.Equal("{StaticResource SettingsRow}", (string?)row.Attribute("Style"));
            Assert.Null(row.Attribute("IsEnabled"));
        }
        XElement info = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Clicked") == "OnResultModeInfoClicked");
        Assert.Equal("{StaticResource IconButton}", (string?)info.Attribute("Style"));
        Assert.Equal("FlexLayout", info.Parent!.Name.LocalName);
        Assert.Equal("{x:Static res:AppResources.ManualResultModeLabel}", (string?)info.PreviousNode!.Parent!.Elements().First().Attribute("Text"));
        Assert.NotNull(info.Attribute("SemanticProperties.Description"));
        XDocument preparation = AppPageHeaderTests.ReadPage("ManualPreparationSettingsPage");
        Assert.Equal(2, preparation.Descendants().Count(element => element.Name.LocalName == "Switch"));
        Assert.DoesNotContain(page.Descendants(), element => (string?)element.Attribute("IsToggled") is "{Binding CapturePlayerOrder}" or "{Binding CapturePlayerColors}");
    }

    [Fact]
    public async Task ResultInfo_ExplainsAllModesIndependentlyAndPreservesDraft() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        TestGameEnabledStore store = new();
        ManualGameEditorViewModel editor = new(new(db, store), new(db, store), new(db, store), new EditorNavigationFake(), NullLogger<ManualGameEditorViewModel>.Instance);
        await editor.LoadAsync(null, Token);
        EventBoundaryTestHost page = EventBoundaryTests.Create("ManualScoringSettingsPage.xaml.cs", manualEditor: editor);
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
