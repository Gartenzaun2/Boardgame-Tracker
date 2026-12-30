using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;
using BoardgameTracker.App.Games.ArkNova.PhotoRecognition;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring.PhotoRecognition;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class PhotoRecognitionTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "Camera and picker use the same frozen analyzer")]
    [InlineData(ArkNovaPhotoSource.Camera)]
    [InlineData(ArkNovaPhotoSource.Library)]
    public async Task CameraAndPickerUseTheSameFrozenAnalyzerAsync(ArkNovaPhotoSource source) {
        Input input = new();
        Engine engine = new();
        ArkNovaPhotoReviewFlow flow = new(input, new(engine));
        ArkNovaPhotoRecognitionResult? result = await flow.AnalyzeAsync(source, Token);
        Assert.Equal(source, input.Source);
        Assert.Equal(1, engine.Calls);
        Assert.True(result!.Registration.Success);
        Assert.Equal(63, result.Colors["red"].Tracks["attractiveness"].Value);
        Assert.Equal("High", result.Colors["red"].Tracks["attractiveness"].Confidence);
        Assert.Equal("Uncertain", result.Colors["red"].Tracks["conservation"].Confidence);
    }

    [Fact(DisplayName = "Picker cancellation does not analyze or create aproposal")]
    public async Task PickerCancellationDoesNotAnalyzeOrCreateAProposalAsync() {
        Engine engine = new();
        ArkNovaPhotoReviewFlow flow = new(new Input { Cancel = true }, new(engine));
        Assert.Null(await flow.AnalyzeAsync(ArkNovaPhotoSource.Library, Token));
        Assert.Equal(0, engine.Calls);
    }

    [Fact(DisplayName = "Failed registration does not expose synthetic scores")]
    public async Task FailedRegistrationDoesNotExposeSyntheticScoresAsync() {
        Engine engine = new() { Registered = false };
        ArkNovaPhotoRecognitionResult result = await new ArkNovaPhotoRecognition(engine).AnalyzeAsync(new byte[] { 1 }, Token);
        Assert.False(result.Registration.Success);
        Assert.Empty(result.Colors);
    }

    [Fact(DisplayName = "Photo proposals stay local until confirmation")]
    public async Task PhotoProposalsStayLocalUntilConfirmationAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        var gameSession = await database.AddSessionAsync(scoring: true);
        await using (var context = database.CreateDbContext()) {
            ArkNovaGameSessionPlayer arkNovaSessionPlayer = new(gameSession.Id, database.First.Id, 1);
            (await context.GameSessionPlayers.AsTracking().SingleAsync(sessionPlayer => sessionPlayer.GameSessionId == gameSession.Id && sessionPlayer.PlayerId == database.First.Id, Token)).CaptureColor(PlayerColor.Red);
            arkNovaSessionPlayer.SetScoreValues(70, 20, 8);
            context.Add(arkNovaSessionPlayer);
            await context.SaveChangesAsync(Token);
        }
        ArkNovaPhotoRecognitionResult result = await new ArkNovaPhotoRecognition(new Engine()).AnalyzeAsync(new byte[] { 1 }, Token);
        ArkNovaPhotoReviewPlayer review = new(database.First.Id, "Anna", 70, 20, 8, true, result.Colors["red"]);
        Assert.Equal("63", review.AttractivenessText);
        review.AttractivenessText = "67";
        // The detached proposal changes synchronously and has no queued save to await.
        await using (var context = database.CreateDbContext())
            Assert.Equal(70, (await context.ArkNovaGameSessionPlayers.SingleAsync(Token)).Attractiveness);
        Assert.True(review.TryRead(out ArkNovaConfirmedPhotoScore? confirmed));
        ArkNovaScoringUseCase useCase = new(database, TimeProvider.System);
        await useCase.SaveConfirmedPhotoScoresAsync(gameSession.Id, [confirmed!], Token);
        await using (var context = database.CreateDbContext())
            Assert.Equal(67, (await context.ArkNovaGameSessionPlayers.SingleAsync(Token)).Attractiveness);
    }

    [Fact(DisplayName = "Invalid confirmed player rolls back the whole batch")]
    public async Task InvalidConfirmedPlayerRollsBackTheWholeBatchAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        var gameSession = await database.AddSessionAsync(scoring: true);
        await using (var context = database.CreateDbContext()) {
            ArkNovaGameSessionPlayer firstArkNovaSessionPlayer = new(gameSession.Id, database.First.Id, 1);
            (await context.GameSessionPlayers.AsTracking().SingleAsync(sessionPlayer => sessionPlayer.GameSessionId == gameSession.Id && sessionPlayer.PlayerId == database.First.Id, Token)).CaptureColor(PlayerColor.Red);
            ArkNovaGameSessionPlayer secondArkNovaSessionPlayer = new(gameSession.Id, database.Second.Id, 2);
            (await context.GameSessionPlayers.AsTracking().SingleAsync(sessionPlayer => sessionPlayer.GameSessionId == gameSession.Id && sessionPlayer.PlayerId == database.Second.Id, Token)).CaptureColor(PlayerColor.Blue);
            firstArkNovaSessionPlayer.SetScoreValues(70, 20, 8);
            secondArkNovaSessionPlayer.SetScoreValues(60, 19, 7);
            context.AddRange(firstArkNovaSessionPlayer, secondArkNovaSessionPlayer);
            await context.SaveChangesAsync(Token);
        }
        ArkNovaScoringUseCase useCase = new(database, TimeProvider.System);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => useCase.SaveConfirmedPhotoScoresAsync(gameSession.Id,
            [new(database.First.Id, 99, 20, 8), new(database.Second.Id, 60, 99, 7)], Token));
        await using var check = database.CreateDbContext();
        Assert.Equal(70, (await check.ArkNovaGameSessionPlayers.SingleAsync(arkNovaSessionPlayer => arkNovaSessionPlayer.PlayerId == database.First.Id, Token)).Attractiveness);
    }

    [Theory(DisplayName = "Unknown confidence appears uncertain")]
    [InlineData("High", "High", "✓ Sicher")]
    [InlineData("Medium", "Medium", "! Prüfen")]
    [InlineData("unexpected", "Uncertain", "? Unsicher")]
    public void UnknownConfidenceAppearsUncertain(string input, string expected, string status) {
        FieldPrediction prediction = new(63, input, input, null, null, .9, .3, .4, .5, 1, 1, .4, [], 64, .1, 0, 0);
        ArkNovaPhotoReviewPlayer review = new(Guid.NewGuid(), "Anna", null, null, null, true, new(new() { ["attractiveness"] = prediction }));
        Assert.Equal(expected, review.AttractivenessConfidence);
        Assert.Equal(status, review.AttractivenessStatus);
        review.AttractivenessText = "114";
        Assert.False(review.TryRead(out _));
    }

    private sealed class Input : IArkNovaPhotoInput {
        public bool Cancel { get; init; }
        public ArkNovaPhotoSource Source { get; private set; }

        public Task<byte[]?> ReadAsync(ArkNovaPhotoSource source, CancellationToken cancellationToken = default) {
            Source = source;
            return Task.FromResult(Cancel ? null : new byte[] { 1, 2, 3 });
        }
    }

    private sealed class Engine : IArkNovaVisionEngine {
        public int Calls { get; private set; }

        public bool Registered { get; init; } = true;
        public Task<ArkNovaVisionEvidence> AnalyzeAsync(ReadOnlyMemory<byte> image, CancellationToken cancellationToken = default) {
            Calls++;
            List<RankingObservation> fields = [];
            foreach ((string track, int value) in new[] { ("attractiveness", 63), ("conservation", 21), ("reputation", 11) }) {
                fields.Add(new("red", track, value, .4, .5, .5, .5, .5, 1, 1, .4, .5, .5));
                fields.Add(new("red", track, value+1, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0));
            }
            return Task.FromResult(new ArkNovaVisionEvidence(new(Registered, 100, 80, 1, 1, 1, []), fields));
        }
    }
}
