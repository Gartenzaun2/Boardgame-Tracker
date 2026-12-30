using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Core.Groups;

namespace BoardgameTracker.Application.Tests.Groups;

public sealed class EditGroupUseCaseTests {
    [Fact(DisplayName = "Editing changes name, order and archive state while retaining members")]
    public async Task EditingChangesNameOrderArchiveStateWhileRetainingMembersAsync() {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Group group = new("Alt", [first, second]);
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await using (BoardgameTrackerDbContext seed = database.CreateDbContext()) {
            foreach (var groupPlayer in group.Players)
                seed.Players.Add(new Player(groupPlayer.PlayerId.ToString(), false, groupPlayer.PlayerId));
            seed.Groups.Add(group);
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        EditGroupUseCase useCase = new(database);

        await useCase.UpdateGroupAsync(new EditGroupCommand(
            group.Id, "Neu", true, [second, first], []), TestContext.Current.CancellationToken);

        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        group = await db.Groups.Include(candidate => candidate.Players).SingleAsync(candidate => candidate.Id == group.Id, TestContext.Current.CancellationToken);
        Assert.Equal("Neu", group.Name);
        Assert.True(group.IsArchived);
        Assert.Equal(2, group.Players.Count);
        Assert.Equal(1, group.Players.Single(groupPlayer => groupPlayer.PlayerId == second).DefaultOrder);
        Assert.Equal(2, group.Players.Single(groupPlayer => groupPlayer.PlayerId == first).DefaultOrder);
    }

    [Fact(DisplayName = "Renaming leaves the group active")]
    public async Task RenamingLeavesGroupActiveAsync() {
        Group group = new("Einmalig", [Guid.NewGuid()]);
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await using (BoardgameTrackerDbContext seed = database.CreateDbContext()) {
            foreach (var groupPlayer in group.Players)
                seed.Players.Add(new Player(groupPlayer.PlayerId.ToString(), false, groupPlayer.PlayerId));
            seed.Groups.Add(group);
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        EditGroupUseCase useCase = new(database);

        await useCase.UpdateGroupAsync(new EditGroupCommand(
            group.Id, "Renamed", false, [group.Players.Single().PlayerId], []), TestContext.Current.CancellationToken);

        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Group saved = await verify.Groups.SingleAsync(candidate => candidate.Id == group.Id, TestContext.Current.CancellationToken);
        Assert.Equal("Renamed", saved.Name);
        Assert.False(saved.IsArchived);
    }

    [Fact(DisplayName = "Saving an unchanged group preserves its state")]
    public async Task SavingUnchangedGroupPreservesStateAsync() {
        Group group = new("Stammgruppe", [Guid.NewGuid()]);
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await using (BoardgameTrackerDbContext seed = database.CreateDbContext()) {
            foreach (var groupPlayer in group.Players)
                seed.Players.Add(new Player(groupPlayer.PlayerId.ToString(), false, groupPlayer.PlayerId));
            seed.Groups.Add(group);
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        EditGroupUseCase useCase = new(database);

        await useCase.UpdateGroupAsync(new EditGroupCommand(
            group.Id, group.Name, false, [group.Players.Single().PlayerId], []), TestContext.Current.CancellationToken);

        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.False((await verify.Groups.SingleAsync(candidate => candidate.Id == group.Id, TestContext.Current.CancellationToken)).IsArchived);
    }

    [Fact(DisplayName = "Reordering cannot replace group members")]
    public async Task ReorderingCannotReplaceGroupMembersAsync() {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Group group = new("Freitagabend", [first, second]);
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await using (BoardgameTrackerDbContext seed = database.CreateDbContext()) {
            foreach (var groupPlayer in group.Players)
                seed.Players.Add(new Player(groupPlayer.PlayerId.ToString(), false, groupPlayer.PlayerId));
            seed.Groups.Add(group);
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        EditGroupUseCase useCase = new(database);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            useCase.UpdateGroupAsync(new EditGroupCommand(
                group.Id, group.Name, false, [first, Guid.NewGuid()], []), TestContext.Current.CancellationToken));
    }
}
