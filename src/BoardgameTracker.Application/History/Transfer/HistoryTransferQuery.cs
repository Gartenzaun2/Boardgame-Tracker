using System.Text.Json;

namespace BoardgameTracker.Application.History.Transfer;

/// <summary>Validates exports and builds import previews against the snapshot chosen for this import.</summary>
public sealed class HistoryTransferQuery {
    private readonly HistoryTransferPersistence _persistence;
    private readonly BgtFormat _format;

    public HistoryTransferQuery(HistoryTransferPersistence persistence, BgtFormat format) {
        _persistence = persistence;
        _format = format;
    }

    public async Task<BgtFile> ExportAsync(IReadOnlyCollection<Guid> gameSessionIds, string appVersion, CancellationToken cancellationToken = default) {
        BgtFile file = await _persistence.ExportAsync(gameSessionIds, appVersion, cancellationToken);
        _format.Validate(file);
        return file;
    }

    public async Task<BgtExportContent> CreateExportContentAsync(IReadOnlyCollection<Guid> gameSessionIds, string appVersion, CancellationToken cancellationToken = default) {
        BgtFile file = await ExportAsync(gameSessionIds, appVersion, cancellationToken);
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(file, BgtFormat.JsonOptions);
        if (bytes.Length > BgtFormat.MaximumBytes)
            throw new InvalidDataException("SizeLimit");
        return new($"boardgame-tracker-{Guid.CreateVersion7()}.bgt", bytes);
    }

    public async Task<ImportPlan> AnalyzeAsync(Stream stream, CancellationToken cancellationToken = default) {
        BgtFile file = await _format.ReadAsync(stream, cancellationToken);
        return _persistence.Analyze(file, await _persistence.ReadSnapshotAsync(cancellationToken));
    }

    public ImportPlan Resolve(ImportPlan plan, IReadOnlyList<GroupResolution>? resolutions = null, IReadOnlyList<GameResolution>? games = null)
        => _persistence.Analyze(plan.Source, plan.Snapshot, resolutions ?? plan.Resolutions, games ?? plan.GameResolutions);

    public Task<TransferPreview> PreviewAsync(ImportPlan plan, CancellationToken cancellationToken = default)
        => _persistence.PreviewAsync(plan, cancellationToken);
}

public sealed record TransferReferenceCount(int Existing, int New, string? Category = null);

public sealed record TransferPreview(int GamesExisting, IReadOnlyList<TransferReferenceCount> References) {
    public int ReferencesExisting => References.Sum(item => item.Existing);
    public int ReferencesNew => References.Sum(item => item.New);
}
