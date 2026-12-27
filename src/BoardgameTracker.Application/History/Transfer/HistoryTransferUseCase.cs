namespace BoardgameTracker.Application.History.Transfer;

/// <summary>Checks the resolved import plan before persistence revalidates its snapshot and commits the import atomically.</summary>
public sealed class HistoryTransferUseCase {
    private readonly HistoryTransferPersistence _persistence;
    private readonly BgtFormat _format;

    public HistoryTransferUseCase(HistoryTransferPersistence persistence, BgtFormat format) {
        _persistence = persistence;
        _format = format;
    }

    public Task CommitAsync(ImportPlan plan, CancellationToken cancellationToken = default) {
        _format.Validate(plan.Source);
        if (!plan.CanCommit)
            throw new InvalidOperationException("UnresolvedImport");
        return _persistence.CommitAsync(plan, cancellationToken);
    }
}
