using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Application.Persistence;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Application.Tests.Groups;

public sealed class CreateGroupUseCaseTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "Creates a group in the requested player order")]
    public async Task CreatesGroupInRequestedPlayerOrderAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Guid existingPlayerId = database.First.Id;

        CreateGroupUseCase useCase = new(database);

        Guid groupId = await useCase.CreateGroupAsync(new CreateGroupCommand(
            "Freitagabend",
            [
                new CreateGroupPlayerInput(existingPlayerId, "Anna", false),
                new CreateGroupPlayerInput(null, "Gast", true)
            ], []), Token);

        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Group savedGroup = await db.Groups.Include(group => group.Players).SingleAsync(group => group.Id == groupId, Token);
        Player guest = await db.Players.SingleAsync(player => player.IsGuest, Token);
        Assert.NotEqual(Guid.Empty, groupId);
        Assert.True(guest.IsGuest);
        Assert.Equal(3, await db.Players.CountAsync(Token));
        Assert.Collection(
            savedGroup.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder),
            first => Assert.Equal(existingPlayerId, first.PlayerId),
            second => Assert.Equal(guest.Id, second.PlayerId));
    }

    [Fact(DisplayName = "Rejects inactive or missing players during group creation")]
    public async Task RejectsInactiveOrMissingPlayersDuringGroupCreationAsync() {
        Guid playerId = Guid.NewGuid();
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        CreateGroupUseCase useCase = new(database);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            useCase.CreateGroupAsync(new CreateGroupCommand(
                "Freitagabend",
                [new CreateGroupPlayerInput(playerId, "Anna", false)], []), Token));
    }
}
