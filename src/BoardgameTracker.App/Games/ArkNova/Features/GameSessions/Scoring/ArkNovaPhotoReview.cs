using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring.PhotoRecognition;
using BoardgameTracker.App.Games.ArkNova.PhotoRecognition;
using BoardgameTracker.App.Resources.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using BoardgameTracker.Application.Games.ArkNova.PhotoDataset;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;

/// <summary>Both user acquisition routes invoke exactly the same analyzer. Cancellation produces no proposal.</summary>
public sealed class ArkNovaPhotoReviewFlow(IArkNovaPhotoInput input, ArkNovaPhotoRecognition recognition, ArkNovaPhotoDataset? dataset = null) {
    private Guid? _sampleId;

    public async Task<ArkNovaPhotoRecognitionResult?> AnalyzeAsync(ArkNovaPhotoSource source, CancellationToken cancellationToken = default,
        Guid? gameSessionId = null) {
        _sampleId = null;
        byte[]? image = await input.ReadAsync(source, cancellationToken);
        if (image is null)
            return null;
        ArkNovaPhotoRecognitionResult result = await recognition.AnalyzeAsync(image, cancellationToken);
        if (dataset is not null && gameSessionId is Guid id)
            _sampleId = await dataset.CaptureAsync(id, source.ToString().ToLowerInvariant(), image, result, cancellationToken);
        return result;
    }

    public async Task SetReviewStatusAsync(string status) {
        Guid? sampleId = _sampleId;
        // Closing a later source picker must not relabel a previously closed review.
        _sampleId = null;
        if (dataset is not null)
            await dataset.SetReviewStatusAsync(sampleId, status);
    }
}

/// <summary>Isolated editable proposal. It has no autosave, database, or live manual-scoring bindings.</summary>
public partial class ArkNovaPhotoReviewPlayer : ObservableObject {
    public Guid PlayerId { get; }
    public string Name { get; }
    public bool ShowReputation { get; }
    private readonly int? _previousReputation;
    [ObservableProperty]
    public partial string AttractivenessText { get; set; }
    [ObservableProperty]
    public partial string ConservationText { get; set; }
    [ObservableProperty]
    public partial string ReputationText { get; set; }

    public string AttractivenessConfidence { get; }
    public string ConservationConfidence { get; }
    public string ReputationConfidence { get; }
    public string AttractivenessStatus => Status(AttractivenessConfidence);
    public string ConservationStatus => Status(ConservationConfidence);
    public string ReputationStatus => Status(ReputationConfidence);

    public ArkNovaPhotoReviewPlayer(Guid playerId, string name, int? attractiveness, int? conservation, int? reputation,
        bool showReputation, ColorScores? proposal) {
        PlayerId = playerId;
        Name = name;
        ShowReputation = showReputation;
        _previousReputation = reputation;
        FieldPrediction? attractivenessValue = proposal?.Tracks.GetValueOrDefault("attractiveness");
        FieldPrediction? conservationValue = proposal?.Tracks.GetValueOrDefault("conservation");
        FieldPrediction? reputationValue = proposal?.Tracks.GetValueOrDefault("reputation");
        AttractivenessText = (attractivenessValue?.Value ?? attractiveness)?.ToString() ?? string.Empty;
        ConservationText = (conservationValue?.Value ?? conservation)?.ToString() ?? string.Empty;
        ReputationText = (reputationValue?.Value ?? reputation)?.ToString() ?? string.Empty;
        AttractivenessConfidence = Confidence(attractivenessValue);
        ConservationConfidence = Confidence(conservationValue);
        ReputationConfidence = Confidence(reputationValue);
    }

    /// <returns>True when all supplied values are valid, preserving previous reputation when hidden; false for malformed or out-of-range values.</returns>
    public bool TryRead(out ArkNovaConfirmedPhotoScore? score) {
        score = null;
        if (!Read(AttractivenessText, 0, 113, out int? attractivenessValue) || !Read(ConservationText, 0, 41, out int? conservationValue)
            || !Read(ReputationText, 1, 15, out int? reputationValue))
            return false;
        score = new(PlayerId, attractivenessValue, conservationValue, ShowReputation ? reputationValue : _previousReputation);
        return true;
    }

    private static bool Read(string text, int min, int max, out int? result) {
        result = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;
        if (!int.TryParse(text, out int value) || value < min || value > max)
            return false;
        result = value;
        return true;
    }

    private static string Confidence(FieldPrediction? value)
        => value?.Value is not null && value.Confidence is "High" or "Medium"
        ? value.Confidence : "Uncertain";
    private static string Status(string confidence)
        => confidence switch {
        "High" => AppResources.PhotoConfidenceHigh,
        "Medium" => AppResources.PhotoConfidenceMedium,
        _ => AppResources.PhotoConfidenceUncertain
    };
}
