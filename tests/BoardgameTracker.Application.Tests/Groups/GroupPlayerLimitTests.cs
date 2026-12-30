using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Groups;

public sealed class GroupPlayerLimitTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static CreateGroupCommand Command(string name, int count, params Guid[] games)
        => new(name, Enumerable.Range(1, count).Select(index => new CreateGroupPlayerInput(null, name + index, false)).ToArray(), games);

    [Theory(DisplayName = "Player limits prevent partial group creation")]
    [InlineData(4)]
    [InlineData(5)]
    public async Task PlayerLimitsPreventPartialGroupCreationAsync(int count) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        CreateGroupUseCase create = new(database);
        if (count == 4)
            await create.CreateGroupAsync(Command("New", count, database.GameId), Token);
        else
            await Assert.ThrowsAsync<GroupPlayerLimitExceededException>(() =>
                create.CreateGroupAsync(Command("New", count, database.GameId), Token));
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Equal(count == 4 ? 6 : 2, await verify.Players.CountAsync(Token));
        Assert.Equal(count == 4 ? 2 : 1, await verify.Groups.CountAsync(Token));
        Assert.Equal(count == 4 ? 1 : 0, await verify.GroupGames.CountAsync(Token));
    }

    [Theory(DisplayName = "Oversized groups cannot acquire an assignment")]
    [InlineData("add")]
    [InlineData("edit")]
    [InlineData("reuse")]
    [InlineData("reactivate")]
    public async Task OversizedGroupsCannotAcquireAssignmentAsync(string route) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Guid groupId = await new CreateGroupUseCase(database).CreateGroupAsync(Command("Large", 5), Token);
        Guid[] players;
        await using (BoardgameTrackerDbContext seed = database.CreateDbContext()) {
            Group group = await seed.Groups.AsTracking().Include(group => group.Players).SingleAsync(group => group.Id == groupId, Token);
            group.IsArchived = route == "reactivate";
            players = group.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder).Select(groupPlayer => groupPlayer.PlayerId).ToArray();
            await seed.SaveChangesAsync(Token);
        }

        Task SaveAsync()
            => route switch {
                "add" => new AddGroupGameUseCase(database).AddGroupGameAsync(groupId, database.GameId, Token),
                "edit" => new EditGroupUseCase(database).UpdateGroupAsync(new(groupId, "Changed", true, players.Reverse().ToArray(), [database.GameId]), Token),
                _ => new ReuseGroupUseCase(database).ReuseGroupAsync(new(groupId, players, [database.GameId],
                    route == "reactivate" ? GroupReuseAction.Reactivate : GroupReuseAction.UseExisting), Token)
            };

        await Assert.ThrowsAsync<GroupPlayerLimitExceededException>(SaveAsync);
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Group saved = await verify.Groups.Include(group => group.Players).SingleAsync(group => group.Id == groupId, Token);
        Assert.Equal("Large", saved.Name);
        Assert.Equal(route == "reactivate", saved.IsArchived);
        Assert.Equal(players, saved.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder).Select(groupPlayer => groupPlayer.PlayerId));
        Assert.Empty(await verify.GroupGames.ToArrayAsync(Token));
        Game selectedGame = await verify.Games.SingleAsync(Token);
        IReadOnlyList<Group> availableGroups = await new GroupsQuery(database).ListAvailableForGameAsync(selectedGame, Token);
        Assert.DoesNotContain(availableGroups, group => group.Id == groupId);
        Assert.Empty((await new GroupsQuery(database).GetEditDetailsAsync(groupId, Token))!.Games);
    }

    [Theory(DisplayName = "Four stored members permit assignment through every write path")]
    [InlineData("add")]
    [InlineData("edit")]
    [InlineData("reuse")]
    [InlineData("reactivate")]
    public async Task FourStoredMembersPermitAssignmentThroughEveryWritePathAsync(string route) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Guid groupId = await new CreateGroupUseCase(database).CreateGroupAsync(Command("Four", 4), Token);
        Guid[] players;
        await using (BoardgameTrackerDbContext seed = database.CreateDbContext()) {
            Group group = await seed.Groups.AsTracking().Include(group => group.Players).SingleAsync(group => group.Id == groupId, Token);
            group.IsArchived = route == "reactivate";
            players = group.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder).Select(groupPlayer => groupPlayer.PlayerId).ToArray();
            await seed.SaveChangesAsync(Token);
        }
        switch (route) {
            case "add":
                await new AddGroupGameUseCase(database).AddGroupGameAsync(groupId, database.GameId, Token);
                break;
            case "edit":
                await new EditGroupUseCase(database).UpdateGroupAsync(new(groupId, "Edited", false, players, [database.GameId]), Token);
                break;
            default:
                await new ReuseGroupUseCase(database).ReuseGroupAsync(new(groupId, players, [database.GameId],
                    route == "reactivate" ? GroupReuseAction.Reactivate : GroupReuseAction.UseExisting), Token);
                break;
        }
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        GroupGame assignment = Assert.Single(await verify.GroupGames.ToArrayAsync(Token));
        Assert.Equal(groupId, assignment.GroupId);
        Assert.Equal(database.GameId, assignment.GameId);
        Assert.False((await verify.Groups.SingleAsync(group => group.Id == groupId, Token)).IsArchived);
    }

    [Theory(DisplayName = "Minimum is enforced across all write paths")]
    [InlineData("create", 2)]
    [InlineData("add", 2)]
    [InlineData("edit", 2)]
    [InlineData("reuse", 2)]
    [InlineData("reactivate", 2)]
    [InlineData("create", 3)]
    [InlineData("add", 3)]
    [InlineData("edit", 3)]
    [InlineData("reuse", 3)]
    [InlineData("reactivate", 3)]
    public async Task MinimumIsEnforcedAcrossAllWritePathsAsync(string route, int count) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            Game game = await db.Games.AsTracking().SingleAsync(Token);
            game.SetMetadata(game.Name, game.BadgeText, 3, 4);
            await db.SaveChangesAsync(Token);
        }
        Guid groupId = await new CreateGroupUseCase(database).CreateGroupAsync(Command("Minimum", count), Token);
        Guid[] players;
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            Group group = await db.Groups.AsTracking().Include(group => group.Players).SingleAsync(group => group.Id == groupId, Token);
            group.IsArchived = route == "reactivate";
            players = group.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder).Select(groupPlayer => groupPlayer.PlayerId).ToArray();
            await db.SaveChangesAsync(Token);
        }

        Task SaveAsync()
            => route switch {
                "create" => new CreateGroupUseCase(database).CreateGroupAsync(Command("Created", count, database.GameId), Token),
                "add" => new AddGroupGameUseCase(database).AddGroupGameAsync(groupId, database.GameId, Token),
                "edit" => new EditGroupUseCase(database).UpdateGroupAsync(new(groupId, "Changed", false, players, [database.GameId]), Token),
                _ => new ReuseGroupUseCase(database).ReuseGroupAsync(new(groupId, players, [database.GameId],
                    route == "reactivate" ? GroupReuseAction.Reactivate : GroupReuseAction.UseExisting), Token)
            };

        if (count < 3)
            await Assert.ThrowsAsync<GroupPlayerMinimumNotMetException>(SaveAsync);
        else
            await SaveAsync();
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Equal(count < 3 ? 0 : 1, await verify.GroupGames.CountAsync(Token));
        Assert.Equal(count < 3 || route != "create" ? 2 : 3, await verify.Groups.CountAsync(Token));
        Assert.Equal(2 + count + (count >= 3 && route == "create" ? count : 0), await verify.Players.CountAsync(Token));
        Group stored = await verify.Groups.SingleAsync(group => group.Id == groupId, Token);
        Assert.Equal(count < 3 && route == "reactivate", stored.IsArchived);
        if (count < 3)
            Assert.Equal("Minimum", stored.Name);

        Game selectedGame = await verify.Games.SingleAsync(Token);
        IReadOnlyList<Group> availableGroups = await new GroupsQuery(database).ListAvailableForGameAsync(selectedGame, Token);
        bool availableOrAssigned = availableGroups.Any(group => group.Id == groupId)
            || await verify.GroupGames.AnyAsync(assignment => assignment.GroupId == groupId, Token);
        Assert.Equal(count >= 3, availableOrAssigned);
    }

    [Fact(DisplayName = "Factory rejects oversized assignment without persisting draft rows")]
    public async Task FactoryRejectsOversizedAssignmentWithoutPersistingDraftRowsAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            Player[] players = Enumerable.Range(1, 5).Select(index => new Player("Direct" + index)).ToArray();
            Group group = new("Direct", players.Select(player => player.Id).ToArray());
            db.Players.AddRange(players);
            db.Groups.Add(group);
            Game game = await db.Games.SingleAsync(game => game.Id == database.GameId, Token);
            Assert.Throws<GroupPlayerLimitExceededException>(() =>
                db.GroupGames.Add(GroupGame.Create(group, game)));
        }
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Equal(2, await verify.Players.CountAsync(Token));
        Assert.Single(await verify.Groups.ToArrayAsync(Token));
        Assert.Empty(await verify.GroupGames.ToArrayAsync(Token));
    }

    [Theory(DisplayName = "Existing assignment is preserved when limits change")]
    [InlineData("add")]
    [InlineData("edit")]
    [InlineData("reuse")]
    [InlineData("reactivate")]
    public async Task ExistingAssignmentIsPreservedWhenLimitsChangeAsync(string route) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(archived: route == "reactivate");
        await new AddGroupGameUseCase(database).AddGroupGameAsync(database.Group.Id, database.GameId, Token);
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            Game game = await db.Games.AsTracking().SingleAsync(Token);
            game.SetMetadata(game.Name, game.BadgeText, 3, 4);
            await db.SaveChangesAsync(Token);
        }
        Guid[] players = [database.First.Id, database.Second.Id];
        switch (route) {
            case "add":
                await new AddGroupGameUseCase(database).AddGroupGameAsync(database.Group.Id, database.GameId, Token);
                break;
            case "edit":
                await new EditGroupUseCase(database).UpdateGroupAsync(new(database.Group.Id, "Edited", false,
                    players.Reverse().ToArray(), [database.GameId]), Token);
                break;
            default:
                await new ReuseGroupUseCase(database).ReuseGroupAsync(new(database.Group.Id, players, [database.GameId],
                    route == "reactivate" ? GroupReuseAction.Reactivate : GroupReuseAction.UseExisting), Token);
                break;
        }
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        GroupGame assignment = Assert.Single(await verify.GroupGames.ToArrayAsync(Token));
        Assert.Equal(database.Group.Id, assignment.GroupId);
        Assert.Equal(database.GameId, assignment.GameId);
        Assert.False((await verify.Groups.SingleAsync(Token)).IsArchived);
    }

    [Theory(DisplayName = "Both save paths reload factory-created assignments")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BothSavePathsReloadFactoryCreatedAssignmentsAsync(bool synchronous) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            Game game = await db.Games.SingleAsync(game => game.Id == database.GameId, Token);
            db.GroupGames.Add(GroupGame.Create(database.Group, game));
            if (synchronous)
                db.SaveChanges();
            else
                await db.SaveChangesAsync(Token);
        }
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        GroupGame assignment = Assert.Single(await verify.GroupGames.ToArrayAsync(Token));
        Assert.Equal(database.Group.Id, assignment.GroupId);
        Assert.Equal(database.GameId, assignment.GameId);
    }

    [Fact(DisplayName = "Add uses stored limits without module registration")]
    public async Task AddUsesStoredLimitsWithoutModuleRegistrationAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Game game = new("unregistered", "unregistered", "unregistered", 1, 8);
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            db.Games.Add(game);
            await db.SaveChangesAsync(Token);
        }
        await new AddGroupGameUseCase(database).AddGroupGameAsync(database.Group.Id, game.Id, Token);
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Equal(game.Id, Assert.Single(await verify.GroupGames.ToArrayAsync(Token)).GameId);
    }

    [Fact(DisplayName = "Reuse uses stored membership and rejects mismatched draft")]
    public async Task ReuseUsesStoredMembershipAndRejectsMismatchedDraftAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Guid groupId = await new CreateGroupUseCase(database).CreateGroupAsync(Command("Large", 5), Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ReuseGroupUseCase(database)
            .ReuseGroupAsync(new(groupId, [database.First.Id], [database.GameId], GroupReuseAction.UseExisting), Token));
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Empty(await verify.GroupGames.ToArrayAsync(Token));
    }
}
