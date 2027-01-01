using System.Reflection;
using BoardgameTracker.App.Presentation.Controls;
using System.Xml.Linq;
using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class AppPageHeaderTests {
    [Theory(DisplayName = "History omits empty details and their separators")]
    [InlineData(null, null, "")]
    [InlineData("", "Hellas", "Hellas")]
    [InlineData("12 Generationen", null, "12 Generationen")]
    [InlineData("12 Generationen", "Hellas", "12 Generationen · Hellas")]
    public void HistoryDetails(string? first, string? second, string expected)
        => Assert.Equal(expected, BoardgameTracker.App.Presentation.GameSessions.CompactResultText.Extra(new(PrimaryInformation: first, SecondaryInformation: second)));

    [Fact(DisplayName = "History uses the module's description for the optional trophy")]
    public void HistoryTrophyDescription() {
        var trophy = Assert.Single(ReadPage("HistoryPage").Descendants(),
            element => (string?)element.Attribute("Source") == "icon_trophy.png");
        Assert.Equal("{Binding Data.Details.TrophyDescription}", (string?)trophy.Attribute("SemanticProperties.Description"));
        Assert.Equal("{Binding Data.Details.ShowTrophy}", (string?)trophy.Attribute("IsVisible"));
    }

    [Theory(DisplayName = "Every scoring step binds the fixed duration in the common header")]
    [InlineData("ArkNovaPlayerScoringPage")]
    [InlineData("ArkNovaTieResolutionPage")]
    [InlineData("ArkNovaScoringPage")]
    [InlineData("ManualScoringPage")]
    [InlineData("TerraformingMarsScoringPage")]
    public void FixedScoringHeader(string page) {
        var header = ReadPage(page).Descendants().First(element => element.Name.LocalName == "AppPageHeader");
        Assert.Equal("{Binding DurationText}", (string?)header.Attribute("Metadata"));
        Assert.Equal("{Binding GroupName}", (string?)header.Attribute("Subtitle"));
        Assert.Null(header.Attribute("Timing"));
    }

    private static Assembly Assembly => typeof(AppPageHeaderTests).Assembly;
    internal static XDocument ReadPage(string name) {
        string[] matches = Assembly.GetManifestResourceNames().Where(resource => resource.EndsWith("." + name + ".xaml", StringComparison.Ordinal)).ToArray();
        string resource = matches.FirstOrDefault(resource => resource.StartsWith("UxContract.", StringComparison.Ordinal)) ?? Assert.Single(matches);
        using StreamReader reader = new(Assembly.GetManifestResourceStream(resource)!);
        return XDocument.Parse(reader.ReadToEnd());
    }

    internal static string ReadHeaderText() {
        using StreamReader reader = new(Assembly.GetManifestResourceStream("HeaderContract.AppPageHeader.xaml")!);
        return reader.ReadToEnd();
    }

    private static XElement Header(XDocument page)
        => Assert.Single(page.Descendants(), element =>
        element.Name.LocalName == "AppPageHeader" && (string?)element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2009/xaml")) == "PageHeader");

    [Theory(DisplayName = "A bounded list separates the header from the final action row")]
    [InlineData("GamesPage", 1)]
    [InlineData("GroupListPage", 2)]
    public void ListActionsStayBelowContent(string page, int buttons) {
        XDocument document = ReadPage(page);
        XElement list = document.Descendants().First(element => element.Name.LocalName == "CollectionView");
        XElement grid = Assert.IsType<XElement>(list.Parent);
        Assert.Equal("Auto,*,Auto", (string?)grid.Attribute("RowDefinitions"));
        Assert.Equal("1", (string?)list.Attribute("Grid.Row"));
        XElement footer = Assert.Single(grid.Elements(), element => (string?)element.Attribute("Grid.Row") == "2");
        Assert.Equal("{StaticResource ActionInsets}", (string?)footer.Attribute("Padding"));
        Assert.Equal(buttons, footer.Descendants().Count(element => element.Name.LocalName == "Button"));
        Assert.DoesNotContain(footer.Elements().Last().DescendantsAndSelf(), element => element.Name.LocalName == "Label");
        if (page == "GroupListPage")
            Assert.Contains(Header(document).Descendants(), element => (string?)element.Attribute("Command") == "{Binding OpenSettingsCommand}");
    }

    [Theory(DisplayName = "Only scoring editors expose destructive history actions")]
    [InlineData("ManualScoringPage")]
    [InlineData("TerraformingMarsScoringPage")]
    [InlineData("ArkNovaScoringPage")]
    public void DeleteActionBelongsToEditor(string page) {
        Assert.DoesNotContain(ReadPage("HistoryPage").Descendants(), element => element.Name.LocalName is "SwipeView" or "SwipeItem");
        XElement action = Assert.Single(ReadPage(page).Descendants(), element => (string?)element.Attribute("Clicked") == "OnDiscardClicked");
        Assert.Equal("{StaticResource DangerButton}", (string?)action.Attribute("Style"));
        Assert.DoesNotContain(action.Ancestors(), element => element.Name.LocalName == "ScrollView");
    }

    [Theory(DisplayName = "Main sections use same header and keep controls below divider")]
    [InlineData("GamesPage")]
    [InlineData("HistoryPage")]
    [InlineData("PlayerListPage")]
    [InlineData("AppSettingsPage")]
    public void MainSectionsUseSameHeaderAndKeepControlsBelowDivider(string page) {
        var document = ReadPage(page);
        var header = Header(document);
        Assert.Equal("MainSection", (string?)header.Attribute("Variant"));
        Assert.Null(header.Attribute("BadgeText"));
        Assert.Null(header.Attribute("BackClicked"));
        Assert.Null(header.Attribute("Margin"));
        Assert.DoesNotContain(header.Ancestors(), element => element.Attribute("Padding") != null);
        if (page == "PlayerListPage") {
            var segments = document.Descendants().Where(element => (string?)element.Attribute("Command") is "{Binding SelectPlayersCommand}" or "{Binding SelectGroupsCommand}").ToArray();
            Assert.Equal(2, segments.Length);
            foreach (var segment in segments) {
                Assert.DoesNotContain(header, segment.Ancestors());
                Assert.True(XNode.DocumentOrderComparer.Compare(header, segment) < 0);
            }
        }
    }

    [Theory(DisplayName = "General subpages use reserved back slot without game badge")]
    [InlineData("EditPlayerPage")]
    [InlineData("CreateGroupPage")]
    [InlineData("DuplicateGroupPage")]
    [InlineData("EditGroupPage")]
    [InlineData("MyGamesPage")]
    [InlineData("LicenseListPage")]
    [InlineData("LicenseDetailPage")]
    public void GeneralSubpagesUseReservedBackSlotWithoutGameBadge(string page) {
        var header = Header(ReadPage(page));
        Assert.Equal("Subpage", (string?)header.Attribute("Variant"));
        if (page is "EditGroupPage" or "EditPlayerPage" or "CreateGroupPage" or "MyGamesPage") {
            Assert.Equal("{Binding GoBackCommand}", (string?)header.Attribute("BackCommand"));
            Assert.Null(header.Attribute("BackClicked"));
        } else if (page == "DuplicateGroupPage") {
            Assert.Equal("{Binding ReturnToDraftCommand}", (string?)header.Attribute("BackCommand"));
            Assert.Null(header.Attribute("BackClicked"));
        } else
            Assert.NotNull(header.Attribute("BackClicked"));
        Assert.Null(header.Attribute("BadgeText"));
        Assert.Null(header.Attribute("GameName"));
    }

    [Theory(DisplayName = "Related session screens share title and context geometry")]
    [InlineData("ArkNovaScoringPage", "{Binding DurationText}")]
    [InlineData("ArkNovaResultPage", "{Binding DurationText}")]
    [InlineData("ArkNovaTieResolutionPage", "{Binding DurationText}")]
    public void RelatedSessionScreensShareTitleAndContextGeometry(string page, string? metadata) {
        var header = Header(ReadPage(page));
        Assert.Equal("Subpage", (string?)header.Attribute("Variant"));
        Assert.Equal("{Binding GroupName}", (string?)header.Attribute("Subtitle"));
        Assert.Equal(metadata, (string?)header.Attribute("Metadata"));
        Assert.Null(header.Attribute("Margin"));
        Assert.DoesNotContain(header.Ancestors(), element => element.Attribute("Padding") != null);
        var body = Assert.Single(header.Ancestors().First(element => element.Name.LocalName == "Grid").Elements(),
            element => (string?)element.Attribute("Grid.Row") == "1" && element.Attribute("RowDefinitions") != null);
        if (page == "ArkNovaResultPage")
            Assert.Equal("{StaticResource ResultActionMargin}", (string?)body.Elements().Last().Attribute("Margin"));
        else
            Assert.Equal("{StaticResource ActionPageBody}", (string?)body.Attribute("Style"));
        Assert.Null(header.Attribute("FontSize"));
        Assert.Null(header.Attribute("Padding"));
    }

    [Fact(DisplayName = "The pause action spans rows without shifting header anchors")]
    public void ThePauseActionSpansRowsWithoutShiftingHeaderAnchors() {
        HeaderFrame standard = AppPageHeaderGeometry.Create(320, 30, 0, 0, 24, 16, 1, subpage: true);
        HeaderFrame running = AppPageHeaderGeometry.Create(320, 30, 0, 0, 24, 16, 1, subpage: true, showPause: true);

        Assert.Equal(standard.Back, running.Back);
        Assert.Equal(standard.Title.X, running.Title.X);
        Assert.Equal(standard.Context.Y, running.Context.Y);
        Assert.Equal(standard.Metadata.Y, running.Metadata.Y);
        Assert.Equal(standard.Divider, running.Divider);
        Assert.True(running.Pause.Height >= 44);
        Assert.True(running.Pause.Y < running.Context.Y);
        Assert.True(running.Pause.Y + running.Pause.Height > running.Context.Y + running.Context.Height);
        Assert.True(running.Pause.Y + running.Pause.Height < running.Divider.Y);
        Assert.True(running.Context.X + running.Context.Width < running.Pause.X);
        Assert.Equal(30, 320 - (running.Pause.X + running.Pause.Width));
    }

    [Theory(DisplayName = "Running pages bind timing and command to the shared header")]
    [InlineData("ArkNovaRunningPage")]
    [InlineData("ManualRunningPage")]
    public void RunningPagesBindTimingAndCommandToTheSharedHeader(string page) {
        var header = Header(ReadPage(page));
        Assert.Equal("{Binding Timing}", (string?)header.Attribute("Timing"));
        Assert.Equal("{Binding TogglePauseCommand}", (string?)header.Attribute("TogglePauseCommand"));
        Assert.Null(header.Attribute("Metadata"));
    }

    [Fact(DisplayName = "Shared template keeps anchors and allows real context height")]
    public void SharedTemplateKeepsAnchorsAndAllowsRealContextHeight() {
        var template = XDocument.Parse(ReadHeaderText());
        var title = Assert.Single(template.Descendants(), element => (string?)element.Attribute("Text") == "{Binding Title, Source={x:Reference Header}}");
        Assert.Null(title.Attribute("Margin"));
        Assert.Null(title.Attribute("Grid.Column"));
        Assert.Equal("AppPageHeaderLayout", title.Parent!.Name.LocalName);
        Assert.Equal("24", (string?)title.Attribute("FontSize"));
        Assert.Equal("Center", (string?)title.Attribute("VerticalOptions"));
        Assert.Equal("Center", (string?)title.Attribute("VerticalTextAlignment"));
        Assert.Equal("{Binding Title, Source={x:Reference Header}}", (string?)title.Attribute("SemanticProperties.Description"));
        var actionRow = Assert.Single(template.Descendants(), element => element.Name.LocalName == "HorizontalStackLayout");
        Assert.Equal("End", (string?)actionRow.Attribute("HorizontalOptions"));
        Assert.Equal("0", (string?)actionRow.Attribute("Spacing"));
        Assert.Equal("Center", (string?)actionRow.Attribute("VerticalOptions"));
        var slots = title.Parent!.Elements().ToArray();
        Assert.Equal(7, slots.Length);
        Assert.Equal("{Binding CanTogglePause, Source={x:Reference Header}}", (string?)slots[6].Attribute("IsVisible"));
        Assert.Equal("{Binding TogglePauseCommand, Source={x:Reference Header}}", (string?)slots[6].Attribute("Command"));
        var capsule = Assert.Single(template.Descendants(), element => element.Name.LocalName == "Border");
        Assert.Equal("RoundRectangle 12", (string?)capsule.Attribute("StrokeShape"));
        Assert.Equal("{Binding GameName, Source={x:Reference Header}}", (string?)capsule.Attribute("SemanticProperties.Description"));
        Assert.Equal("24", (string?)capsule.Attribute("MinimumHeightRequest"));
        Assert.Equal("24", (string?)capsule.Attribute("HeightRequest"));
        Assert.Equal("24", (string?)capsule.Attribute("MaximumHeightRequest"));
        Assert.Equal("Bold", (string?)capsule.Elements().Single().Attribute("FontAttributes"));
        Assert.Equal("13", (string?)capsule.Elements().Single().Attribute("FontSize"));
        Assert.Null(capsule.Attribute("Grid.Column"));
        Assert.Equal("Auto,*", (string?)capsule.Parent!.Attribute("ColumnDefinitions"));
        Assert.Equal("6", (string?)capsule.Parent.Attribute("ColumnSpacing"));
        Assert.Null(capsule.Parent.Attribute("MinimumHeightRequest"));
        Assert.Equal("8,0", (string?)capsule.Attribute("Padding"));
        Assert.Equal("2", (string?)capsule.Attribute("StrokeThickness"));
        Assert.Equal("Transparent", (string?)capsule.Attribute("BackgroundColor"));
        Assert.Equal("Start", (string?)capsule.Attribute("HorizontalOptions"));
        Assert.Equal("Center", (string?)capsule.Attribute("VerticalOptions"));
        Assert.Null(capsule.Attribute("WidthRequest"));
        Assert.Null(capsule.Attribute("MinimumWidthRequest"));
        var badgeText = capsule.Elements().Single();
        Assert.Equal("Center", (string?)badgeText.Attribute("VerticalTextAlignment"));
        Assert.Equal("False", (string?)badgeText.Attribute("FontAutoScalingEnabled"));
        Assert.DoesNotContain(capsule.Descendants(), element => element.Name.LocalName == "Shadow");
        var subtitle = Assert.Single(template.Descendants(), element => (string?)element.Attribute("Text") == "{Binding Subtitle, Source={x:Reference Header}}");
        Assert.Equal("Center", (string?)subtitle.Attribute("VerticalOptions"));
        Assert.Null(subtitle.Attribute("FontAutoScalingEnabled"));
        var noBadge = Assert.Single(capsule.Parent.Descendants(), element => element.Name.LocalName == "DataTrigger");
        Assert.Equal("{Binding HasBadge, Source={x:Reference Header}}", (string?)noBadge.Attribute("Binding"));
        Assert.Equal("False", (string?)noBadge.Attribute("Value"));
        var spacing = Assert.Single(noBadge.Elements());
        Assert.Equal("ColumnSpacing", (string?)spacing.Attribute("Property"));
        Assert.Equal("0", (string?)spacing.Attribute("Value"));
        Assert.Same(title.Parent, capsule.Parent.Parent);
        Assert.Null(template.Root!.Elements().Single().Attribute("Margin"));
        var metadata = Assert.Single(template.Descendants(), element => (string?)element.Attribute("Text") == "{Binding DisplayedMetadata, Source={x:Reference Header}}");
        Assert.Null(metadata.Attribute("Grid.Column"));
        Assert.Null(metadata.Parent!.Attribute("ColumnDefinitions"));
        foreach (string text in new[] { "Subtitle", "DisplayedMetadata" }) {
            var label = Assert.Single(template.Descendants(), element => (string?)element.Attribute("Text") == "{Binding " + text + ", Source={x:Reference Header}}");
            Assert.Equal("WordWrap", (string?)label.Attribute("LineBreakMode"));
            Assert.Null(label.Attribute("HeightRequest"));
            Assert.Null(label.Attribute("MaxLines"));
        }
        Assert.Equal("BoxView", slots[5].Name.LocalName);
        Assert.Equal("{StaticResource HeaderDivider}", (string?)slots[5].Attribute("Style"));
        using StreamReader code = new(Assembly.GetManifestResourceStream("HeaderContract.AppPageHeader.xaml.cs")!);
        string source = code.ReadToEnd();
        Assert.Contains("HasBadge || !string.IsNullOrWhiteSpace(Subtitle);", source);
        Assert.Contains("image.WidthRequest = 44", source);
        Assert.Contains("image.HeightRequest = 44", source);
        Assert.DoesNotContain("ArkNova", source);
        Assert.DoesNotContain("GoToAsync", source);
        Assert.DoesNotContain("Shell", source);
    }

    [Theory(DisplayName = "One to three actions use one packed right aligned slot")]
    [InlineData("AppSettingsPage", 1)]
    [InlineData("CreateGroupPage", 2)]
    [InlineData("ArkNovaScoringPage", 3)]
    public void OneToThreeActionsUseOnePackedRightAlignedSlot(string page, int count) {
        var header = Header(ReadPage(page));
        var slot = Assert.Single(header.Elements(), element => element.Name.LocalName == "AppPageHeader.Actions");
        Assert.Equal(count, slot.Elements().Count());
        foreach (var action in slot.Elements()) {
            Assert.Null(action.Attribute("Grid.Column"));
            Assert.Null(action.Attribute("Margin"));
            if (action.Name.LocalName == "ImageButton")
                Assert.Equal("{StaticResource HeaderIconButton}", (string?)action.Attribute("Style"));
        }
        if (page == "ArkNovaScoringPage") {
            Assert.Equal(2, slot.Elements().Count(element => element.Attribute("IsVisible") != null));
            Assert.Equal("OnSettingsClicked", (string?)slot.Elements().Last().Attribute("Clicked"));
        }
    }

    [Fact(DisplayName = "Optional context lines leave photo review modal")]
    public void OptionalContextLinesLeavePhotoReviewModal() {
        Assert.Null(Header(ReadPage("MyGamesPage")).Attribute("Subtitle"));
        Assert.NotNull(Header(ReadPage("ArkNovaPreparationPage")).Attribute("Subtitle"));
        Assert.NotNull(Header(ReadPage("ArkNovaResultPage")).Attribute("Metadata"));
        var scoring = ReadPage("ArkNovaScoringPage");
        var review = Assert.Single(scoring.Descendants(), element => (string?)element.Attribute("Title") == "{x:Static res:AppResources.PhotoReviewTitle}");
        Assert.NotNull(review.Attribute("BadgeText"));
        Assert.Equal("{Binding CancelPhotoReviewCommand}", (string?)review.Attribute("BackCommand"));
        Assert.Contains(review.Ancestors(), element => (string?)element.Attribute("IsVisible") == "{Binding ActiveSubdialog, Converter={StaticResource EnumEquals}, ConverterParameter={x:Static vm:ArkNovaScoringSubdialog.ReviewPhoto}}");
    }

    [Fact(DisplayName = "Visible vocabulary distinguishes creation from draft addition")]
    public void VisibleVocabularyDistinguishesCreationFromDraftAddition() {
        Assert.Equal("Spieler anlegen", AppResources.AddPlayer);
        Assert.Equal("Spezialkarte anlegen", AppResources.NewSpecialCard);
        Assert.Equal("Neuer Spieler", AppResources.NewPlayerTitle);
        Assert.Equal("Hinzufügen", AppResources.AddToDraft);
        var overlayTitle = ReadPage("CreateGroupPage").Descendants().Single(element =>
            element.Name.LocalName == "Label" && (string?)element.Attribute("Text") == "{x:Static res:AppResources.AddPlayer}");
        Assert.Contains(overlayTitle.Ancestors(), element => (string?)element.Attribute("IsVisible") == "{Binding ActiveSubdialog, Converter={StaticResource EnumEquals}, ConverterParameter={x:Static local:GroupCreationSubdialog.CreatePlayer}}");
        Assert.Equal("{x:Static res:AppResources.Settings}", (string?)Header(ReadPage("ArkNovaSettingsPage")).Attribute("Title"));
    }

    [Theory(DisplayName = "Header alignment preserves complete touch areas")]
    [InlineData(false, 29)]
    [InlineData(true, 29)]
    [InlineData(false, 60)]
    [InlineData(true, 60)]
    public void HeaderAlignmentPreservesCompleteTouchAreas(bool subpage, double titleHeight) {
        var frame = AppPageHeaderGeometry.Create(360, titleHeight, 132, 44, 24, 18, 1, subpage);
        double Center(HeaderBox box) => box.Y + box.Height / 2;
        Assert.Equal(16, frame.Context.X);
        Assert.Equal(16, frame.Metadata.X);
        // icon_back.svg has its tip at x=4 and rightmost point at x=20,
        // within a 24-dp image inside ten dp of touch padding.
        Assert.Equal(16, frame.Back.X + 10 + 4);
        Assert.Equal(subpage ? 44 : 16, frame.Title.X);
        if (subpage)
            Assert.Equal(12, frame.Title.X - (frame.Back.X + 10 + 20));
        Assert.Equal(Center(frame.Title), Center(frame.Back));
        Assert.Equal(Center(frame.Title), Center(frame.Actions));
        Assert.Equal(44, frame.Back.Height);
        Assert.True(frame.Back.Y >= 0);
        Assert.True(frame.Back.Y + frame.Back.Height <= frame.Context.Y);
        Assert.True(frame.Actions.Y + frame.Actions.Height <= frame.Context.Y);
        Assert.True(frame.Back.X + frame.Back.Width <= frame.Actions.X);
        Assert.True(frame.Title.X + frame.Title.Width <= frame.Actions.X);
        Assert.Equal(4, frame.Context.Y - (frame.Title.Y + frame.Title.Height));
        Assert.Equal(4, frame.Metadata.Y - (frame.Context.Y + frame.Context.Height));
        Assert.Equal(4, frame.Divider.Y - (frame.Metadata.Y + frame.Metadata.Height));
    }

    [Fact(DisplayName = "Icon count and missing context only change their own space")]
    public void IconCountAndMissingContextOnlyChangeTheirOwnSpace() {
        var one = AppPageHeaderGeometry.Create(320, 29, 44, 44, 0, 0, 1, true);
        var three = AppPageHeaderGeometry.Create(320, 29, 132, 44, 24, 18, 1, true);
        Assert.Equal(one.Title.X, three.Title.X);
        Assert.Equal(one.Title.Y, three.Title.Y);
        Assert.Equal(one.Back, three.Back);
        Assert.Equal(one.Actions.X + 22, three.Actions.X + 2 * 44 + 22);
        Assert.Equal(44, (three.Actions.X + 44 + 22) - (three.Actions.X + 22));
        Assert.Equal(44, one.Divider.Y);
        Assert.Equal(45, one.Height);
        Assert.True(one.Back.Y + one.Back.Height <= one.Height);
        Assert.True(three.Height > one.Height);
        var metadataOnly = AppPageHeaderGeometry.Create(320, 29, 0, 0, 0, 18, 1, false);
        Assert.Equal(44, metadataOnly.Metadata.Y);
        Assert.Equal(66, metadataOnly.Divider.Y);
    }

    [Theory(DisplayName = "Narrow widths and long context keep touch areas out of context")]
    [InlineData(240)]
    [InlineData(320)]
    [InlineData(768)]
    public void NarrowWidthsAndLongContextKeepTouchAreasOutOfContext(double width) {
        var frame = AppPageHeaderGeometry.Create(width, 60, 132, 44, 96, 36, 1, true);
        Assert.True(frame.Title.Width >= 0);
        Assert.Equal(width - 32, frame.Context.Width);
        Assert.True(frame.Actions.Y + frame.Actions.Height <= frame.Context.Y);
        Assert.True(frame.Back.Y + frame.Back.Height <= frame.Context.Y);
        Assert.Equal(frame.Context.Y + 96 + 4, frame.Metadata.Y);
    }

    [Fact(DisplayName = "Historical order uses centered wrapping pairs and retains accessible text")]
    public void HistoricalOrderUsesCenteredWrappingPairsAndRetainsAccessibleText() {
        Assert.Single(ReadPage("ArkNovaResultPage").Descendants(), element => element.Name.LocalName == "StartingOrderView");
        var page = ReadPage("StartingOrderView");
        var flow = Assert.Single(page.Descendants(), element => element.Name.LocalName == "FlexLayout" && element.Attribute("BindableLayout.ItemsSource") != null);
        Assert.Equal("{Binding StartingOrderPlayers}", (string?)flow.Attribute("BindableLayout.ItemsSource"));
        var leading = Assert.Single(flow.Descendants(), element => (string?)element.Attribute("Text") == "{Binding LeadingText}");
        var name = Assert.Single(flow.Descendants(), element => (string?)element.Attribute("Text") == "{Binding Name}");
        Assert.Same(leading.Parent, name.Parent);
        Assert.Equal("Grid", leading.Parent!.Name.LocalName);
        Assert.Equal("Center", (string?)leading.Attribute("VerticalOptions"));
        Assert.Equal("Center", (string?)name.Attribute("VerticalOptions"));
        Assert.Equal("Center", (string?)leading.Attribute("VerticalTextAlignment"));
        Assert.Equal("Center", (string?)name.Attribute("VerticalTextAlignment"));
        Assert.Equal("WordWrap", (string?)name.Attribute("LineBreakMode"));
        Assert.Null(name.Attribute("MaxLines"));
        Assert.Equal("Auto,*", (string?)leading.Parent.Attribute("ColumnDefinitions"));
        Assert.Null(leading.Parent.Attribute("WidthRequest"));
        Assert.Equal("{Binding StartingOrderText}", (string?)flow.Attribute("SemanticProperties.Description"));
    }

    [Theory(DisplayName = "Both divider variants keep independent six dp insets")]
    [InlineData(240)]
    [InlineData(320)]
    [InlineData(768)]
    public void BothDividerVariantsKeepIndependentSixDpInsets(double width) {
        foreach (bool subpage in new[] { false, true }) {
            var frame = AppPageHeaderGeometry.Create(width, 29, 44, 44, 24, 18, 1, subpage);
            Assert.Equal(6, frame.Divider.X);
            Assert.Equal(width - 12, frame.Divider.Width);
            Assert.Equal(6, width - frame.Divider.X - frame.Divider.Width);
            Assert.Equal(1, frame.Divider.Height);
            Assert.Equal(16, frame.Context.X);
            Assert.Equal(16, frame.Metadata.X);
            Assert.Equal(subpage ? 44 : 16, frame.Title.X);
            Assert.Equal(94, frame.Divider.Y);
        }
    }
}
