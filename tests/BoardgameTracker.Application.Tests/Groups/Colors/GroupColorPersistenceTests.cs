using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Groups.Colors;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Groups.Colors;

public sealed class GroupColorPersistenceTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "Rejects default colors for unknown players")]
    public async Task RejectsDefaultColorsUnknownPlayersAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        Dictionary<Guid, PlayerColor?> colors = fixture.Colors();
        colors.Remove(fixture.First.Id);
        colors.Add(Guid.NewGuid(), PlayerColor.Blue);
        await Assert.ThrowsAsync<DbUpdateException>(() => fixture.ReplaceColorsAsync(colors));
        await fixture.AssertOriginalAsync();
    }

    [Fact(DisplayName = "Rejects duplicate default colors")]
    public async Task RejectsDuplicateDefaultColorsAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        Dictionary<Guid, PlayerColor?> colors = fixture.Colors();
        colors[fixture.Second.Id] = PlayerColor.Blue;
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.ReplaceColorsAsync(colors));
        await fixture.AssertOriginalAsync();
    }

    [Fact(DisplayName = "Rejects undefined default colors")]
    public async Task RejectsUndefinedDefaultColorsAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        Dictionary<Guid, PlayerColor?> colors = fixture.Colors();
        colors[fixture.First.Id] = (PlayerColor)999;
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => fixture.ReplaceColorsAsync(colors));
        await fixture.AssertOriginalAsync();
    }

    [Fact(DisplayName = "General group edits preserve game defaults")]
    public async Task GeneralGroupEditsPreserveGameDefaultsAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        await fixture.UseCase.UpdateGroupAsync(fixture.Command(), Token);
        EditGroupDetails result = (await fixture.Query.GetEditDetailsAsync(fixture.Group.Id, Token))!;
        Assert.Equal("Neu", result.Group.Name);
        Assert.True(result.Group.IsArchived);
        Assert.Equal(fixture.Second.Id, result.Group.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder).ToArray()[0].PlayerId);
        await fixture.AssertColorsAsync();
    }

    [Fact(DisplayName = "General edits skip reading and replacing game defaults")]
    public async Task GeneralEditsSkipReadingReplacingGameDefaultsAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        await using (BoardgameTrackerDbContext db = fixture.CreateDbContext())
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectColorInsert BEFORE INSERT ON GroupGamePlayerDefaults BEGIN SELECT RAISE(ABORT, 'unexpected color write'); END;", Token);
        await fixture.UseCase.UpdateGroupAsync(fixture.Command(), Token);
        await fixture.AssertColorsAsync();
        Assert.Equal("Neu", (await fixture.Query.GetEditDetailsAsync(fixture.Group.Id, Token))!.Group.Name);
    }

    [Fact(DisplayName = "Failed color inserts roll back defaults")]
    public async Task FailedColorInsertsRollBackDefaultsAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        await using (BoardgameTrackerDbContext db = fixture.CreateDbContext())
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectColorInsert BEFORE INSERT ON GroupGamePlayerDefaults BEGIN SELECT RAISE(ABORT, 'test'); END;", Token);
        await Assert.ThrowsAsync<DbUpdateException>(() => fixture.ReplaceColorsAsync(fixture.Colors()));
        await fixture.AssertOriginalAsync();
    }

    [Fact(DisplayName = "Loading members creates no missing game defaults")]
    public async Task LoadingMembersCreatesNoMissingGameDefaultsAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        await using (BoardgameTrackerDbContext db = fixture.CreateDbContext())
            await db.GroupGamePlayerDefaults.ExecuteDeleteAsync(Token);
        EditGroupDetails result = (await fixture.Query.GetEditDetailsAsync(fixture.Group.Id, Token))!;
        Assert.Equal(2, result.Group.Players.Count);
        await using BoardgameTrackerDbContext verify = fixture.CreateDbContext();
        Assert.Empty(await verify.GroupGamePlayerDefaults.ToArrayAsync(Token));
    }

    [Fact(DisplayName = "Creating a group accepts mixed players without writing defaults")]
    public async Task CreatingGroupAcceptsMixedPlayersWithoutWritingDefaultsAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        Guid id = await new CreateGroupUseCase(fixture).CreateGroupAsync(new("Neu",
            [new(null, "Chris", false), new(fixture.First.Id, fixture.First.Name, false)], []), Token);
        EditGroupDetails result = (await fixture.Query.GetEditDetailsAsync(id, Token))!;
        Assert.Equal("Chris", result.Group.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder).ToArray()[0].Player.Name);
        Assert.Equal(fixture.First.Id, result.Group.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder).ToArray()[1].PlayerId);
        await fixture.AssertColorsAsync();
        await using BoardgameTrackerDbContext verify = fixture.CreateDbContext();
        Assert.Empty(await verify.GroupGamePlayerDefaults.Where(player => player.GroupId == id).ToArrayAsync(Token));
    }

    [Fact(DisplayName = "Membership failure rolls back the group and new player")]
    public async Task MembershipFailureRollsBackGroupNewPlayerAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        await using (BoardgameTrackerDbContext db = fixture.CreateDbContext())
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectMembership BEFORE INSERT ON GroupPlayers BEGIN SELECT RAISE(ABORT, 'test'); END;", Token);
        await Assert.ThrowsAsync<DbUpdateException>(() => new CreateGroupUseCase(fixture).CreateGroupAsync(
            new("Neu", [new(null, "Chris", false)], []), Token));
        await using BoardgameTrackerDbContext verify = fixture.CreateDbContext();
        Assert.Equal(1, await verify.Groups.CountAsync(Token));
        Assert.Equal(2, await verify.Players.CountAsync(Token));
        await fixture.AssertColorsAsync();
    }

    [Fact(DisplayName = "Colorless game has no choices and common edits preserve defaults")]
    public async Task ColorlessGameHasNoChoicesAndCommonEditsPreserveDefaultsAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        GamePlayerColorCatalog catalog = new([ArkNovaPlayerColors.Rules]);
        Assert.Empty(catalog.Get("without-colors").AllowedColors);
        Assert.Throws<ArgumentOutOfRangeException>(() => catalog.Get("without-colors").Validate([PlayerColor.Blue]));
        await fixture.UseCase.UpdateGroupAsync(fixture.Command(), Token);
        await fixture.AssertColorsAsync();
    }

    [Fact(DisplayName = "Rejects a global color outside the game palette")]
    public async Task RejectsGlobalColorOutsideGamePaletteAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        Dictionary<Guid, PlayerColor?> colors = fixture.Colors();
        colors[fixture.First.Id] = PlayerColor.Green;
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => fixture.ReplaceColorsAsync(colors));
        await fixture.AssertOriginalAsync();
    }

    [Theory(DisplayName = "Reuse or reactivate preserves existing defaults")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReuseOrReactivatePreservesExistingDefaultsAsync(bool archived) {
        await using Fixture fixture = await Fixture.CreateAsync();
        await using (BoardgameTrackerDbContext db = fixture.CreateDbContext()) {
            (await db.Groups.AsTracking().SingleAsync(Token)).IsArchived = archived;
            await db.SaveChangesAsync(Token);
        }
        await new ReuseGroupUseCase(fixture).ReuseGroupAsync(new(fixture.Group.Id,
            [fixture.Second.Id, fixture.First.Id], [], archived ? GroupReuseAction.Reactivate : GroupReuseAction.UseExisting), Token);
        await fixture.AssertOriginalAsync();
    }

    private sealed class Fixture : IDbContextFactory<BoardgameTrackerDbContext>, IAsyncDisposable {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");
        public Player First { get; } = new("Anna");
        public Player Second { get; } = new("Ben");
        public Group Group { get; private set; } = null!;

        public BoardgameTracker.Core.Games.Game Game { get; } = new(ArkNovaGame.Key, ArkNovaGame.Name, ArkNovaGame.BadgeText, 1, 4);
        public GroupsQuery Query => new(this);
        public EditGroupUseCase UseCase => new(this);
        public BoardgameTrackerDbContext CreateDbContext()
            => new(new DbContextOptionsBuilder<BoardgameTrackerDbContext>().UseTestSqlite(_connection).Options);

        public static async Task<Fixture> CreateAsync() {
            Fixture fixture = new();
            await fixture._connection.OpenAsync(Token);
            fixture.Group = new("Alt", [fixture.First.Id, fixture.Second.Id]);
            await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
            await db.Database.EnsureCreatedAsync(Token);
            db.AddRange(fixture.First, fixture.Second, fixture.Group, fixture.Game, GroupGame.Create(fixture.Group, fixture.Game),
                new GroupGamePlayerDefaults(fixture.Group.Id, fixture.Game.Id, fixture.First.Id, PlayerColor.Blue),
                new GroupGamePlayerDefaults(fixture.Group.Id, fixture.Game.Id, fixture.Second.Id, PlayerColor.Red));
            await db.SaveChangesAsync(Token);
            return fixture;
        }

        public EditGroupCommand Command()
            => new(Group.Id, "Neu", true, [Second.Id, First.Id], [Game.Id]);

        public Dictionary<Guid, PlayerColor?> Colors()
            => new() { [First.Id] = PlayerColor.Blue, [Second.Id] = PlayerColor.Red };

        public async Task ReplaceColorsAsync(IReadOnlyDictionary<Guid, PlayerColor?> colors) {
            await using BoardgameTrackerDbContext db = CreateDbContext();
            await using var transaction = await db.Database.BeginTransactionAsync(Token);
            ArkNovaPlayerColors.Rules.Validate(colors.Values);
            await db.GroupGamePlayerDefaults.Where(color => color.GroupId == Group.Id && color.GameId == Game.Id).ExecuteDeleteAsync(Token);
            db.GroupGamePlayerDefaults.AddRange(colors.Where(pair => pair.Value.HasValue)
                .Select(pair => new GroupGamePlayerDefaults(Group.Id, Game.Id, pair.Key, pair.Value!.Value)));
            await db.SaveChangesAsync(Token);
            await transaction.CommitAsync(Token);
        }

        public async Task AssertColorsAsync() {
            await using BoardgameTrackerDbContext db = CreateDbContext();
            var colors = await db.GroupGamePlayerDefaults.Where(color => color.GroupId == Group.Id && color.GameId == Game.Id)
                .ToDictionaryAsync(color => color.PlayerId, color => color.Color, Token);
            Assert.Equal(2, colors.Count);
            Assert.Equal(PlayerColor.Blue, colors[First.Id]);
            Assert.Equal(PlayerColor.Red, colors[Second.Id]);
        }

        public async Task AssertOriginalAsync() {
            EditGroupDetails result = (await Query.GetEditDetailsAsync(Group.Id, Token))!;
            Assert.Equal("Alt", result.Group.Name);
            Assert.False(result.Group.IsArchived);
            Assert.Equal(First.Id, result.Group.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder).ToArray()[0].PlayerId);
            await AssertColorsAsync();
        }

        public ValueTask DisposeAsync()
            => _connection.DisposeAsync();
    }
}
