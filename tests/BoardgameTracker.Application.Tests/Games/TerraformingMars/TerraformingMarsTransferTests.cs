using System.Text.Json;
using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Application.Games.TerraformingMars.History.Transfer;
using BoardgameTracker.Application.Games.TerraformingMars.Persistence;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Games.TerraformingMars;

public sealed class TerraformingMarsTransferTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly TerraformingMarsCatalog _catalog = TerraformingMarsCatalog.LoadBuiltIn();
    private readonly Guid _planId = Guid.NewGuid();
    private readonly Guid _firstPlayerId = Guid.NewGuid();
    private readonly Guid _secondPlayerId = Guid.NewGuid();

    private BgtFile CreateHistory() {
        DateTimeOffset now = new(2026, 12, 21, 14, 0, 0, TimeSpan.Zero);
        BgtPlayer[] players = [new(_firstPlayerId, "One", false, false, now), new(_secondPlayerId, "Two", false, false, now)];
        BgtGroup group = new(Guid.NewGuid(), "History", false, false, [new(_firstPlayerId, 1), new(_secondPlayerId, 2)]);
        BgtGame game = new(Guid.NewGuid(), "terraforming-mars", 1, Json(new TerraformingMarsTransferGame(
            [new(_planId, "Remote", true), new(Guid.NewGuid(), "Unused", false)], [new(_planId, "User", true)])));
        TerraformingMarsTransferSession detail = new(_planId.ToString("N").ToUpperInvariant(), null, null, null, null,
            [new(_firstPlayerId, null, _planId.ToString(), 10), new(_secondPlayerId, PlayerColor.Green, null, 0)]);
        BgtGameSession session = new(Guid.NewGuid(), game.Id, group.Id, now, now.AddTicks(3), now.AddTicks(3),
            [new(_firstPlayerId, null, 1), new(_secondPlayerId, null, 2)], Json(detail));
        return new(3, "test", now, [game], players, [group], [session]);
    }

    private static JsonElement Json<T>(T value)
        => JsonSerializer.SerializeToElement(value, BgtFormat.JsonOptions);

    [Fact(DisplayName = "History retains unknown fields, prunes unused content and matches GUIDs by type")]
    public async Task RoundTripsPartialHistoryAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        await new TerraformingMarsReferenceDataSeeder(_catalog).ExecuteAsync(db, Token);
        db.Add(new TerraformingMarsMaterial(TerraformingMarsMaterialKind.Plan, _planId, "Local"));
        await db.SaveChangesAsync(Token);

        BgtFile file = CreateHistory();
        HistoryTransferPersistence store = new(database, [new TerraformingMarsTransferPersistence()]);
        HistoryTransferQuery query = new(store, new([new TerraformingMarsTransferSchema(_catalog)]));
        using MemoryStream stream = new(JsonSerializer.SerializeToUtf8Bytes(file, BgtFormat.JsonOptions));
        ImportPlan plan = await query.AnalyzeAsync(stream, Token);
        TransferPreview preview = await query.PreviewAsync(plan, Token);
        Assert.Equal([new TransferReferenceCount(1, 0, "Plans"), new TransferReferenceCount(0, 1, "Corporations")], preview.References);
        await store.CommitAsync(plan, Token);
        BgtFile exported = await query.ExportAsync([file.GameSessions[0].Id], "test", Token);
        TerraformingMarsTransferGame content = exported.Games[0].Data.Deserialize<TerraformingMarsTransferGame>(BgtFormat.JsonOptions)!;
        Assert.Equal("Local", Assert.Single(content.Plans).UserName);
        Assert.True(Assert.Single(content.Corporations).IsArchived);
        TerraformingMarsTransferSession detail = exported.GameSessions[0].Data.Deserialize<TerraformingMarsTransferSession>(BgtFormat.JsonOptions)!;
        Assert.Equal(_planId.ToString(), detail.PlanId);
        Assert.Null(detail.CaptureCorporations);
        Assert.Null(detail.CaptureGenerations);
        Assert.Null(detail.GenerationDurationTicks);
        Assert.Null(exported.GameSessions[0].AdministrationDurationTicks);
        Assert.All(exported.GameSessions[0].Players, player => Assert.Null(player.Order));
        Assert.Null(detail.Players.Single(player => player.Points == 10).Color);
        Assert.Equal(2, await db.Set<TerraformingMarsMaterial>().CountAsync(item => item.UserName != null, Token));
    }

    [Theory(DisplayName = "Invalid historical durations cannot overflow or silently lose ticks")]
    [InlineData(-1, 4)]
    [InlineData(0, 0)]
    [InlineData(3, long.MaxValue)]
    public void RejectsInvalidDurations(long first, long second) {
        BgtFile file = CreateHistory();
        BgtGameSession session = file.GameSessions[0];
        TerraformingMarsTransferSession data = session.Data.Deserialize<TerraformingMarsTransferSession>(BgtFormat.JsonOptions)!;
        file.GameSessions[0] = session with {
            AdministrationDurationTicks = 0,
            Players = [new(_firstPlayerId, 1, 1), new(_secondPlayerId, 2, 2)],
            Data = Json(data with { CaptureGenerations = true, Drafting = true, GenerationDurationTicks = [first, second] })
        };
        Assert.Throws<InvalidDataException>(() => new BgtFormat([new TerraformingMarsTransferSchema(_catalog)]).Validate(file));
    }

    [Theory(DisplayName = "Missing or mistyped material references cannot be imported")]
    [InlineData("ecoline")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("unknown")]
    public void RejectsInvalidPlan(string planId) {
        BgtFile file = CreateHistory();
        BgtGameSession session = file.GameSessions[0];
        TerraformingMarsTransferSession data = session.Data.Deserialize<TerraformingMarsTransferSession>(BgtFormat.JsonOptions)!;
        file.GameSessions[0] = session with { Data = Json(data with { PlanId = planId }) };
        Assert.Throws<InvalidDataException>(() => new BgtFormat([new TerraformingMarsTransferSchema(_catalog)]).Validate(file));
    }
}
