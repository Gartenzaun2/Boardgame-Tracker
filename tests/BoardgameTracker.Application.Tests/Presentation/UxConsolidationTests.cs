using System.Reflection;
using System.Xml.Linq;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class UxConsolidationTests {
    private static string Resource(string name) {
        using StreamReader reader = new(typeof(UxConsolidationTests).Assembly.GetManifestResourceStream("UxConsolidation." + name)!);
        return reader.ReadToEnd();
    }

    [Fact(DisplayName = "Scoring navigation and card selection have disjoint touch surfaces")]
    public void ScoringNavigationAndCardSelectionHaveDisjointTouchSurfaces() {
        XDocument page = AppPageHeaderTests.ReadPage("ArkNovaScoringPage");
        XElement playerTap = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Tapped") == "OnPlayerTapped");
        XElement cardTap = Assert.Single(page.Descendants(), element =>
            (string?)element.Attribute("Command") == "{Binding Source={x:Reference Page}, Path=ViewModel.OpenSpecialCardPickerCommand, x:DataType=vm:ArkNovaScoringPage}");
        Assert.Equal("{Binding .}", (string?)cardTap.Attribute("CommandParameter"));
        XElement playerSurface = playerTap.Parent!.Parent!;
        XElement cardSurface = cardTap.Parent!.Parent!;
        Assert.Same(playerSurface.Parent, cardSurface.Parent);
        Assert.NotSame(playerSurface, cardSurface);
        Assert.Equal("1", (string?)cardSurface.Attribute("Grid.Column"));
        Assert.Contains(playerSurface.Descendants(), element => (string?)element.Attribute("Source") == "icon_chevron.png");
        Assert.DoesNotContain(cardSurface.Descendants(), element => (string?)element.Attribute("Source") == "icon_chevron.png");
        Assert.Equal("Border", cardSurface.Name.LocalName);
        Assert.Equal("Transparent", (string?)cardSurface.Attribute("BackgroundColor"));
        Assert.Equal("Center", (string?)cardSurface.Attribute("VerticalOptions"));
        Assert.Equal("3", (string?)cardSurface.Attribute("Padding"));
        XElement icon = Assert.Single(cardSurface.Elements(), element => element.Name.LocalName == "Image");
        Assert.Equal("icon_special_card.png", (string?)icon.Attribute("Source"));
        Assert.Equal("Center", (string?)icon.Attribute("HorizontalOptions"));
        Assert.Equal("Center", (string?)icon.Attribute("VerticalOptions"));
        Assert.DoesNotContain(icon.Attributes(), attribute => attribute.Name.LocalName == "IconTint.Color");
        XDocument svg = XDocument.Parse(Resource("icon_special_card.svg"));
        Assert.Equal(3, svg.Descendants().Count(element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == "#FFFFFF"));
    }

    [Fact(DisplayName = "Settings link directly to licenses with shared lookup styling")]
    public void SettingsLinkDirectlyLicensesWithSharedLookupStyling() {
        XDocument page = AppPageHeaderTests.ReadPage("AppSettingsPage");
        Assert.All(page.Descendants().Where(element => element.Name.LocalName == "Border"),
            border => Assert.Equal("{StaticResource SettingsLookupFrame}", (string?)border.Attribute("Style")));
        IEnumerable<XElement> headings = page.Descendants().Where(element => (string?)element.Attribute("Style") == "{StaticResource SettingsSectionTitle}");
        Assert.Equal(new[] { "{x:Static res:AppResources.SettingsGeneral}", "{x:Static res:AppResources.GamesSection}", "{x:Static res:AppResources.AboutLegal}" }, headings.Select(element => (string?)element.Attribute("Text")));
        IEnumerable<XElement> choices = page.Descendants().Where(element => (string?)element.Attribute("Style") == "{StaticResource SettingsLookup}");
        Assert.Equal(new[] { "OnLanguageClicked", "OnThemeClicked" }, choices.Select(element => (string?)element.Attribute("Clicked")));
        Assert.Contains(page.Descendants(), element => (string?)element.Attribute("Tapped") == "OnLicensesClicked");
        XDocument games = AppPageHeaderTests.ReadPage("MyGamesPage");
        Assert.DoesNotContain(games.Descendants(), element => element.Name.LocalName == "Switch");
        Assert.Contains(games.Descendants(), element => (string?)element.Attribute("Command") == "{Binding Source={x:Reference Page}, Path=ViewModel.OpenSettingsCommand, x:DataType=local:MyGamesPage}"
            && (string?)element.Attribute("CommandParameter") == "{Binding .}");
    }

    [Fact(DisplayName = "Game settings retain bindings, information and navigation")]
    public void GameSettingsRetainBindingsInformationNavigation() {
        XDocument page = AppPageHeaderTests.ReadPage("ArkNovaSettingsPage");
        Assert.All(page.Descendants().Where(element => element.Name.LocalName == "Border"),
            border => Assert.Equal("{StaticResource SettingsLookupFrame}", (string?)border.Attribute("Style")));
        Assert.Equal(new[] { "{Binding IsEnabled, Mode=OneWay}", "{Binding CaptureReputation}", "{Binding UseOldScoring}" },
            page.Descendants().Where(element => element.Name.LocalName == "Switch").Select(element => (string?)element.Attribute("IsToggled")));
        Assert.Contains(page.Descendants(), element => (string?)element.Attribute("Clicked") == "OnMaterialInfoClicked");
        XElement material = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Clicked") == "OnContentLanguageClicked");
        Assert.Equal("{Binding SelectedContentLanguage.Name}", (string?)material.Attribute("Text"));
        Assert.Equal("{StaticResource SettingsLookup}", (string?)material.Attribute("Style"));
        foreach (string action in new[] { "OnSpecialCardsClicked", "OnPhotoDatasetClicked" }) {
            XElement tap = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Tapped") == action);
            Assert.Contains(tap.Parent!.Parent!.Elements(), element => (string?)element.Attribute("Source") == "icon_chevron.png");
        }
        foreach (string screen in new[] { "AppSettingsPage", "ArkNovaSettingsPage" }) {
            XDocument document = AppPageHeaderTests.ReadPage(screen);
            Assert.Contains(document.Descendants(), element => (string?)element.Attribute("Style") == "{StaticResource SettingsPageBody}");
            Assert.Contains(document.Descendants(), element => (string?)element.Attribute("Style") == "{StaticResource SettingsContent}");
        }
    }

    [Fact(DisplayName = "Lookup arrow is part of the shared button rather than aseparate touch target")]
    public void LookupArrowIsPartOfTheSharedButtonRatherThanASeparateTouchTarget() {
        using StreamReader reader = new(typeof(UxConsolidationTests).Assembly.GetManifestResourceStream("ThemeContract.App.xaml")!);
        XDocument styles = XDocument.Parse(reader.ReadToEnd());
        XNamespace x = "http://schemas.microsoft.com/winfx/2009/xaml";
        XElement lookup = Assert.Single(styles.Descendants(), element => (string?)element.Attribute(x + "Key") == "SettingsLookup");
        Assert.Equal("Button", (string?)lookup.Attribute("TargetType"));
        Assert.Contains(lookup.Elements(), setter => (string?)setter.Attribute("Property") == "ImageSource" && (string?)setter.Attribute("Value") == "icon_lookup_down.png");
        Assert.Contains(lookup.Elements(), setter => (string?)setter.Attribute("Property") == "ContentLayout" && (string?)setter.Attribute("Value") == "Right,4");
        foreach (string screen in new[] { "AppSettingsPage", "ArkNovaSettingsPage" }) {
            XDocument page = AppPageHeaderTests.ReadPage(screen);
            Assert.DoesNotContain(page.Descendants(), element => (string?)element.Attribute("Source") == "icon_lookup_down.png");
        }
    }

    [Fact(DisplayName = "Compact lookups preserve a single accessible 44 dp target")]
    public void CompactLookupsPreserveSingleAccessible44DpTarget() {
        using StreamReader reader = new(typeof(UxConsolidationTests).Assembly.GetManifestResourceStream("ThemeContract.App.xaml")!);
        XDocument document = XDocument.Parse(reader.ReadToEnd());
        XNamespace x = "http://schemas.microsoft.com/winfx/2009/xaml";
        XElement Style(string key) => Assert.Single(document.Descendants(), element => (string?)element.Attribute(x + "Key") == key);
        string Value(string key, string property) => Assert.Single(Style(key).Elements(), element => (string?)element.Attribute("Property") == property).Attribute("Value")!.Value;
        Assert.Equal("21", Value("SettingsSectionTitle", "FontSize"));
        Assert.Equal("16", Value("SettingsItemLabel", "FontSize"));
        Assert.Equal("{DynamicResource TextPrimary}", Value("SettingsItemLabel", "TextColor"));
        Assert.Equal("13", Value("SettingsHintLabel", "FontSize"));
        Assert.Equal("15", Value("SettingsLookup", "FontSize"));
        Assert.Equal("175", Value("SettingsLookupHost", "WidthRequest"));
        Assert.Equal("44", Value("SettingsLookupHost", "MinimumHeightRequest"));
        Assert.Equal("Center", Value("SettingsLookupHost", "VerticalOptions"));
        Assert.Equal("44", Value("SettingsLookup", "MinimumHeightRequest"));
        Assert.Equal("40", Value("SettingsLookupFrame", "MinimumHeightRequest"));
        Assert.Equal("0,2", Value("SettingsLookupFrame", "Margin"));
        Assert.Equal("True", Value("SettingsLookupFrame", "InputTransparent"));
        Assert.Equal("False", Value("SettingsLookupFrame", "AutomationProperties.IsInAccessibleTree"));
        Assert.Equal("Transparent", Value("SettingsLookup", "BackgroundColor"));
        Assert.Equal("0", Value("SettingsLookup", "BorderWidth"));
        Assert.Equal("WordWrap", Value("SettingsLookup", "LineBreakMode"));
        Assert.DoesNotContain(Style("SettingsLookup").Elements(), setter => (string?)setter.Attribute("Property") is "HeightRequest" or "MaximumHeightRequest");
        foreach (string screen in new[] { "AppSettingsPage", "ArkNovaSettingsPage" }) {
            XDocument page = AppPageHeaderTests.ReadPage(screen);
            XElement[] buttons = page.Descendants().Where(element => (string?)element.Attribute("Style") == "{StaticResource SettingsLookup}").ToArray();
            Assert.Equal(screen == "AppSettingsPage" ? 2 : 1, buttons.Length);
            foreach (XElement button in buttons) {
                Assert.Equal("{StaticResource SettingsLookupHost}", (string?)button.Parent!.Attribute("Style"));
                Assert.Equal(2, button.Parent.Elements().Count());
                Assert.NotNull(button.Attribute("Clicked"));
                Assert.NotNull(button.Attribute("SemanticProperties.Description"));
                Assert.DoesNotContain(button.Parent.Descendants(), element => element.Name.LocalName == "TapGestureRecognizer");
            }
        }
    }

    [Theory(DisplayName = "Switch explanations open from the adjacent info action")]
    [InlineData("CaptureReputation", "CaptureReputationHint", "OnCaptureReputationInfoClicked")]
    [InlineData("UseOldScoring", "OldScoringDisplayHint", "OnOldScoringInfoClicked")]
    public void SwitchExplanationsOpenFromAdjacentInfoAction(string setting, string hint, string action) {
        XDocument page = AppPageHeaderTests.ReadPage("ArkNovaSettingsPage");
        XElement row = Assert.Single(page.Descendants(), element => (string?)element.Attribute("InfoClicked") == action);
        Assert.Equal("SettingsSwitchRow", row.Name.LocalName);
        Assert.Equal("{x:Static res:AppResources." + hint + "}", (string?)row.Attribute("InfoText"));
        XElement toggle = Assert.Single(row.Elements(), element => element.Name.LocalName == "Switch");
        Assert.Equal("{Binding " + setting + "}", (string?)toggle.Attribute("IsToggled"));
        Assert.Null(row.Attribute("Hint"));
        Assert.DoesNotContain(page.Descendants(), element => element.Name.LocalName == "Label" && (string?)element.Attribute("Text") == "{x:Static res:AppResources." + hint + "}");
        XElement locked = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Hint") == "{x:Static res:AppResources.GameDisableBlocked}");
        Assert.Equal("{Binding IsLocked}", (string?)locked.Attribute("ShowHint"));
        Assembly assembly = typeof(UxConsolidationTests).Assembly;
        string resource = Assert.Single(assembly.GetManifestResourceNames(), name => name.EndsWith("ArkNovaSettingsPage.xaml.cs", StringComparison.Ordinal));
        using StreamReader source = new(assembly.GetManifestResourceStream(resource)!);
        Assert.Contains("AppResources." + hint + ", AppResources.Ok", source.ReadToEnd());
    }

    [Fact(DisplayName = "Settings keep the centered switch and information button in separate touch targets")]
    public void SettingsSeparateSwitchAndInfo() {
        string row = Resource("SettingsSwitchRow.cs");
        Assert.Contains("icon_info.png", row);
        Assert.Contains("SetDynamicResource(StyleProperty, \"IconButton\")", row);
        Assert.Contains("SetDynamicResource(StyleProperty, \"SettingsRow\")", row);
        Assert.Contains("row.Add(_info, 1);", row);
        Assert.Contains("row.Add(_switchHost, 2);", row);
        Assert.Contains("_switchHost.Add(value);", row);
        Assert.Contains("Grid.SetColumnSpan(_title, _info.IsVisible ? 1 : 2);", row);
        Assert.Contains("value.VerticalOptions = LayoutOptions.Center", row);
        Assert.Contains("SemanticProperties.SetDescription(value, Title)", row);
    }

    [Fact(DisplayName = "Mars separates tracking from material and hides drafting without generations")]
    public void MarsGroupsSettings() {
        XDocument page = AppPageHeaderTests.ReadPage("TerraformingMarsSettingsPage");
        IEnumerable<XElement> headings = page.Descendants().Where(element => (string?)element.Attribute("Style") == "{StaticResource SettingsSectionTitle}");
        string[] sections = ["SettingsGeneral", "MarsTracking", "GameMaterial"];
        Assert.Equal(sections.Select(section => "{x:Static res:AppResources." + section + "}"), headings.Select(element => (string?)element.Attribute("Text")));
        XElement[] switches = page.Descendants().Where(element => element.Name.LocalName == "Switch").ToArray();
        Assert.All(switches, toggle => Assert.Equal("SettingsSwitchRow", toggle.Parent!.Name.LocalName));
        Assert.Equal(new[] { "{Binding IsEnabled, Mode=OneWay}", "{Binding CaptureCorporations}", "{Binding CaptureGenerations}", "{Binding Drafting}" },
            switches.Select(toggle => (string?)toggle.Attribute("IsToggled")));
        Assert.Equal("{Binding CaptureGenerations}", (string?)switches[^1].Parent!.Attribute("IsVisible"));
    }

    [Theory(DisplayName = "Catalogs keep the archive filter and create action outside the scrolling list")]
    [InlineData("ArkNovaSpecialCardsPage")]
    [InlineData("TerraformingMarsMaterialsPage")]
    public void CatalogsKeepActionsVisible(string screen) {
        XDocument page = AppPageHeaderTests.ReadPage(screen);
        XElement header = Assert.Single(page.Descendants(), element => element.Name.LocalName == "AppPageHeader");
        Assert.NotNull(header.Attribute("GameName"));
        Assert.NotNull(header.Attribute("BadgeText"));
        XElement body = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Style") == "{StaticResource ActionPageBody}");
        Assert.Equal("Auto,*,Auto", (string?)body.Attribute("RowDefinitions"));
        XElement filter = Assert.Single(body.Elements(), element => element.Name.LocalName == "SettingsSwitchRow");
        Assert.Equal("{Binding ShowArchived}", (string?)Assert.Single(filter.Elements()).Attribute("IsToggled"));
        XElement list = Assert.Single(body.Elements(), element => element.Name.LocalName == "CollectionView");
        Assert.Equal("1", (string?)list.Attribute("Grid.Row"));
        Assert.Contains(list.Descendants(), element => (string?)element.Attribute("Style") == "{StaticResource CardBorder}");
        XElement footer = Assert.Single(body.Elements(), element => (string?)element.Attribute("Grid.Row") == "2");
        Assert.Contains(footer.Elements(), element => (string?)element.Attribute("Style") == "{StaticResource PrimaryCompactButton}");
    }

    [Fact(DisplayName = "History visibility does not filter the transfer snapshot")]
    public void HistoryVisibilityDoesNotFilterTheTransferSnapshot() {
        string source = Resource("HistoryPage.xaml.cs");
        Assert.Contains("_exportSessions = await _query.ListAsync();", source);
        Assert.Contains("_visibleSessions = _exportSessions.Where(session => enabledGameKeys.Contains(session.GameKey)).ToArray();", source);
        Assert.Contains("_visibleIds = _exportSessions.Where", source);
        Assert.Contains("_gameFilterKeys = [null, .. _visibleSessions.Select(session => session.GameKey).Distinct().OrderBy(key => key)];", source);
        Assert.DoesNotContain("dd.MM.yy", source);
    }
}
