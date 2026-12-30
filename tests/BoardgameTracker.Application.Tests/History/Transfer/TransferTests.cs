using BoardgameTracker.Application.Games.ArkNova.Persistence.Seeding;
using BoardgameTracker.Application.Games.ArkNova.Content;
using BoardgameTracker.App.Persistence.SQLite;
using BoardgameTracker.Application.Tests.Persistence;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Application.Games.ArkNova.History.Transfer;
using BoardgameTracker.Core.Names;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.History;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.History.Transfer;

public sealed class TransferTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static BgtFormat Format => new([new ArkNovaTransferSchema()]);
    private static JsonElement Empty => JsonSerializer.SerializeToElement(new { });
    private static BgtFile File(BgtPlayer[] players, BgtGroup[] groups, BgtGameSession[] gameSessions)
        => new(1, "test", DateTimeOffset.UtcNow,
        [new(GameId, "ark-nova", 3, JsonSerializer.SerializeToElement(new ArkNovaTransferReferences([]), BgtFormat.JsonOptions))], players, groups, gameSessions);
    private static readonly Guid GameId = Guid.NewGuid();
    private static BgtPlayer Player(string name)
        => new(Guid.NewGuid(), name, false, false, DateTimeOffset.UtcNow);

    private static BgtGroup Group(string name, params BgtPlayer[] players)
        => new(Guid.NewGuid(), name, false, false,
        players.Select((player, index) => new BgtGroupPlayer(player.Id, index + 1)).ToArray());
    private static BgtGameSession GameSession(BgtGroup group)
        => new(Guid.NewGuid(), GameId, group.Id, DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow,
        group.GroupPlayers.Select(player => new BgtGameSessionPlayer(player.PlayerId, player.DefaultOrder, 1)).ToArray(), Empty);

    [Theory(DisplayName = "Names use exact ordinal trim semantics")]
    [InlineData("Anna", " anna ", true)]
    [InlineData("Anna B.", "Anna B", false)]
    [InlineData("Spieleabend", "Spiele Abend", false)]
    [InlineData("ÄNNA", "änna", true)]
    public void NamesUseExactOrdinalTrimSemantics(string left, string right, bool expected)
        => Assert.Equal(expected, EntityName.Equals(left, right));

    [Fact(DisplayName = "Matching keeps local IDs and skips unused dependencies")]
    public void MatchingKeepsLocalIDsSkipsUnusedDependencies() {
        BgtPlayer anna = Player("Anna");
        BgtPlayer ben = Player("Ben");
        BgtGroup group = Group("Montag", anna, ben);
        BgtGameSession gameSession = GameSession(group);
        Guid benLocal = Guid.NewGuid();
        TransferSnapshot local = new([new(anna.Id, "Renamed"), new(benLocal, " ben ")],
            [new(Guid.NewGuid(), " MONTAG ", [anna.Id, benLocal])], []);
        ImportPlan plan = ImportPlanner.Analyze(File([anna, ben], [group], [gameSession]), local);
        Assert.True(plan.CanCommit);
        Assert.All(plan.Players, player => Assert.False(player.IsNew));
        Assert.Equal(benLocal, plan.Players.Single(player => player.Imported.Id == ben.Id).LocalId);
        Assert.False(Assert.Single(plan.Groups).IsNew);
        ImportPlan repeated = ImportPlanner.Analyze(plan.Source, local with { GameSessionIds = [gameSession.Id] });
        Assert.Empty(repeated.Players);
        Assert.Empty(repeated.Groups);
        Assert.Empty(repeated.GameSessions);
        Assert.Equal(1, repeated.Skipped);
    }

    [Fact(DisplayName = "Group resolution recalculates dependent matches")]
    public void GroupResolutionRecalculatesDependentMatches() {
        BgtPlayer anna = Player("Anna");
        BgtPlayer ben = Player("Ben");
        BgtPlayer tom = Player("Tom");
        BgtGroup monday = Group("Montag", anna, tom);
        BgtGroup friday = Group("Freitag", ben, tom);
        Guid thomas = Guid.NewGuid();
        Guid tobias = Guid.NewGuid();
        TransferSnapshot local = new([new(anna.Id, anna.Name), new(ben.Id, ben.Name), new(thomas, "Thomas"), new(tobias, "Tobias")],
            [new(Guid.NewGuid(), monday.Name, [anna.Id, thomas]), new(Guid.NewGuid(), friday.Name, [ben.Id, tobias])], []);
        BgtFile file = File([anna, ben, tom], [monday, friday], [GameSession(monday), GameSession(friday)]);
        Assert.Equal(2, ImportPlanner.Analyze(file, local).Conflicts.Length);
        GroupResolution resolve = new(monday.Id, false, new Dictionary<Guid, Guid> { [tom.Id] = thomas });
        ImportPlan plan = ImportPlanner.Analyze(file, local, [resolve]);
        Assert.True(plan.CanCommit);
        Assert.Equal(thomas, plan.Players.Single(player => player.Imported.Id == tom.Id).LocalId);
        Assert.Equal("Freitag Import", plan.Groups.Single(group => group.Imported.Id == friday.Id).Name);
        Assert.Throws<InvalidDataException>(() => ImportPlanner.Analyze(file, local, [resolve,
            new(friday.Id, false, new Dictionary<Guid, Guid> { [tom.Id] = tobias })]));
    }

    [Fact(DisplayName = "Group splits name copies deterministically and protect existing membership")]
    public void GroupSplitsNameCopiesDeterministicallyProtectExistingMembership() {
        BgtPlayer player = Player("Player");
        BgtGroup group = Group("Montag", player);
        TransferSnapshot local = new([], [new(Guid.NewGuid(), "Montag", [Guid.NewGuid(), Guid.NewGuid()]), new(Guid.NewGuid(), "Montag Import", [])], []);
        BgtFile file = File([player], [group], [GameSession(group)]);
        Assert.Equal("Montag Import 2", Assert.Single(ImportPlanner.Analyze(file, local).Groups).Name);
        Assert.Throws<InvalidDataException>(() => ImportPlanner.Analyze(file, local with { Groups = [new(group.Id, group.Name, [Guid.NewGuid(), Guid.NewGuid()])] }));
    }

    [Fact(DisplayName = "Two imported players cannot map to one local player")]
    public void TwoImportedPlayersCannotMapToOneLocalPlayer() {
        BgtPlayer first = Player("First");
        BgtPlayer second = Player("Second");
        BgtGroup group = Group("Group", first, second);
        Assert.Throws<InvalidDataException>(() => ImportPlanner.Analyze(File([first, second], [group], [GameSession(group)]),
            new([new(first.Id, second.Name)], [], [])));
    }

    [Fact(DisplayName = "Rejects invalid transfer versions, encoding, properties and limits")]
    public async Task RejectsInvalidTransferVersionsEncodingPropertiesLimitsAsync() {
        foreach ((string json, bool updateRequired) in new[] {
            ("{\"formatVersion\":4}", true),
            ("{\"formatVersion\":1,\"formatVersion\":1}", false)
        }) {
            using MemoryStream stream = new(Encoding.UTF8.GetBytes(json));
            InvalidDataException exception = await Assert.ThrowsAsync<InvalidDataException>(() => Format.ReadAsync(stream, Token));
            if (updateRequired)
                Assert.Equal("UpdateRequired", exception.Message);
        }
        using MemoryStream invalidUtf8 = new([0xff, 0xfe]);
        await Assert.ThrowsAsync<DecoderFallbackException>(() => Format.ReadAsync(invalidUtf8, Token));
        using MemoryStream oversized = new(new byte[BgtFormat.MaximumBytes + 1]);
        await Assert.ThrowsAsync<InvalidDataException>(() => Format.ReadAsync(oversized, Token));
        using MemoryStream deep = new(Encoding.UTF8.GetBytes(new string('[', 40) + "0" + new string(']', 40)));
        await Assert.ThrowsAnyAsync<JsonException>(() => Format.ReadAsync(deep, Token));
        BgtFormat.CheckIds([Guid.NewGuid()]);
        Assert.Throws<InvalidDataException>(() => BgtFormat.CheckIds([Guid.Empty]));
        Assert.Throws<InvalidDataException>(() => BgtFormat.CheckIds(Enumerable.Range(0, BgtFormat.MaximumItems + 1).Select(_ => Guid.NewGuid())));
        using MemoryStream unknown = new(Encoding.UTF8.GetBytes("{\"formatVersion\":1,\"appVersion\":\"x\",\"exportedAtUtc\":\"2026-10-30T12:00:00Z\",\"games\":[],\"players\":[],\"groups\":[],\"gameSessions\":[],\"future\":1}"));
        await Assert.ThrowsAsync<JsonException>(() => Format.ReadAsync(unknown, Token));
    }

    [Theory(DisplayName = "Malformed envelope is rejected as invalid data")]
    [InlineData("null", "InvalidFile")]
    [InlineData("[]", "InvalidFile")]
    [InlineData("true", "InvalidFile")]
    [InlineData("{}", "InvalidFormatVersion")]
    [InlineData("{\"formatVersion\":\"3\"}", "InvalidFormatVersion")]
    [InlineData("{\"formatVersion\":null}", "InvalidFormatVersion")]
    [InlineData("{\"formatVersion\":3.5}", "InvalidFormatVersion")]
    [InlineData("{\"formatVersion\":2147483648}", "InvalidFormatVersion")]
    [InlineData("{\"formatVersion\":0}", "InvalidFormatVersion")]
    [InlineData("{\"formatVersion\":3,\"appVersion\":\"\\uD800\"}", "InvalidJsonText")]
    public async Task MalformedEnvelopeIsRejectedAsInvalidDataAsync(string json, string reason) {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(json));
        InvalidDataException exception = await Assert.ThrowsAsync<InvalidDataException>(() => Format.ReadAsync(stream, Token));
        Assert.Equal(reason, exception.Message);
    }

    [Theory(DisplayName = "Ark Nova collections reject null entries")]
    [InlineData(3, "specialCards")]
    [InlineData(3, "players")]
    [InlineData(2, "players")]
    public async Task ArkNovaCollectionsRejectNullEntriesAsync(int schemaVersion, string collection) {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync();
        BgtFile file = await source.Store.ExportAsync([id], "test", Token);
        if (schemaVersion == 2)
            file = AsLegacySchema2(file);

        JsonObject envelope = JsonSerializer.SerializeToNode(file, BgtFormat.JsonOptions)!.AsObject();
        JsonNode data = collection == "specialCards" ? envelope["games"]![0]!["data"]! : envelope["gameSessions"]![0]!["data"]!;
        data[collection]!.AsArray().Add((JsonNode?)null);
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(envelope.ToJsonString()));
        InvalidDataException exception = await Assert.ThrowsAsync<InvalidDataException>(() => Format.ReadAsync(stream, Token));
        Assert.Equal("InvalidCollection", exception.Message);
    }

    [Theory(DisplayName = "Legacy imports default pause to zero and administration to unknown")]
    [InlineData(1)]
    [InlineData(2)]
    public async Task LegacyImportsDefaultPauseZeroAdministrationUnknownAsync(int version) {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync();
        BgtFile file = await source.Store.ExportAsync([id], "test", Token);
        JsonObject legacy = JsonSerializer.SerializeToNode(file, BgtFormat.JsonOptions)!.AsObject();
        legacy["gameSessions"]![0]!.AsObject().Remove("administrationDurationTicks");
        using MemoryStream invalid = new(Encoding.UTF8.GetBytes(legacy.ToJsonString()));
        await Assert.ThrowsAsync<InvalidDataException>(() => Format.ReadAsync(invalid, Token));
        legacy["formatVersion"] = version;
        legacy["gameSessions"]![0]!.AsObject().Remove("pausedDurationTicks");
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(legacy.ToJsonString()));
        await using Database target = await Database.CreateAsync();
        HistoryTransferQuery transferQuery = new(target.Store, Format);
        HistoryTransferUseCase transfer = new(target.Store, Format);
        ImportPlan plan = await transferQuery.AnalyzeAsync(stream, Token);
        Assert.Equal(0, Assert.Single(plan.GameSessions).PausedDurationTicks);
        await transfer.CommitAsync(plan, Token);
        BgtFile exported = await target.Store.ExportAsync([id], "test", Token);
        Assert.Equal(3, exported.FormatVersion);
        Assert.Equal(0, Assert.Single(exported.GameSessions).PausedDurationTicks);
        Assert.Null(Assert.Single(exported.GameSessions).AdministrationDurationTicks);
    }

    [Theory(DisplayName = "Rejects pause outside elapsed duration")]
    [InlineData(-1)]
    [InlineData(36000000001)]
    public async Task RejectsPauseOutsideElapsedDurationAsync(long ticks) {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync();
        BgtFile file = await source.Store.ExportAsync([id], "test", Token);
        BgtGameSession session = Assert.Single(file.GameSessions);
        Assert.Throws<InvalidDataException>(() =>
            Format.Validate(file with { GameSessions = [session with { PausedDurationTicks = ticks }] }));
        Assert.Throws<InvalidDataException>(() =>
            Format.Validate(file with { GameSessions = [session with { AdministrationDurationTicks = ticks }] }));
        Assert.Throws<InvalidDataException>(() => Format.Validate(file with {
            GameSessions = [session with { PausedDurationTicks = 1, AdministrationDurationTicks = (session.EndedAt - session.StartedAt).Ticks }]
        }));
    }

    [Fact(DisplayName = "SQLite enforces names and UUID versions")]
    public async Task SqliteEnforcesNamesAndUuidVersionsAsync() {
        await using Database db = await Database.CreateAsync();
        await using BoardgameTrackerDbContext context = db.CreateDbContext();
        Player player = new("Änna");
        Group group = new("Group", [player.Id]);
        Assert.Equal(7, player.Id.Version);
        Assert.Equal(7, group.Id.Version);
        Assert.Equal(7, new GameSession(GameId, group.Id, DateTimeOffset.UtcNow, [player.Id]).Id.Version);
        context.AddRange(player, group);
        await context.SaveChangesAsync(Token);
        context.Players.Add(new(" änNA "));
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(Token));
        context.ChangeTracker.Clear();
        context.Groups.Add(new(" group ", [player.Id]));
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(Token));
    }

    [Theory(DisplayName = "Repeated import preserves IDs, values and local state")]
    [InlineData(1, 4, true)]
    [InlineData(3, 4, true)]
    [InlineData(1, 1, true)]
    [InlineData(1, 4, false)]
    public async Task RepeatedImportPreservesIDsValuesLocalStateAsync(int minPlayers, int maxPlayers, bool hasOrder) {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync(paused: TimeSpan.FromMinutes(8) + TimeSpan.FromTicks(17));
        BgtFile exported = await source.Store.ExportAsync([id], "test", Token);
        Format.Validate(exported);
        Assert.Single(exported.GameSessions);
        Assert.Equal(2, exported.Players.Length);
        Assert.Single(exported.Groups);
        Assert.Equal(0L, exported.GameSessions[0].AdministrationDurationTicks);
        if (hasOrder)
            exported = exported with { GameSessions = [exported.GameSessions[0] with { AdministrationDurationTicks = 123456789 }] };
        if (!hasOrder)
            exported = exported with { GameSessions = exported.GameSessions.Select(session => session with {
                Players = session.Players.Select(player => player with { Order = null }).ToArray()
            }).ToArray() };
        Assert.All(exported.Groups, group => Assert.False(group.IsTemporary));
        Assert.Equal(3, exported.FormatVersion);
        await using Database target = await Database.CreateAsync();
        await using (BoardgameTrackerDbContext db = target.CreateDbContext()) {
            Game game = await db.Games.AsTracking().SingleAsync(Token);
            game.SetMetadata(game.Name, game.BadgeText, minPlayers, maxPlayers);
            await db.SaveChangesAsync(Token);
        }
        HistoryTransferQuery transferQuery = new(target.Store, Format);
        HistoryTransferUseCase useCase = new(target.Store, Format);
        using MemoryStream stream = new(JsonSerializer.SerializeToUtf8Bytes(exported, BgtFormat.JsonOptions));
        ImportPlan plan = await transferQuery.AnalyzeAsync(stream, Token);
        Assert.Equal(0, await target.CountAsync());
        await transferQuery.PreviewAsync(plan, Token);
        Assert.Equal(0, await target.CountAsync());
        await useCase.CommitAsync(plan, Token);
        BgtFile again = await target.Store.ExportAsync([id], "test", Token);
        Assert.Equal(JsonSerializer.Serialize(exported.Players.OrderBy(player => player.Id)), JsonSerializer.Serialize(again.Players.OrderBy(player => player.Id)));
        Assert.Equal(exported.GameSessions[0].Data.GetRawText(), again.GameSessions[0].Data.GetRawText());
        Assert.Equal(exported.GameSessions[0].Players.OrderBy(player => player.PlayerId).Select(player => player.Order),
            again.GameSessions[0].Players.OrderBy(player => player.PlayerId).Select(player => player.Order));
        BgtFile differingPause = exported with { GameSessions = [exported.GameSessions[0] with { PausedDurationTicks = 0 }] };
        ImportPlan repeated = ImportPlanner.Analyze(differingPause, await target.Store.ReadSnapshotAsync(Token));
        Assert.Empty(repeated.Players);
        Assert.Equal(1, repeated.Skipped);
        await useCase.CommitAsync(repeated, Token);
        Assert.Equal(1, await target.CountAsync());
        Assert.Equal(3, again.FormatVersion);
        Assert.Equal(exported.GameSessions[0].AdministrationDurationTicks, again.GameSessions[0].AdministrationDurationTicks);
        Assert.Equal(exported.GameSessions[0].PausedDurationTicks, again.GameSessions[0].PausedDurationTicks);
        Assert.Equal(exported.Games.Single().SchemaVersion, again.Games.Single().SchemaVersion);
        await using BoardgameTrackerDbContext verify = target.CreateDbContext();
        Assert.Equal(minPlayers <= 2 && maxPlayers >= 2 ? 1 : 0, await verify.GroupGames.CountAsync(Token));
        var history = Assert.Single(await new CompletedGameSessionsQuery(target).ListAsync(cancellationToken: Token));
        Assert.Equal(TimeSpan.FromMinutes(52) - TimeSpan.FromTicks(17), history.Timing.GetNetDuration(DateTimeOffset.UtcNow));
    }

    [Theory(DisplayName = "Format rejects inconsistent nullable starting order")]
    [InlineData("mixed")]
    [InlineData("duplicate")]
    [InlineData("gap")]
    public async Task FormatRejectsInconsistentNullableStartingOrderAsync(string invalid) {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync();
        BgtFile file = await source.Store.ExportAsync([id], "test", Token);
        BgtGameSession session = file.GameSessions.Single();
        int?[] orders = invalid switch { "mixed" => [1, null], "duplicate" => [1, 1], _ => [1, 3] };
        file = file with { GameSessions = [session with {
            Players = session.Players.Select((player, index) => player with { Order = orders[index] }).ToArray()
        }] };
        Assert.Throws<InvalidDataException>(() => Format.Validate(file));
    }

    [Fact(DisplayName = "Commit failure rolls back entire import")]
    public async Task CommitFailureRollsBackEntireImportAsync() {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync();
        BgtFile exported = await source.Store.ExportAsync([id], "test", Token);
        await using Database target = await Database.CreateAsync();
        await using (BoardgameTrackerDbContext context = target.CreateDbContext())
            await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectGameSession BEFORE INSERT ON GameSessions BEGIN SELECT RAISE(ABORT, 'test'); END;", Token);
        ImportPlan plan = ImportPlanner.Analyze(exported, await target.Store.ReadSnapshotAsync(Token));
        await Assert.ThrowsAsync<DbUpdateException>(() => target.Store.CommitAsync(plan, Token));
        await using BoardgameTrackerDbContext verify = target.CreateDbContext();
        Assert.Empty(await verify.Players.ToArrayAsync(Token));
        Assert.Empty(await verify.Groups.ToArrayAsync(Token));
        Assert.Empty(await verify.GameSessions.ToArrayAsync(Token));
        Assert.Empty(await verify.GroupGames.ToArrayAsync(Token));
    }

    [Fact(DisplayName = "Export includes exactly 23 selected completed games and dependencies")]
    public async Task ExportIncludesExactly23SelectedCompletedGamesDependenciesAsync() {
        await using Database db = await Database.CreateAsync();
        List<Guid> selected = [];
        for (int index = 0; index < 23; index++)
            selected.Add(await db.SeedAsync(index.ToString()));
        Guid excluded = await db.SeedAsync("excluded");
        BgtFile file = await db.Store.ExportAsync(selected, "test", Token);
        Assert.Equal(23, file.GameSessions.Length);
        Assert.True(selected.ToHashSet().SetEquals(file.GameSessions.Select(gameSession => gameSession.Id)));
        Assert.DoesNotContain(file.GameSessions, gameSession => gameSession.Id == excluded);
        Assert.Equal(23, file.Groups.Length);
        Assert.Equal(46, file.Players.Length);
        Assert.DoesNotContain(file.Players, player => player.Name.Contains("excluded", StringComparison.Ordinal));
        BgtFile empty = await db.Store.ExportAsync([], "test", Token);
        Assert.Empty(empty.GameSessions);
        Assert.Empty(empty.Players);
        Assert.Empty(empty.Games);
    }

    [Theory(DisplayName = "Special cards match only by ID and keep local state")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SpecialCardsMatchOnlyByIdAndKeepLocalStateAsync(bool sameId) {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync();
        Guid foreignCard = Guid.NewGuid();
        await using (BoardgameTrackerDbContext db = source.CreateDbContext()) {
            db.ArkNovaSpecialCards.Add(new(foreignCard, ArkNovaCardSymbol.Africa));
            db.ArkNovaUserContent.Add(new(ArkNovaUserContent.SpecialCard, foreignCard.ToString(), "Card"));
            Guid player = await db.GameSessionPlayers.Select(sessionPlayer => sessionPlayer.PlayerId).FirstAsync(Token);
            db.ArkNovaGameSessionSpecialCardAssignments.Add(new(id, player, foreignCard));
            await db.SaveChangesAsync(Token);
        }
        BgtFile file = await source.Store.ExportAsync([id], "test", Token);
        Format.Validate(file);
        await using Database target = await Database.CreateAsync();
        Guid localCard = sameId ? foreignCard : Guid.NewGuid();
        await using (BoardgameTrackerDbContext db = target.CreateDbContext()) {
            ArkNovaSpecialCard card = new(localCard);
            card.IsArchived = true;
            db.ArkNovaSpecialCards.Add(card);
            db.ArkNovaUserContent.Add(new(ArkNovaUserContent.SpecialCard, localCard.ToString(), " CARD "));
            await db.SaveChangesAsync(Token);
        }
        ImportPlan plan = ImportPlanner.Analyze(file, await target.Store.ReadSnapshotAsync(Token));
        TransferPreview preview = await target.Store.PreviewAsync(plan, Token);
        Assert.Equal(sameId ? 1 : 0, preview.ReferencesExisting);
        Assert.Equal(sameId ? 0 : 1, preview.ReferencesNew);
        await target.Store.CommitAsync(plan, Token);
        await using (BoardgameTrackerDbContext db = target.CreateDbContext()) {
            Assert.True((await db.ArkNovaSpecialCards.SingleAsync(card => card.Id == localCard, Token)).IsArchived);
            Assert.Equal(foreignCard, (await db.ArkNovaGameSessionSpecialCardAssignments.SingleAsync(Token)).SpecialCardId);
            Assert.Equal(sameId ? "CARD" : "Card", (await db.ArkNovaUserContent.SingleAsync(value => value.ObjectId == foreignCard.ToString(), Token)).Name);
        }
        await using Database ambiguous = await Database.CreateAsync();
        await using (BoardgameTrackerDbContext db = ambiguous.CreateDbContext()) {
            ArkNovaSpecialCard first = new(Guid.NewGuid());
            ArkNovaSpecialCard second = new(Guid.NewGuid());
            db.ArkNovaSpecialCards.AddRange(first, second);
            db.ArkNovaUserContent.AddRange(new("special-card", first.Id.ToString(), "Card"),
                new("special-card", second.Id.ToString(), "card"));
            await db.SaveChangesAsync(Token);
        }
        ImportPlan separateCards = ImportPlanner.Analyze(file, await ambiguous.Store.ReadSnapshotAsync(Token));
        Assert.Equal(1, (await ambiguous.Store.PreviewAsync(separateCards, Token)).ReferencesNew);
        await ambiguous.Store.CommitAsync(separateCards, Token);
        Assert.Equal(1, await ambiguous.CountAsync());
    }

    [Fact(DisplayName = "Validation rejects unknown games, versions, duplicate names and missing links")]
    public void ValidationRejectsUnknownGamesVersionsDuplicateNamesMissingLinks() {
        BgtPlayer player = Player("Anna");
        BgtGroup group = Group("Group", player);
        BgtFile file = File([player], [group], []);
        Assert.Throws<InvalidDataException>(() => Format.Validate(file with { Games = [file.Games[0] with { Key = "unknown" }] }));
        Assert.Throws<InvalidDataException>(() => Format.Validate(file with { Games = [file.Games[0] with { SchemaVersion = 4 }] }));
        Assert.Throws<InvalidDataException>(() => Format.Validate(file with { Players = [player, Player(" anna ")] }));
        Assert.Throws<InvalidDataException>(() => Format.Validate(file with { Groups = [group, group with { Id = Guid.NewGuid() }] }));
        Assert.Throws<InvalidDataException>(() => Format.Validate(file with { Players = [] }));
        Assert.Throws<InvalidDataException>(() => Format.Validate(file with { GameSessions = [GameSession(group) with { GroupId = Guid.NewGuid() }] }));
    }

    [Fact(DisplayName = "Matching preserves local player metadata")]
    public async Task MatchingPreservesLocalPlayerMetadataAsync() {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync();
        BgtFile file = await source.Store.ExportAsync([id], "test", Token);
        BgtPlayer imported = file.Players.Single(player => player.IsGuest);
        await using Database target = await Database.CreateAsync();
        DateTimeOffset creation = DateTimeOffset.UtcNow.AddYears(-1);
        await using (BoardgameTrackerDbContext db = target.CreateDbContext()) {
            db.Players.Add(new("Local renamed", false, imported.Id, creation));
            await db.SaveChangesAsync(Token);
        }
        ImportPlan plan = ImportPlanner.Analyze(file, await target.Store.ReadSnapshotAsync(Token));
        await target.Store.CommitAsync(plan, Token);
        await using BoardgameTrackerDbContext verify = target.CreateDbContext();
        Player local = await verify.Players.SingleAsync(player => player.Id == imported.Id, Token);
        Assert.Equal("Local renamed", local.Name);
        Assert.False(local.IsGuest);
        Assert.False(local.IsArchived);
        Assert.Equal(creation, local.CreatedAt);
    }

    [Fact(DisplayName = "Changes after analyze require new analysis without writes")]
    public async Task ChangesAfterAnalyzeRequireNewAnalysisWithoutWritesAsync() {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync();
        BgtFile file = await source.Store.ExportAsync([id], "test", Token);
        await using Database target = await Database.CreateAsync();
        ImportPlan plan = ImportPlanner.Analyze(file, await target.Store.ReadSnapshotAsync(Token));
        await using (BoardgameTrackerDbContext db = target.CreateDbContext()) {
            db.ArkNovaSpecialCards.Add(new(Guid.NewGuid()));
            await db.SaveChangesAsync(Token);
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => target.Store.CommitAsync(plan, Token));
        await using BoardgameTrackerDbContext verify = target.CreateDbContext();
        Assert.Empty(await verify.Players.ToArrayAsync(Token));
    }

    [Fact(DisplayName = "Transfer carries referenced names and applies built-in card overrides")]
    public async Task TransferCarriesReferencedNamesAppliesBuiltInCardOverridesAsync() {
        await using Database source = await Database.CreateAsync();
        Guid sessionId = await source.SeedAsync();
        Guid eagle = ArkNovaSpecialCardDefaults.GoldenEagle;
        Guid bear = ArkNovaSpecialCardDefaults.SunBear;
        await using (BoardgameTrackerDbContext db = source.CreateDbContext()) {
            db.ArkNovaSpecialCards.AddRange(ArkNovaSpecialCardDefaults.Create());
            db.ArkNovaUserContent.Add(new("special-card", eagle.ToString(), "My eagle"));
            db.ArkNovaUserContent.Add(new("special-card", ArkNovaSpecialCardDefaults.AsianElephant.ToString(), "Unreferenced"));
            Guid playerId = await db.GameSessionPlayers.Select(sessionPlayer => sessionPlayer.PlayerId).FirstAsync(Token);
            db.ArkNovaGameSessionSpecialCardAssignments.AddRange(new(sessionId, playerId, eagle), new(sessionId, playerId, bear));
            await db.SaveChangesAsync(Token);
        }
        BgtFile exported = await source.Store.ExportAsync([sessionId], "test", Token);
        Format.Validate(exported);
        BgtGame game = Assert.Single(exported.Games);
        Assert.Equal(3, exported.FormatVersion);
        Assert.Equal(3, game.SchemaVersion);
        ArkNovaTransferCard[] references = ArkNovaTransferSchema.Read<ArkNovaTransferReferences>(game.Data).SpecialCards;
        Assert.Equal(2, references.Length);
        Assert.Equal("My eagle", references.Single(card => card.Id == eagle).UserName);
        Assert.Null(references.Single(card => card.Id == bear).UserName);
        string json = JsonSerializer.Serialize(exported, BgtFormat.JsonOptions);
        Assert.DoesNotContain("Steinadler", json);
        Assert.DoesNotContain("Malaienbär", json);
        Assert.DoesNotContain("Unreferenced", json);
        Assert.DoesNotContain("supportedLanguages", json);
        Assert.DoesNotContain("contentLanguage", json, StringComparison.OrdinalIgnoreCase);
        await using Database target = await Database.CreateAsync();
        await using (BoardgameTrackerDbContext db = target.CreateDbContext()) {
            db.ArkNovaSpecialCards.AddRange(ArkNovaSpecialCardDefaults.Create());
            await db.SaveChangesAsync(Token);
        }
        ImportPlan plan = ImportPlanner.Analyze(exported, await target.Store.ReadSnapshotAsync(Token));
        await target.Store.CommitAsync(plan, Token);
        await using BoardgameTrackerDbContext check = target.CreateDbContext();
        Assert.Equal("My eagle", (await check.ArkNovaUserContent.SingleAsync(Token)).Name);
        Assert.Equal("Steinadler", ArkNovaContentCatalog.LoadBuiltIn().ResolveName("special-card", eagle.ToString(), null, "de", "de"));
        ArkNovaTransferReferences again = ArkNovaTransferSchema.Read<ArkNovaTransferReferences>(
            (await target.Store.ExportAsync([sessionId], "test", Token)).Games.Single().Data);
        Assert.Equal("My eagle", again.SpecialCards.Single(card => card.Id == eagle).UserName);
        Assert.Throws<InvalidDataException>(() => Format.Validate(exported with { Games = [game with { SchemaVersion = 1 }] }));
    }

    [Fact(DisplayName = "User name changes invalidate analyzed import snapshot")]
    public async Task UserNameChangesInvalidateAnalyzedImportSnapshotAsync() {
        await using Database source = await Database.CreateAsync();
        Guid sessionId = await source.SeedAsync();
        BgtFile file = await source.Store.ExportAsync([sessionId], "test", Token);
        await using Database target = await Database.CreateAsync();
        Guid id = Guid.NewGuid();
        await using (BoardgameTrackerDbContext db = target.CreateDbContext()) {
            db.ArkNovaSpecialCards.Add(new(id));
            db.ArkNovaUserContent.Add(new("special-card", id.ToString(), "Before"));
            await db.SaveChangesAsync(Token);
        }
        ImportPlan plan = ImportPlanner.Analyze(file, await target.Store.ReadSnapshotAsync(Token));
        await using (BoardgameTrackerDbContext db = target.CreateDbContext()) {
            (await db.ArkNovaUserContent.AsTracking().SingleAsync(Token)).Name = "After";
            await db.SaveChangesAsync(Token);
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => target.Store.CommitAsync(plan, Token));
        Assert.Equal(0, await target.CountAsync());
    }

    private static BgtFile AsLegacySchema2(BgtFile file)
        => file with {
        Games = [file.Games[0] with { SchemaVersion = 2 }],
        GameSessions = file.GameSessions.Select(session => session with {
            Data = JsonSerializer.SerializeToElement(new {
                Players = ArkNovaTransferSchema.Read<ArkNovaTransferGameSession>(session.Data).Players.Select((player, index) => new {
                    player.PlayerId,
                    player.Color,
                    ZooPlanOption1Number = index * 2 + 1,
                    ZooPlanOption2Number = index * 2 + 2,
                    SelectedZooPlanNumber = index * 2 + 2,
                    player.Attractiveness,
                    player.Conservation,
                    player.Reputation,
                    player.SpecialCardIds
                }).ToArray()
            }, BgtFormat.JsonOptions)
        }).ToArray()
    };

    [Fact(DisplayName = "Schema 2 restores selected plans without legacy options")]
    public async Task Schema2RestoresSelectedPlansWithoutLegacyOptionsAsync() {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync();
        BgtFile legacy = AsLegacySchema2(await source.Store.ExportAsync([id], "test", Token));
        Format.Validate(legacy);
        await using Database target = await Database.CreateAsync();
        HistoryTransferQuery transferQuery = new(target.Store, Format);
        HistoryTransferUseCase useCase = new(target.Store, Format);
        using MemoryStream stream = new(JsonSerializer.SerializeToUtf8Bytes(legacy, BgtFormat.JsonOptions));
        ImportPlan plan = await transferQuery.AnalyzeAsync(stream, Token);
        Assert.Equal(3, plan.Source.Games[0].SchemaVersion);
        Assert.DoesNotContain("zooPlanOption", plan.Source.GameSessions[0].Data.GetRawText());
        Assert.Contains("zooPlanOption1Number", legacy.GameSessions[0].Data.GetRawText());
        await useCase.CommitAsync(plan, Token);
        BgtFile exported = await transferQuery.ExportAsync([id], "test", Token);
        Assert.Equal(3, exported.FormatVersion);
        Assert.Equal(3, exported.Games[0].SchemaVersion);
        Assert.DoesNotContain("zooPlanOption", exported.GameSessions[0].Data.GetRawText());
        Assert.Equal(new[] { 2, 4 }, ArkNovaTransferSchema.Read<ArkNovaTransferGameSession>(exported.GameSessions[0].Data)
            .Players.Select(player => player.SelectedZooPlanNumber).Order());
        await using BoardgameTrackerDbContext db = target.CreateDbContext();
        Assert.Equal(new[] { 2, 4 }, await db.ArkNovaGameSessionPlayers.OrderBy(arkNovaSessionPlayer => arkNovaSessionPlayer.SelectedZooPlanNumber)
            .Select(arkNovaSessionPlayer => arkNovaSessionPlayer.SelectedZooPlanNumber).ToArrayAsync(Token));
        Assert.All(await db.ArkNovaGameSessionPlayers.ToArrayAsync(Token), player => {
            Assert.Equal(70, player.Attractiveness);
            Assert.Equal(20, player.Conservation);
        });
    }

    [Theory(DisplayName = "Schema 2 rejects invalid offers before matching")]
    [InlineData("sameOptions")]
    [InlineData("duplicateAcrossPlayers")]
    [InlineData("specialPlan")]
    [InlineData("unofferedSelection")]
    [InlineData("missingOption")]
    public async Task Schema2RejectsInvalidOffersBeforeMatchingAsync(string reason) {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync();
        BgtFile file = AsLegacySchema2(await source.Store.ExportAsync([id], "test", Token));
        var data = System.Text.Json.Nodes.JsonNode.Parse(file.GameSessions[0].Data.GetRawText())!;
        var players = data["players"]!.AsArray();
        switch (reason) {
            case "sameOptions":
                players[0]!["zooPlanOption1Number"] = 2;
                break;
            case "duplicateAcrossPlayers":
                players[1]!["zooPlanOption1Number"] = 2;
                break;
            case "specialPlan":
                players[0]!["zooPlanOption1Number"] = 15;
                break;
            case "unofferedSelection":
                players[0]!["selectedZooPlanNumber"] = 3;
                break;
            case "missingOption":
                players[0]!.AsObject().Remove("zooPlanOption1Number");
                break;
        }
        file = file with { GameSessions = [file.GameSessions[0] with { Data = JsonSerializer.SerializeToElement(data) }] };
        using MemoryStream stream = new(JsonSerializer.SerializeToUtf8Bytes(file, BgtFormat.JsonOptions));
        await Assert.ThrowsAnyAsync<Exception>(() => Format.ReadAsync(stream, Token));
    }

    [Theory(DisplayName = "Schema 3 preserves repeated regular and special plans")]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(17)]
    public async Task Schema3PreservesRepeatedRegularSpecialPlansAsync(int number) {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync();
        await using (BoardgameTrackerDbContext db = source.CreateDbContext()) {
            await db.ArkNovaGameSessionPlayers.ExecuteUpdateAsync(setters => setters
                .SetProperty(arkNovaSessionPlayer => arkNovaSessionPlayer.SelectedZooPlanNumber, number), Token);
        }
        BgtFile file = await source.Store.ExportAsync([id], "test", Token);
        Format.Validate(file);
        Assert.Equal(3, file.Games[0].SchemaVersion);
        Assert.DoesNotContain("zooPlanOption", file.GameSessions[0].Data.GetRawText());
        await using Database target = await Database.CreateAsync();
        HistoryTransferQuery transferQuery = new(target.Store, Format);
        HistoryTransferUseCase useCase = new(target.Store, Format);
        using MemoryStream stream = new(JsonSerializer.SerializeToUtf8Bytes(file, BgtFormat.JsonOptions));
        await useCase.CommitAsync(await transferQuery.AnalyzeAsync(stream, Token), Token);
        BgtFile exported = await transferQuery.ExportAsync([id], "test", Token);
        Assert.All(ArkNovaTransferSchema.Read<ArkNovaTransferGameSession>(exported.GameSessions[0].Data).Players,
            player => Assert.Equal(number, player.SelectedZooPlanNumber));
        await using BoardgameTrackerDbContext verify = target.CreateDbContext();
        Assert.All(await verify.ArkNovaGameSessionPlayers.ToArrayAsync(Token), player => Assert.Equal(number, player.SelectedZooPlanNumber));
    }

    [Theory(DisplayName = "Schema 3 rejects unknown plan numbers in transfer and storage")]
    [InlineData(0)]
    [InlineData(18)]
    public async Task Schema3RejectsUnknownPlanNumbersInTransferStorageAsync(int number) {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync();
        BgtFile file = await source.Store.ExportAsync([id], "test", Token);
        ArkNovaTransferGameSession session = ArkNovaTransferSchema.Read<ArkNovaTransferGameSession>(file.GameSessions[0].Data);
        file = file with { GameSessions = [file.GameSessions[0] with {
            Data = JsonSerializer.SerializeToElement(session with
            { Players = [session.Players[0] with { SelectedZooPlanNumber = number }, session.Players[1]] }, BgtFormat.JsonOptions)
        }] };
        Assert.Throws<ArgumentOutOfRangeException>(() => Format.Validate(file));
        await using BoardgameTrackerDbContext db = source.CreateDbContext();
        await Assert.ThrowsAsync<SqliteException>(() => db.ArkNovaGameSessionPlayers.ExecuteUpdateAsync(
            setters => setters.SetProperty(arkNovaSessionPlayer => arkNovaSessionPlayer.SelectedZooPlanNumber, number), Token));
    }

    [Fact(DisplayName = "Schema 3 rejects obsolete plan options")]
    public async Task Schema3RejectsObsoletePlanOptionsAsync() {
        await using Database source = await Database.CreateAsync();
        Guid id = await source.SeedAsync();
        BgtFile legacy = AsLegacySchema2(await source.Store.ExportAsync([id], "test", Token));
        Assert.Throws<JsonException>(() => Format.Validate(legacy with { Games = [legacy.Games[0] with { SchemaVersion = 3 }] }));
    }

    private sealed class Database : IDbContextFactory<BoardgameTrackerDbContext>, IAsyncDisposable {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");
        public HistoryTransferPersistence Store => new(this, [new ArkNovaTransferPersistence()]);
        public BoardgameTrackerDbContext CreateDbContext()
            => new(new DbContextOptionsBuilder<BoardgameTrackerDbContext>().UseTestSqlite(_connection).Options);

        public static async Task<Database> CreateAsync() {
            Database database = new();
            await database._connection.OpenAsync(Token);
            await using BoardgameTrackerDbContext context = database.CreateDbContext();
            await context.Database.EnsureCreatedAsync(Token);
            context.Games.Add(new(ArkNovaGame.Key, ArkNovaGame.Name, ArkNovaGame.BadgeText, ArkNovaGame.MinPlayers, ArkNovaGame.MaxPlayers));
            foreach (int number in Enumerable.Range(1, 17))
                context.ArkNovaZooPlans.Add(new(number));
            await context.SaveChangesAsync(Token);
            return database;
        }

        public async Task<Guid> SeedAsync(string suffix = "", TimeSpan paused = default) {
            await using BoardgameTrackerDbContext db = CreateDbContext();
            Player first = new("Anna" + suffix);
            Player second = new("Guest" + suffix, true);
            second.IsArchived = true;
            Group group = new("Group" + suffix, [first.Id, second.Id]);
            Guid game = await db.Games.Select(game => game.Id).SingleAsync(Token);
            DateTimeOffset start = DateTimeOffset.UtcNow.AddHours(-2);
            GameSession gameSession = new(game, group.Id, start, [first.Id, second.Id]);
            if (paused > TimeSpan.Zero) {
                gameSession.SetPaused(true, start.AddMinutes(1));
                gameSession.SetPaused(false, start.AddMinutes(1) + paused);
            }
            gameSession.BeginScoring(start.AddHours(1));
            foreach (GameSessionPlayer sessionPlayer in gameSession.Players)
                sessionPlayer.Placement = 1;
            gameSession.Complete(start.AddHours(1));
            db.AddRange(first, second, group, gameSession);
            int index = 0;
            foreach (GameSessionPlayer sessionPlayer in gameSession.Players) {
                int option = index++ * 2 + 1;
                BoardgameTracker.Core.Games.ArkNova.GameSessions.ArkNovaGameSessionPlayer arkNovaSessionPlayer = new(gameSession.Id, sessionPlayer.PlayerId, option);
                gameSession.Players.Single(candidate => candidate.PlayerId == sessionPlayer.PlayerId).CaptureColor(index == 1 ? PlayerColor.Blue : PlayerColor.Red);
                arkNovaSessionPlayer.SetScoreValues(70, 20, null);
                db.ArkNovaGameSessionPlayers.Add(arkNovaSessionPlayer);
            }
            await db.SaveChangesAsync(Token);
            return gameSession.Id;
        }

        public async Task<int> CountAsync() {
            await using BoardgameTrackerDbContext db = CreateDbContext();
            return await db.GameSessions.CountAsync(Token);
        }

        public ValueTask DisposeAsync()
            => _connection.DisposeAsync();
    }
}
