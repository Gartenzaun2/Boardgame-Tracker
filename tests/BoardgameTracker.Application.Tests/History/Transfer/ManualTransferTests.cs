using System.Text.Json;
using System.Text.Json.Nodes;
using BoardgameTracker.Application.Games.ArkNova.History.Transfer;
using BoardgameTracker.Application.Games.ManualGames;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using BoardgameTracker.Application.Games.ManualGames.History.Transfer;
using BoardgameTracker.Application.History;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Tests.Presentation;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Application.Groups;

namespace BoardgameTracker.Application.Tests.History.Transfer;

public sealed class ManualTransferTests {
    public static IEnumerable<object[]> CooperativeTransfers() {
        foreach (string mode in new[] { "none", "shared", "perPlayer" })
            foreach (bool won in new[] { true, false })
                foreach (int points in new[] { -12, 0, 42 })
                    yield return [mode, won, points];
    }

    [Fact(DisplayName = "Deleting one manual result releases its ID for BGT reimport")]
    public async Task ReimportDeletedSessionAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        BgtFile file = File();
        BgtGameSession session = file.GameSessions[0];
        Guid otherId = Guid.NewGuid();
        file = file with { GameSessions = [session, session with { Id = otherId }] };
        HistoryTransferPersistence initialStore = Store(database);
        ImportPlan initialPlan = await AnalyzeAsync(database, file);
        await initialStore.CommitAsync(initialPlan, Token);
        HistoryTransferQuery transfer = new(Store(database), Format);
        BgtFile export = await transfer.ExportAsync([session.Id], "test", Token);
        string key = export.Games.Single().Key;
        DeleteCompletedGameSessionUseCase deletion = new(database);
        await Assert.ThrowsAsync<InvalidOperationException>(() => deletion.DeleteAsync(session.Id, "wrong", Token));

        await deletion.DeleteAsync(session.Id, key, Token);

        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            Assert.Equal(otherId, (await db.GameSessions.SingleAsync(Token)).Id);
            Assert.False(await db.GameSessionPlayers.AnyAsync(sessionPlayer => sessionPlayer.GameSessionId == session.Id, Token));
            Assert.False(await db.Set<ManualGameSession>().AnyAsync(manualGameSession => manualGameSession.GameSessionId == session.Id, Token));
            Assert.False(await db.GameSessionPlayers.AnyAsync(sessionPlayer => sessionPlayer.GameSessionId == session.Id && sessionPlayer.Points != null, Token));
            Assert.True(await db.Games.AnyAsync(game => game.Key == key, Token));
            Assert.True(await db.Groups.AnyAsync(group => group.Id == export.GameSessions[0].GroupId, Token));
            foreach (BgtPlayer player in export.Players)
                Assert.True(await db.Players.AnyAsync(row => row.Id == player.Id, Token));
        }

        ImportPlan plan = await AnalyzeAsync(database, export);
        GameConflict conflict = Assert.Single(plan.GameConflicts);
        plan = transfer.Resolve(plan, games: [new(conflict.SourceId, Assert.Single(conflict.Candidates).Id)]);
        await Store(database).CommitAsync(plan, Token);
        Assert.NotNull(await new ManualSessionQuery(database).GetAsync(session.Id, Token));
    }

    [Theory(DisplayName = "Cooperative transfer preserves outcome and points without ranks")]
    [MemberData(nameof(CooperativeTransfers))]
    public async Task CooperativeTransferPreservesOutcomePointsWithoutRanksAsync(string mode, bool won, int points) {
        BgtFile input = File("none", false, firstRank: null, secondRank: null);
        BgtGameSession session = input.GameSessions[0];
        ManualTransferSession data = new("cooperative", mode, won, mode == "shared" ? points : null,
            input.Players.Select(player => new ManualTransferPlayer(player.Id, mode == "perPlayer" ? points : null, null)).ToArray());
        input = input with { GameSessions = [session with { Data = Json(data) }] };
        await using SliceDatabase source = await SliceDatabase.CreateAsync();
        ImportPlan plan = await AnalyzeAsync(source, input);
        Assert.True(plan.CanCommit);
        await Store(source).CommitAsync(plan, Token);
        BgtFile output = await new HistoryTransferQuery(Store(source), Format).ExportAsync([session.Id], "test", Token);
        ManualTransferSession exported = ManualTransferSchema.Read<ManualTransferSession>(output.GameSessions[0].Data);
        Assert.Equal(data with { Players = exported.Players }, exported);
        Assert.Equal(data.Players.OrderBy(player => player.PlayerId), exported.Players.OrderBy(player => player.PlayerId));
        Assert.All(output.GameSessions[0].Players, player => Assert.Null(player.Placement));
        Assert.Equal(3, output.FormatVersion);
        Assert.Equal(1, output.Games[0].SchemaVersion);
        await using SliceDatabase target = await SliceDatabase.CreateAsync();
        HistoryTransferPersistence targetStore = Store(target);
        ImportPlan targetPlan = await AnalyzeAsync(target, output);
        await targetStore.CommitAsync(targetPlan, Token);
        ManualGameSession restored = (await new ManualSessionQuery(target).GetAsync(session.Id, Token))!;
        Assert.Equal(won, restored.CooperativeWon);
        Assert.Equal(mode == "shared" ? points : (int?)null, restored.SharedPoints);
        Assert.Equal(ManualResultMode.Cooperative, restored.ScoringRulesSnapshot.ResultMode);
        Assert.Equal(ManualPointsResultMode.Manual, restored.ScoringRulesSnapshot.PointsResultMode);
        Assert.All(restored.GetScoreInputs(), value => {
            Assert.Null(value.Placement);
            Assert.Equal(mode == "perPlayer" ? points : (int?)null, value.Points);
        });
    }

    [Theory(DisplayName = "Export preserves valid badges and rejects overflow")]
    [InlineData(999)]
    [InlineData(1000)]
    [InlineData(1001)]
    public async Task ExportPreservesValidBadgesRejectsOverflowAsync(int length) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        string badge = new('X', length);
        Guid gameId = await new ManualGameUseCase(database, new GameEnabledStoreFake()).SaveAsync(
            new(null, "Grenzfall", length <= 1000 ? badge : "TAG", 1, 4, new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual)), Token);
        string key;
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            Game game = await db.Games.AsTracking().SingleAsync(game => game.Id == gameId, Token);
            key = game.Key;
            // Represent data persisted before the input limit existed.
            if (length > 1000) {
                game.SetMetadata(game.Name, badge, game.MinPlayers, game.MaxPlayers);
                await db.SaveChangesAsync(Token);
            }
        }
        await new AddGroupGameUseCase(database).AddGroupGameAsync(database.Group.Id, gameId, Token);
        Guid id = await new StartManualGameSessionUseCase(database).StartAsync(new(key, database.Group.Id,
            DateTimeOffset.UtcNow.AddHours(-2), [new(database.First.Id, null, null), new(database.Second.Id, null, null)]), Token);
        await new ManualRunningGameSessionUseCase(database).BeginScoringAsync(id, DateTimeOffset.UtcNow.AddHours(-1), Token);
        await new CompleteManualGameSessionUseCase(database, TimeProvider.System).CompleteAsync(id, cancellationToken: Token);
        HistoryTransferQuery transferQuery = new(Store(database), Format);
        if (length <= 1000) {
            BgtExportContent output = await transferQuery.CreateExportContentAsync([id], "test", Token);
            using MemoryStream bytes = new(output.Bytes.ToArray());
            BgtFile read = await Format.ReadAsync(bytes, Token);
            Assert.Equal(badge, ManualTransferSchema.Read<ManualTransferGame>(read.Games.Single().Data).BadgeText);
            Assert.Equal(id, read.GameSessions.Single().Id);
        } else {
            InvalidDataException failure = await Assert.ThrowsAsync<InvalidDataException>(() => transferQuery.CreateExportContentAsync([id], "test", Token));
            Assert.Equal("StringLimit", failure.Message);
        }
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Equal(badge, (await verify.Games.SingleAsync(game => game.Id == gameId, Token)).BadgeText);
        Assert.Equal(GameSessionStatus.Completed, (await verify.GameSessions.SingleAsync(Token)).Status);
    }

    [Fact(DisplayName = "Independent v3 payloads preserve historical colors and direct versus calculated scores")]
    public async Task ImportLegacyParticipantsAsync() {
        using MemoryStream stream = new("""
            {
              "formatVersion": 3, "appVersion": "0.28.9.3", "exportedAtUtc": "2026-12-20T14:00:00Z",
              "games": [{
                "id": "10000000-0000-0000-0000-000000000001", "key": "manual:10000000-0000-0000-0000-000000000001", "schemaVersion": 1,
                "data": {"name":"Legacy","badgeText":"M","minPlayers":1,"maxPlayers":12,
                  "resultMode":"none","pointsMode":"none","allowNegativePoints":false,"allowTies":false,
                  "pointsResultMode":"manual","capturePlayerOrder":false,"capturePlayerColors":false}
              },{
                "id":"10000000-0000-0000-0000-000000000002","key":"ark-nova","schemaVersion":3,"data":{"specialCards":[]}
              }],
              "players": [
                {"id": "20000000-0000-0000-0000-000000000001", "name": "One", "isGuest": false, "isArchived": false, "createdAt": "2026-12-10T00:00:00Z"},
                {"id": "20000000-0000-0000-0000-000000000002", "name": "Two", "isGuest": false, "isArchived": false, "createdAt": "2026-12-10T00:00:00Z"}
              ],
              "groups": [{
                "id": "30000000-0000-0000-0000-000000000001", "name": "History", "isTemporary": false, "isArchived": false,
                "groupPlayers": [
                  {"playerId": "20000000-0000-0000-0000-000000000001", "defaultOrder": 1},
                  {"playerId": "20000000-0000-0000-0000-000000000002", "defaultOrder": 2}
                ]
              }],
              "gameSessions": [{
                "id": "40000000-0000-0000-0000-000000000001", "gameId": "10000000-0000-0000-0000-000000000001",
                "groupId": "30000000-0000-0000-0000-000000000001", "startedAt": "2026-12-12T10:00:00Z",
                "endedAt": "2026-12-12T12:00:00Z", "modifiedAt": "2026-12-12T12:00:00Z",
                "pausedDurationTicks": 0, "administrationDurationTicks": null,
                "players": [
                  {"playerId": "20000000-0000-0000-0000-000000000001", "order": null, "placement": 1},
                  {"playerId": "20000000-0000-0000-0000-000000000002", "order": null, "placement": 2}
                ],
                "data":{"resultMode":"placements","pointsMode":"perPlayer","cooperativeWon":null,"sharedPoints":null,"players":[
                  {"playerId":"20000000-0000-0000-0000-000000000002","points":-5,"color":12},
                  {"playerId":"20000000-0000-0000-0000-000000000001","points":0,"color":6}
                ]}
              },{
                "id": "40000000-0000-0000-0000-000000000002", "gameId": "10000000-0000-0000-0000-000000000002",
                "groupId": "30000000-0000-0000-0000-000000000001", "startedAt": "2026-12-12T10:00:00Z",
                "endedAt": "2026-12-12T12:00:00Z", "modifiedAt": "2026-12-12T12:00:00Z",
                "pausedDurationTicks": 0, "administrationDurationTicks": null,
                "players": [
                  {"playerId": "20000000-0000-0000-0000-000000000001", "order": null, "placement": 1},
                  {"playerId": "20000000-0000-0000-0000-000000000002", "order": null, "placement": 2}
                ],
                "data":{"players":[
                  {"playerId":"20000000-0000-0000-0000-000000000001","color":3,"selectedZooPlanNumber":1,
                   "attractiveness":80,"conservation":20,"reputation":null,"specialCardIds":[]},
                  {"playerId":"20000000-0000-0000-0000-000000000002","color":1,"selectedZooPlanNumber":2,
                   "attractiveness":70,"conservation":20,"reputation":4,"specialCardIds":[]}
                ]}
              }]
            }
            """u8.ToArray());
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        HistoryTransferPersistence store = Store(database);
        HistoryTransferQuery query = new(store, Format);
        await store.CommitAsync(await query.AnalyzeAsync(stream, Token), Token);
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        GameSession[] gameSessions = await db.GameSessions.OrderBy(gameSession => gameSession.Id).ToArrayAsync(Token);
        Assert.Equal(2, gameSessions.Length);
        Assert.Equal([0, -5], gameSessions[0].Players.OrderBy(sessionPlayer => sessionPlayer.Placement).Select(sessionPlayer => sessionPlayer.Points));
        Assert.All(gameSessions[1].Players, player => Assert.Null(player.Points));
        Assert.Empty(await db.GroupGamePlayerDefaults.ToArrayAsync(Token));
        BgtFile export = await query.ExportAsync(gameSessions.Select(gameSession => gameSession.Id).ToArray(), "test", Token);
        JsonElement manual = export.GameSessions.Single(session => session.Id == gameSessions[0].Id).Data;
        Assert.Equal(12, manual.GetProperty("players").EnumerateArray().Single(player => player.GetProperty("points").GetInt32() == -5).GetProperty("color").GetInt32());
        JsonElement zoo = export.GameSessions.Single(session => session.Id == gameSessions[1].Id).Data;
        Assert.All(zoo.GetProperty("players").EnumerateArray(), player => Assert.False(player.TryGetProperty("points", out _)));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static BgtFormat Format => new([new ArkNovaTransferSchema(), new ManualTransferSchema()]);
    private static HistoryTransferPersistence Store(SliceDatabase db)
        => new(db, [new ArkNovaTransferPersistence(), new ManualTransferPersistence()]);

    private static JsonElement Json<T>(T value)
        => JsonSerializer.SerializeToElement(value, BgtFormat.JsonOptions);

    private static ManualTransferGame Config(string name = "Manual")
        => new(name, "TAG", 1, 12, "none", "none", false, false, "manual", false, false);

    private static BgtFile File(string kind = "placements", bool points = true, bool colors = true, bool order = true, int? firstRank = 1, int? secondRank = 2, string name = "Manual") {
        BgtPlayer[] players = [new(Guid.NewGuid(), "P1", false, false, DateTimeOffset.UtcNow), new(Guid.NewGuid(), "P2", false, false, DateTimeOffset.UtcNow)];
        BgtGroup group = new(Guid.NewGuid(), "Imported group", false, false, players.Select((player, index) => new BgtGroupPlayer(player.Id, index + 1)).ToArray());
        BgtGame game = new(Guid.NewGuid(), ManualGame.CreateKey(), 1, Json(Config(name)));
        BgtGameSession session = new(Guid.NewGuid(), game.Id, group.Id, DateTimeOffset.UtcNow.AddHours(-3), DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1),
            [new(players[0].Id, order ? 1 : null, firstRank), new(players[1].Id, order ? 2 : null, secondRank)],
            Json(new ManualTransferSession(kind, points ? "perPlayer" : "none", null, null, players.Select((player, index) => new ManualTransferPlayer(player.Id, points ? -index : null, colors ? (PlayerColor)(index + 1) : null)).ToArray())));
        return new(1, "test", DateTimeOffset.UtcNow, [game], players, [group], [session]);
    }

    private static async Task<ImportPlan> AnalyzeAsync(SliceDatabase db, BgtFile file)
        => await new HistoryTransferQuery(Store(db), Format)
        .AnalyzeAsync(new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(file, BgtFormat.JsonOptions)), Token);

    [Theory(DisplayName = "Historical forms survive transfer despite configuration changes")]
    [InlineData("none", ManualResultMode.None, false, false, false, null, null)]
    [InlineData("none", ManualResultMode.None, true, true, true, null, null)]
    [InlineData("winner", ManualResultMode.Winner, false, true, false, 1, null)]
    [InlineData("winner", ManualResultMode.Winner, true, false, true, 1, null)]
    [InlineData("placements", ManualResultMode.Placements, false, false, true, 1, 2)]
    [InlineData("placements", ManualResultMode.Placements, true, true, true, 1, 2)]
    public async Task HistoricalFormsSurviveTransferDespiteConfigurationChangesAsync(string kind, ManualResultMode expectedResult, bool points, bool colors, bool order, int? firstRank, int? secondRank) {
        BgtFile input = File(kind, points, colors, order, firstRank, secondRank);
        await using SliceDatabase source = await SliceDatabase.CreateAsync();
        ImportPlan plan = await AnalyzeAsync(source, input);
        Assert.True(plan.CanCommit);
        Assert.True(Assert.Single(plan.Games).IsNew);
        await Store(source).PreviewAsync(plan, Token);
        await Store(source).CommitAsync(plan, Token);
        BgtFile output = await new HistoryTransferQuery(Store(source), Format).ExportAsync([input.GameSessions[0].Id], "test", Token);
        Assert.NotEqual(input.Games[0].Id, output.Games[0].Id);
        Assert.NotEqual(input.Games[0].Key, output.Games[0].Key);
        Assert.Equal(3, output.FormatVersion);
        Assert.Equal(1, output.Games[0].SchemaVersion);
        Assert.Equal(kind, ManualTransferSchema.Read<ManualTransferSession>(output.GameSessions[0].Data).ResultMode);
        Assert.Equal(input.GameSessions[0].Players, output.GameSessions[0].Players.OrderBy(player => player.Order ?? (player.PlayerId == input.Players[0].Id ? 1 : 2)));
        Assert.Equal(ManualTransferSchema.Read<ManualTransferSession>(input.GameSessions[0].Data).Players.OrderBy(player => player.PlayerId),
            ManualTransferSchema.Read<ManualTransferSession>(output.GameSessions[0].Data).Players.OrderBy(player => player.PlayerId));
        await using SliceDatabase target = await SliceDatabase.CreateAsync();
        ImportPlan second = await AnalyzeAsync(target, output);
        await Store(target).CommitAsync(second, Token);
        ManualGameSession result = (await new ManualSessionQuery(target).GetAsync(input.GameSessions[0].Id, Token))!;
        Assert.Equal(ManualPointsResultMode.Manual, result.ScoringRulesSnapshot.PointsResultMode);
        Assert.Equal(points ? ManualPointsMode.PerPlayer : ManualPointsMode.None, result.ScoringRulesSnapshot.PointsMode);
        Assert.Equal(expectedResult, result.ScoringRulesSnapshot.ResultMode);
        Assert.Equal(input.GameSessions[0].Players.Select(player => player.Placement), result.GetScoreInputs().Select(player => player.Placement));
        Assert.Equal(input.GameSessions[0].EndedAt, result.GameSession.GetTiming().EndedAt);
        await using BoardgameTrackerDbContext db = target.CreateDbContext();
        Assert.Empty(await db.GroupGamePlayerDefaults.ToArrayAsync(Token));
        ImportPlan repeat = await AnalyzeAsync(target, output);
        Assert.Empty(repeat.Games);
        Assert.Empty(repeat.GameConflicts);
        Assert.Empty(repeat.Players);
        Assert.Empty(repeat.Groups);
        Assert.Equal(1, repeat.Skipped);
    }

    [Theory(DisplayName = "Matching and correction preserve the all-first result kind")]
    [InlineData("winner", ManualResultMode.Winner)]
    [InlineData("placements", ManualResultMode.Placements)]
    public async Task MatchingCorrectionPreserveAllFirstResultKindAsync(string kind, ManualResultMode expectedResult) {
        BgtFile file = File(kind, firstRank: 1, secondRank: 1);
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        Guid local = await new ManualGameUseCase(db, new GameEnabledStoreFake()).SaveAsync(new(null, "MANUAL", "LOCAL", 1, 1,
            new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual, AllowedColors: [PlayerColor.Gray])), Token);
        ImportPlan unresolved = await AnalyzeAsync(db, file);
        Assert.False(unresolved.CanCommit);
        Assert.Equal(local, Assert.Single(Assert.Single(unresolved.GameConflicts).Candidates).Id);
        HistoryTransferQuery transferQuery = new(Store(db), Format);
        HistoryTransferUseCase transfer = new(Store(db), Format);
        ImportPlan plan = transferQuery.Resolve(unresolved, games: [new(file.Games[0].Id, local)]);
        await transfer.CommitAsync(plan, Token);
        ManualGameSession result = (await new ManualSessionQuery(db).GetAsync(file.GameSessions[0].Id, Token))!;
        Assert.Equal(expectedResult, result.ScoringRulesSnapshot.ResultMode);
        await new ManualHistoryCorrectionUseCase(db, TimeProvider.System).SaveCorrectionAsync(result.GameSessionId, result.GetScoreInputs(), Token);
        BgtFile output = await transferQuery.ExportAsync([result.GameSessionId], "test", Token);
        Assert.Equal(kind, ManualTransferSchema.Read<ManualTransferSession>(output.GameSessions[0].Data).ResultMode);
        await using BoardgameTrackerDbContext context = db.CreateDbContext();
        Game game = await context.Games.SingleAsync(game => game.Id == local, Token);
        Assert.Equal("MANUAL", game.Name);
        Assert.Equal("LOCAL", game.BadgeText);
        Assert.Equal([PlayerColor.Gray], (await context.ManualGames.SingleAsync(Token)).AllowedColors);
        Assert.Equal([PlayerColor.Blue, PlayerColor.Yellow], result.GameSession.Players.Select(player => player.Color!.Value).Order());
        Assert.DoesNotContain("allowedColor", output.Games.Single().Data.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, game.MaxPlayers);
        Assert.Equal(ManualPointsMode.None, (await context.ManualGames.SingleAsync(Token)).PointsMode);
        Assert.Empty(await context.GroupGames.Where(assignment => assignment.GameId == local).ToArrayAsync(Token));
    }

    [Theory(DisplayName = "Strict reading rejects invalid payload before any writes")]
    [InlineData("resultMode-missing", typeof(JsonException))]
    [InlineData("resultMode-null", typeof(JsonException))]
    [InlineData("resultMode-unknown", typeof(InvalidDataException))]
    [InlineData("resultMode-mismatch", typeof(ArgumentException))]
    [InlineData("points-missing", typeof(JsonException))]
    [InlineData("points-partial", typeof(ArgumentException))]
    [InlineData("points-overflow", typeof(JsonException))]
    [InlineData("points-fraction", typeof(JsonException))]
    [InlineData("color-missing", typeof(JsonException))]
    [InlineData("color-partial", typeof(InvalidDataException))]
    [InlineData("color-duplicate", typeof(InvalidDataException))]
    [InlineData("color-invalid", typeof(InvalidDataException))]
    [InlineData("extra-session", typeof(JsonException))]
    [InlineData("extra-game", typeof(JsonException))]
    [InlineData("missing-game-field", typeof(JsonException))]
    [InlineData("wrong-version", typeof(InvalidDataException))]
    [InlineData("zero-schema-version", typeof(InvalidDataException))]
    [InlineData("string-schema-version", typeof(JsonException))]
    [InlineData("null-schema-version", typeof(JsonException))]
    [InlineData("missing-schema-version", typeof(JsonException))]
    [InlineData("wrong-format", typeof(InvalidDataException))]
    [InlineData("null-game-item", typeof(InvalidDataException))]
    [InlineData("null-player-item", typeof(InvalidDataException))]
    [InlineData("null-group-item", typeof(InvalidDataException))]
    [InlineData("null-session-item", typeof(InvalidDataException))]
    [InlineData("null-group-member", typeof(InvalidDataException))]
    [InlineData("null-session-participant", typeof(InvalidDataException))]
    [InlineData("null-manual-participant", typeof(InvalidDataException))]
    [InlineData("missing-group-members", typeof(JsonException))]
    [InlineData("null-group-members", typeof(JsonException))]
    [InlineData("wrong-session-participants-type", typeof(JsonException))]
    [InlineData("null-sessions", typeof(JsonException))]
    [InlineData("wrong-required-field-type", typeof(JsonException))]
    [InlineData("unknown-key", typeof(InvalidDataException))]
    [InlineData("mixed-order", typeof(InvalidDataException))]
    [InlineData("missing-placement", typeof(JsonException))]
    [InlineData("invalid-placement", typeof(InvalidDataException))]
    [InlineData("partial-placements", typeof(ArgumentException))]
    [InlineData("foreign-player", typeof(InvalidDataException))]
    [InlineData("duplicate-player", typeof(InvalidDataException))]
    [InlineData("inconsistent-options", typeof(InvalidDataException))]
    [InlineData("pointsMode-missing", typeof(JsonException))]
    [InlineData("pointsMode-null", typeof(JsonException))]
    [InlineData("pointsMode-unknown", typeof(InvalidDataException))]
    [InlineData("shared-noncooperative", typeof(ArgumentException))]
    [InlineData("outcome-missing", typeof(JsonException))]
    [InlineData("outcome-unexpected", typeof(ArgumentException))]
    [InlineData("shared-missing", typeof(JsonException))]
    [InlineData("shared-unexpected", typeof(ArgumentException))]
    [InlineData("legacy", typeof(JsonException))]
    public async Task StrictReadingRejectsInvalidPayloadBeforeAnyWritesAsync(string invalid, Type expectedException) {
        JsonNode file = JsonNode.Parse(JsonSerializer.Serialize(File(), BgtFormat.JsonOptions))!;
        JsonObject game = file["games"]![0]!["data"]!.AsObject();
        JsonObject session = file["gameSessions"]![0]!["data"]!.AsObject();
        JsonObject player = session["players"]![0]!.AsObject();
        JsonObject general = file["gameSessions"]![0]!["players"]![0]!.AsObject();
        switch (invalid) {
            case "pointsMode-missing":
                session.Remove("pointsMode");
                break;
            case "pointsMode-null":
                session["pointsMode"] = null;
                break;
            case "pointsMode-unknown":
                session["pointsMode"] = "PerPlayer";
                break;
            case "shared-noncooperative":
                session["pointsMode"] = "shared";
                break;
            case "outcome-missing":
                session.Remove("cooperativeWon");
                break;
            case "outcome-unexpected":
                session["cooperativeWon"] = true;
                break;
            case "shared-missing":
                session.Remove("sharedPoints");
                break;
            case "shared-unexpected":
                session["sharedPoints"] = 0;
                break;
            case "legacy":
                session.Remove("resultMode");
                session.Remove("pointsMode");
                session.Remove("cooperativeWon");
                session.Remove("sharedPoints");
                session["placementKind"] = "placements";
                break;
            case "resultMode-missing":
                session.Remove("resultMode");
                break;
            case "resultMode-null":
                session["resultMode"] = null;
                break;
            case "resultMode-unknown":
                session["resultMode"] = "Placements";
                break;
            case "resultMode-mismatch":
                session["resultMode"] = "none";
                break;
            case "points-missing":
                player.Remove("points");
                break;
            case "points-partial":
                player["points"] = null;
                break;
            case "points-overflow":
                player["points"] = 2147483648L;
                break;
            case "points-fraction":
                player["points"] = 1.5;
                break;
            case "color-missing":
                player.Remove("color");
                break;
            case "color-partial":
                player["color"] = null;
                break;
            case "color-duplicate":
                player["color"] = 2;
                break;
            case "color-invalid":
                player["color"] = 99;
                break;
            case "extra-session":
                session["unknown"] = 1;
                break;
            case "extra-game":
                game["unknown"] = 1;
                break;
            case "missing-game-field":
                game.Remove("resultMode");
                break;
            case "wrong-version":
                file["games"]![0]!["schemaVersion"] = 2;
                break;
            case "zero-schema-version":
                file["games"]![0]!["schemaVersion"] = 0;
                break;
            case "string-schema-version":
                file["games"]![0]!["schemaVersion"] = "1";
                break;
            case "null-schema-version":
                file["games"]![0]!["schemaVersion"] = null;
                break;
            case "missing-schema-version":
                file["games"]![0]!.AsObject().Remove("schemaVersion");
                break;
            case "wrong-format":
                file["formatVersion"] = 4;
                break;
            case "null-game-item":
                file["games"]!.AsArray()[0] = null;
                break;
            case "null-player-item":
                file["players"]!.AsArray()[0] = null;
                break;
            case "null-group-item":
                file["groups"]!.AsArray()[0] = null;
                break;
            case "null-session-item":
                file["gameSessions"]!.AsArray()[0] = null;
                break;
            case "null-group-member":
                file["groups"]![0]!["groupPlayers"]!.AsArray()[0] = null;
                break;
            case "null-session-participant":
                file["gameSessions"]![0]!["players"]!.AsArray()[0] = null;
                break;
            case "null-manual-participant":
                session["players"]!.AsArray()[0] = null;
                break;
            case "missing-group-members":
                file["groups"]![0]!.AsObject().Remove("groupPlayers");
                break;
            case "null-group-members":
                file["groups"]![0]!["groupPlayers"] = null;
                break;
            case "wrong-session-participants-type":
                file["gameSessions"]![0]!["players"] = new JsonObject();
                break;
            case "null-sessions":
                file["gameSessions"] = null;
                break;
            case "wrong-required-field-type":
                file["players"]![0]!["isGuest"] = "false";
                break;
            case "unknown-key":
                file["games"]![0]!["key"] = "manual:invalid";
                break;
            case "mixed-order":
                general["order"] = null;
                break;
            case "missing-placement":
                general.Remove("placement");
                break;
            case "invalid-placement":
                general["placement"] = 3;
                break;
            case "partial-placements":
                general["placement"] = null;
                break;
            case "foreign-player":
                player["playerId"] = Guid.NewGuid();
                break;
            case "duplicate-player":
                player["playerId"] = session["players"]![1]!["playerId"]!.DeepClone();
                break;
            case "inconsistent-options":
                game["allowNegativePoints"] = true;
                break;
        }
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(file.ToJsonString()));
        Exception exception = await Assert.ThrowsAsync(expectedException,
            () => new HistoryTransferQuery(Store(db), Format).AnalyzeAsync(stream, Token));
        if (invalid is "wrong-version" or "wrong-format" or "unknown-key")
            Assert.Equal("UpdateRequired", exception.Message);
        if (invalid == "zero-schema-version")
            Assert.Equal("InvalidSchemaVersion", exception.Message);
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Empty(await verify.ManualGames.ToArrayAsync(Token));
        Assert.Empty(await verify.GameSessions.ToArrayAsync(Token));
        Assert.Equal(db.Group.Id, await verify.Groups.Select(group => group.Id).SingleAsync(Token));
        Guid[] players = await verify.Players.Select(player => player.Id).ToArrayAsync(Token);
        Assert.Equal(new[] { db.First.Id, db.Second.Id }.Order(), players.Order());
    }

    [Fact(DisplayName = "Creating instead of matching assigns deterministic names and new IDs")]
    public async Task CreatingInsteadMatchingAssignsDeterministicNamesNewIDsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        string name = new('N', 100);
        Guid local = await new ManualGameUseCase(db, new GameEnabledStoreFake()).SaveAsync(new(null, name, "L", 1, 12, new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual)), Token);
        BgtFile file = File(name: name);
        BgtGame second = file.Games[0] with { Id = Guid.NewGuid(), Key = ManualGame.CreateKey() };
        file = file with { Games = [file.Games[0], second], GameSessions = [file.GameSessions[0], file.GameSessions[0] with { Id = Guid.NewGuid(), GameId = second.Id }] };
        ImportPlan plan = await AnalyzeAsync(db, file);
        Assert.Equal(2, plan.GameConflicts.Length);
        HistoryTransferQuery transferQuery = new(Store(db), Format);
        HistoryTransferUseCase transfer = new(Store(db), Format);
        Assert.Throws<InvalidDataException>(() => transferQuery.Resolve(plan, games: file.Games.Select(game => new GameResolution(game.Id, local)).ToArray()));
        plan = transferQuery.Resolve(plan, games: file.Games.Select(game => new GameResolution(game.Id, null)).ToArray());
        Assert.Equal(new[] { name[..88] + "-Importiert1", name[..88] + "-Importiert2" }, plan.Games.Select(game => game.Name));
        await transferQuery.PreviewAsync(plan, Token);
        await using (BoardgameTrackerDbContext before = db.CreateDbContext())
            Assert.Single(await before.ManualGames.ToArrayAsync(Token));
        await transfer.CommitAsync(plan, Token);
        await using BoardgameTrackerDbContext after = db.CreateDbContext();
        Assert.Equal(3, await after.ManualGames.CountAsync(Token));
        Assert.Equal(2, await after.GroupGames.Where(assignment => assignment.GroupId == file.Groups[0].Id).CountAsync(Token));
    }

    [Fact(DisplayName = "Source keys and integrated names cannot force a manual match")]
    public async Task SourceKeysIntegratedNamesCannotForceManualMatchAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        Guid id = await new ManualGameUseCase(db, new GameEnabledStoreFake()).SaveAsync(new(null, "Local", "L", 1, 12, new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual)), Token);
        await using BoardgameTrackerDbContext context = db.CreateDbContext();
        Game local = await context.Games.SingleAsync(game => game.Id == id, Token);
        BgtFile file = File(name: "Different");
        file = file with { Games = [file.Games[0] with { Id = id, Key = local.Key }], GameSessions = [file.GameSessions[0] with { GameId = id }] };
        Assert.True(Assert.Single((await AnalyzeAsync(db, file)).Games).IsNew);
        Game integrated = await context.Games.SingleAsync(game => game.Id == db.GameId, Token);
        Assert.Empty((await AnalyzeAsync(db, File(name: integrated.Name))).GameConflicts);
    }

    [Fact(DisplayName = "Commit rechecks configuration and rolls back module rows")]
    public async Task CommitRechecksConfigurationRollsBackModuleRowsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        BgtFile file = File();
        ImportPlan plan = await AnalyzeAsync(db, file);
        await using (BoardgameTrackerDbContext context = db.CreateDbContext())
            await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectManualImport BEFORE INSERT ON ManualGameSessions BEGIN SELECT RAISE(ABORT, 'test'); END;", Token);
        await Assert.ThrowsAsync<DbUpdateException>(() => Store(db).CommitAsync(plan, Token));
        await using (BoardgameTrackerDbContext verify = db.CreateDbContext()) {
            Assert.Empty(await verify.ManualGames.ToArrayAsync(Token));
            Assert.Empty(await verify.GameSessions.ToArrayAsync(Token));
            Assert.Empty(await verify.GameSessionPlayers.ToArrayAsync(Token));
            Assert.Empty(await verify.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Color != null).ToArrayAsync(Token));
            Assert.Equal(2, await verify.Players.CountAsync(Token));
            Assert.Single(await verify.Groups.ToArrayAsync(Token));
            await verify.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectManualImport;", Token);
        }
        await new ManualGameUseCase(db, new GameEnabledStoreFake()).SaveAsync(new(null, "Manual", "L", 1, 12, new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual)), Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Store(db).CommitAsync(plan, Token));
    }

    [Fact(DisplayName = "Export includes each selected game once and skips open sessions")]
    public async Task ExportIncludesEachSelectedGameOnceSkipsOpenSessionsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        BgtFile file = File();
        file = file with { GameSessions = [file.GameSessions[0], file.GameSessions[0] with { Id = Guid.NewGuid() }] };
        HistoryTransferPersistence initialStore = Store(db);
        ImportPlan initialPlan = await AnalyzeAsync(db, file);
        await initialStore.CommitAsync(initialPlan, Token);
        BgtFile output = await new HistoryTransferQuery(Store(db), Format).ExportAsync(file.GameSessions.Select(session => session.Id).ToArray(), "test", Token);
        Assert.Single(output.Games);
        Assert.Equal(2, output.GameSessions.Length);
        BgtFile selected = await Store(db).ExportAsync([file.GameSessions[0].Id], "test", Token);
        Assert.Single(selected.GameSessions);
        await using BoardgameTrackerDbContext context = db.CreateDbContext();
        GameSession running = new(output.Games[0].Id, file.Groups[0].Id, DateTimeOffset.UtcNow, file.Players.Select(player => player.Id).ToArray());
        context.GameSessions.Add(running);
        await context.SaveChangesAsync(Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Store(db).ExportAsync([running.Id], "test", Token));
    }

    [Fact(DisplayName = "Mixed imports preserve module boundaries and prune unused dependencies")]
    public async Task MixedImportsPreserveModuleBoundariesPruneUnusedDependenciesAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        BgtFile manual = File("winner", firstRank: 1, secondRank: 1);
        BgtGame other = new(Guid.NewGuid(), ManualGame.CreateKey(), 1, Json(Config("Other")));
        BgtGame ark = new(Guid.NewGuid(), "ark-nova", 3, Json(new ArkNovaTransferReferences([])));
        BgtGameSession arkSession = manual.GameSessions[0] with {
            Id = Guid.NewGuid(), GameId = ark.Id,
            Players = manual.GameSessions[0].Players.Select((player, index) => player with { Placement = index + 1 }).ToArray(),
            Data = Json(new ArkNovaTransferGameSession(manual.Players.Select((player, index) => new ArkNovaTransferPlayer(player.Id,
                (PlayerColor)(index + 1), index + 1, 20 - index, 5, null, [])).ToArray()))
        };
        BgtFile file = manual with { Games = [manual.Games[0], other, ark], GameSessions = [manual.GameSessions[0], manual.GameSessions[0] with { Id = Guid.NewGuid(), GameId = other.Id }, arkSession] };
        HistoryTransferPersistence initialStore = Store(db);
        ImportPlan initialPlan = await AnalyzeAsync(db, file);
        await initialStore.CommitAsync(initialPlan, Token);
        BgtFile export = await new HistoryTransferQuery(Store(db), Format).ExportAsync(file.GameSessions.Select(session => session.Id).ToArray(), "test", Token);
        Assert.Equal(3, export.Games.Length);
        Assert.Equal(3, export.GameSessions.Length);
        await using SliceDatabase target = await SliceDatabase.CreateAsync();
        HistoryTransferPersistence targetStore = Store(target);
        ImportPlan targetPlan = await AnalyzeAsync(target, export);
        await targetStore.CommitAsync(targetPlan, Token);
        await using BoardgameTrackerDbContext context = target.CreateDbContext();
        Assert.Equal(2, await context.ManualGameSessions.CountAsync(Token));
        Assert.Equal(2, await context.ArkNovaGameSessionPlayers.CountAsync(Token));
        Assert.Equal(3, await context.GroupGames.Where(assignment => assignment.GroupId == file.Groups[0].Id).CountAsync(Token));
        ImportPlan repeat = await AnalyzeAsync(target, export);
        Assert.Empty(repeat.Games);
        Assert.Empty(repeat.GameConflicts);
        Assert.Equal(3, repeat.Skipped);
        JsonNode invalid = JsonNode.Parse(JsonSerializer.Serialize(export, BgtFormat.JsonOptions))!;
        int arkIndex = Array.FindIndex(export.GameSessions, session => session.GameId == export.Games.Single(game => game.Key == "ark-nova").Id);
        invalid["gameSessions"]![arkIndex]!["players"]![0]!["placement"] = null;
        await Assert.ThrowsAnyAsync<Exception>(() => Format.ReadAsync(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(invalid.ToJsonString())), Token));
    }

    [Fact(DisplayName = "Changed matches require reanalysis and preserve removed links")]
    public async Task ChangedMatchesRequireReanalysisPreserveRemovedLinksAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        BgtFile source = File("none", colors: false, order: false, firstRank: null, secondRank: null);
        source = source with {
            Players = [source.Players[0] with { Name = db.First.Name }, source.Players[1] with { Name = db.Second.Name }],
            Groups = [source.Groups[0] with { Name = db.Group.Name }]
        };
        Guid game = await new ManualGameUseCase(db, new GameEnabledStoreFake()).SaveAsync(new(null, "Manual", "L", 1, 12, new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual)), Token);
        HistoryTransferQuery transferQuery = new(Store(db), Format);
        HistoryTransferUseCase transfer = new(Store(db), Format);
        ImportPlan initial = await AnalyzeAsync(db, source);
        ImportPlan plan = transferQuery.Resolve(initial, games: [new(source.Games[0].Id, game)]);
        Assert.False(Assert.Single(plan.Groups).IsNew);
        await using (BoardgameTrackerDbContext context = db.CreateDbContext()) {
            (await context.ManualGames.AsTracking().SingleAsync(Token)).SetConfiguration(new(ManualResultMode.None, ManualPointsMode.PerPlayer, false, false, ManualPointsResultMode.Manual, false, false));
            await context.SaveChangesAsync(Token);
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => transfer.CommitAsync(plan, Token));
        initial = await AnalyzeAsync(db, source);
        plan = transferQuery.Resolve(initial, games: [new(source.Games[0].Id, game)]);
        await transfer.CommitAsync(plan, Token);
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Empty(await verify.GroupGames.Where(assignment => assignment.GameId == game).ToArrayAsync(Token));
        Assert.Empty(await verify.GroupGamePlayerDefaults.ToArrayAsync(Token));
        Assert.Equal(2, await verify.Players.CountAsync(Token));
        Assert.Single(await verify.Groups.ToArrayAsync(Token));
    }
}
