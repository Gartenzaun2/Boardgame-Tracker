using BoardgameTracker.Application.Tests.Presentation;
using BoardgameTracker.App.Persistence.SQLite;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Application.History;
using BoardgameTracker.App.Features.Players.EditPlayer;
using BoardgameTracker.App.Features.Players.ListPlayers;
using BoardgameTracker.Application.Players;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.GameSessions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Players;

public sealed class PlayerManagementTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "Player list filters guests and archived players independently")]
    [InlineData(false, false, "Anna", "No games")]
    [InlineData(true, false, "Anna", "Guest", "No games")]
    [InlineData(false, true, "Anna", "Archived", "No games")]
    [InlineData(true, true, "Anna", "Archived", "Archived guest", "Guest", "No games")]
    public async Task FilterPlayersAsync(bool guests, bool archived, params string[] expectedNames) {
        await using Database database = await Database.CreateAsync();

        IReadOnlyList<PlayerGameSessionOverview> rows = await database.Query.ListWithLatestGameSessionAsync(guests, archived, Token);

        Assert.Equal(expectedNames, rows.Select(row => row.Player.Name));
        Assert.Contains(rows, row => row.Player.Id == database.Players[0].Id);
        Assert.Equal(guests && archived, rows.Any(row => row.Player.Id == database.Players[4].Id));
        Assert.All(rows, row => {
            if (!guests)
                Assert.False(row.Player.IsGuest);
            if (!archived)
                Assert.False(row.Player.IsArchived);
        });
    }

    [Fact(DisplayName = "Group creation offers active guests but leaves archived players available only for editing")]
    public async Task SelectActivePlayersAsync() {
        await using Database database = await Database.CreateAsync();
        Guid archivedGuestId = database.Players[4].Id;

        IReadOnlyList<Player> players = await database.Query.ListSelectableForGroupAsync(Token);
        Player? archivedGuest = await database.Query.GetAsync(archivedGuestId, Token);

        Assert.Equal(new[] { "Anna", "Guest", "No games" }, players.Select(player => player.Name));
        Assert.NotNull(archivedGuest);
        Assert.Equal(archivedGuestId, archivedGuest.Id);
        Assert.True(archivedGuest.IsGuest);
        Assert.True(archivedGuest.IsArchived);
        Assert.Null(await database.Query.GetAsync(Guid.NewGuid(), Token));
    }

    [Theory(DisplayName = "Player lists use the latest start across game states")]
    [InlineData(GameSessionStatus.Running, true)]
    [InlineData(GameSessionStatus.Scoring, true)]
    [InlineData(GameSessionStatus.Completed, false)]
    public async Task PlayerListsUseLatestStartAcrossGameStatesAsync(GameSessionStatus latestStatus, bool isOpen) {
        DateTimeOffset before = DateTimeOffset.UtcNow;
        await using Database database = await Database.CreateAsync(latestStatus);
        DateTimeOffset after = DateTimeOffset.UtcNow;
        IReadOnlyList<PlayerGameSessionOverview> rows = await database.Query.ListWithLatestGameSessionAsync(cancellationToken: Token);
        PlayerGameSessionOverview player = rows.Single(row => row.Player.Id == database.Players[0].Id);
        Assert.Equal(database.Players[0].CreatedAt, player.Player.CreatedAt);
        Assert.InRange(player.Player.CreatedAt, before, after);
        Assert.Equal(database.Latest.Id, player.LastGameSessionId);
        Assert.Equal(database.Latest.StartedAt, player.LastStartedAt);
        Assert.Equal("test-game", player.LastGameKey);
        Assert.Equal(latestStatus, player.LastGameSessionStatus);
        Assert.Equal(isOpen, player.LastGameSessionStatus is GameSessionStatus.Running or GameSessionStatus.Scoring);
        PlayerGameSessionOverview unused = rows.Single(row => row.Player.Id == database.Players[1].Id);
        Assert.Null(unused.LastGameSessionId);
        Assert.Null(unused.LastGameKey);
        Assert.Null(unused.LastStartedAt);
        Assert.Null(unused.LastGameSessionStatus);
        Assert.Null(typeof(PlayerListViewModel).GetMethod("OpenLastGameSessionAsync"));
    }

    [Fact(DisplayName = "Player edits trim names and preserve relationships through archival")]
    public async Task PlayerEditsTrimNamesPreserveRelationshipsThroughArchivalAsync() {
        await using Database database = await Database.CreateAsync();
        Guid id = database.Players[0].Id;
        DateTimeOffset createdAt = database.Players[0].CreatedAt;
        await database.Edit.UpdatePlayerAsync(id, "  New name  ", true, Token);
        Player player = (await database.Query.GetAsync(id, Token))!;
        Assert.Equal("New name", player.Name);
        Assert.True(player.IsArchived);
        Assert.False(player.IsGuest);
        Assert.Equal(createdAt, player.CreatedAt);
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Assert.True(await db.GroupPlayers.AnyAsync(member => member.PlayerId == id, Token));
        Assert.Equal(3, await db.GameSessionPlayers.CountAsync(member => member.PlayerId == id, Token));
        var history = await new CompletedGameSessionsQuery(database).ListAsync(cancellationToken: Token);
        Assert.Equal("New name", Assert.Single(history).Players.Single(member => member.PlayerId == id).Name);
        await database.Edit.UpdatePlayerAsync(id, player.Name, false, Token);
        Assert.False((await database.Query.GetAsync(id, Token))!.IsArchived);
    }

    [Theory(DisplayName = "Edit rejects blank name through domain validation")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EditRejectsBlankNameThroughDomainValidationAsync(string name) {
        await using Database database = await Database.CreateAsync();
        Guid id = database.Players[0].Id;
        await Assert.ThrowsAsync<ArgumentException>(() => database.Edit.UpdatePlayerAsync(id, name, true, Token));
        Player player = (await database.Query.GetAsync(id, Token))!;
        Assert.Equal("Anna", player.Name);
        Assert.False(player.IsArchived);
    }

    [Fact(DisplayName = "Editor changes remain draft until save")]
    public async Task EditorChangesRemainDraftUntilSaveAsync() {
        await using Database database = await Database.CreateAsync();
        Guid id = database.Players[0].Id;
        EditPlayerViewModel editor = new(database.Query, database.Edit, new(database), new EditorNavigationFake(), NullLogger<EditPlayerViewModel>.Instance);
        await editor.LoadAsync(id, Token);
        editor.PlayerName = "Changed";
        editor.IsPlayerArchived = true;
        Assert.False((await database.Query.GetAsync(id, Token))!.IsArchived);
        Assert.Equal("Anna", (await database.Query.GetAsync(id, Token))!.Name);
        Assert.True(await editor.SaveAsync(Token));
        Assert.True((await database.Query.GetAsync(id, Token))!.IsArchived);
        Assert.Equal("Changed", (await database.Query.GetAsync(id, Token))!.Name);
    }

    [Fact(DisplayName = "Management filters players and switches segments")]
    public async Task ManagementFiltersPlayersAndSwitchesSegmentsAsync() {
        await using Database database = await Database.CreateAsync();
        PlayerListViewModel viewModel = new(database.Query, new(database), new EditorNavigationFake(), NullLogger<PlayerListViewModel>.Instance);
        await viewModel.LoadAsync(Token);
        Assert.False(viewModel.IncludeGuests);
        Assert.False(viewModel.IncludeArchived);
        viewModel.SelectGroups();
        Assert.True(viewModel.ShowGroups);
        viewModel.SelectPlayers();
        Assert.False(viewModel.ShowGroups);
        viewModel.IncludeGuests = true;
        viewModel.IncludeArchived = true;
        await viewModel.LoadAsync(Token);
        Assert.Equal(5, viewModel.Players.Count);
    }

    [Fact(DisplayName = "General player feature has no game specific references")]
    public void GeneralPlayerFeatureHasNoGameSpecificReferences() {
        System.Reflection.Assembly assembly = typeof(PlayerManagementTests).Assembly;
        string[] resources = assembly.GetManifestResourceNames().Where(name => name.StartsWith("PlayerFeature.", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(resources);
        foreach (string resource in resources) {
            using Stream stream = assembly.GetManifestResourceStream(resource)!;
            using StreamReader reader = new(stream);
            Assert.DoesNotContain("ArkNova", reader.ReadToEnd(), StringComparison.Ordinal);
        }
    }

    private sealed class Database : IDbContextFactory<BoardgameTrackerDbContext>, IAsyncDisposable {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");
        public Player[] Players { get; } = [new("Anna"), new("No games"), new("Guest", true), new("Archived"), new("Archived guest", true)];
        public GameSession Latest { get; private set; } = null!;

        public PlayersQuery Query => new(this);
        public EditPlayerUseCase Edit => new(this);
        public BoardgameTrackerDbContext CreateDbContext()
            => new(new DbContextOptionsBuilder<BoardgameTrackerDbContext>().UseTestSqlite(_connection).Options);

        public static async Task<Database> CreateAsync(GameSessionStatus latestStatus = GameSessionStatus.Scoring) {
            Database database = new();
            await database._connection.OpenAsync(Token);
            await using BoardgameTrackerDbContext db = database.CreateDbContext();
            await db.Database.EnsureCreatedAsync(Token);
            database.Players[3].IsArchived = true;
            database.Players[4].IsArchived = true;
            Game game = new("test-game", "test-game", "test-game", 1, 8);
            Group group = new("Group", database.Players.Select(player => player.Id).ToArray());
            db.AddRange(database.Players);
            db.AddRange(game, group);
            (GameSessionStatus Status, int Day)[] starts = [
                (GameSessionStatus.Completed, 1),
                (GameSessionStatus.Running, 2),
                (GameSessionStatus.Scoring, 3)
            ];
            foreach ((GameSessionStatus status, int originalDay) in starts) {
                int day = status == latestStatus ? 4 : originalDay;
                DateTimeOffset start = new(2026, 10, day, 12, 0, 0, TimeSpan.Zero);
                GameSession session = new(game.Id, group.Id, start, [database.Players[0].Id, database.Players[3].Id]);
                if (status != GameSessionStatus.Running)
                    session.BeginScoring(start.AddHours(1));
                if (status == GameSessionStatus.Completed) {
                    foreach (GameSessionPlayer player in session.Players)
                        player.Placement = 1;
                    session.Complete(start.AddHours(2));
                }
                db.Add(session);
                if (status == latestStatus)
                    database.Latest = session;
            }
            await db.SaveChangesAsync(Token);
            return database;
        }

        public ValueTask DisposeAsync()
            => _connection.DisposeAsync();
    }
}
