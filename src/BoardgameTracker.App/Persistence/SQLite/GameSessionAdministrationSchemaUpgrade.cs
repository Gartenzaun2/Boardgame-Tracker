using static BoardgameTracker.App.Persistence.SQLite.SchemaVerification;
using System.Data;
using BoardgameTracker.Application.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Persistence.SQLite;

/// <summary>Adds administration duration to the supported local schema without rewriting the existing rows.</summary>
public sealed class GameSessionAdministrationSchemaUpgrade : IDatabaseInitializationStep {
    private readonly ILogger<GameSessionAdministrationSchemaUpgrade> _logger;

    public GameSessionAdministrationSchemaUpgrade(ILogger<GameSessionAdministrationSchemaUpgrade> logger) {
        _logger = logger;
    }

    private const string AdministrationColumn = """
        "AdministrationDuration" INTEGER NULL
        """;

    public async Task ExecuteAsync(BoardgameTrackerDbContext dbContext, CancellationToken cancellationToken = default) {
        bool openedHere = dbContext.Database.GetDbConnection().State != ConnectionState.Open;
        if (openedHere)
            await dbContext.Database.OpenConnectionAsync(cancellationToken);
        try {
            if (dbContext.Database.GetDbConnection() is not SqliteConnection connection)
                throw Refused("The upgrade requires SQLite.");

            string script = dbContext.Database.GenerateCreateScript();
            string current = Shape(GetTableDdl(script, "GameSessions"));
            string legacy = Shape(GetTableDdl(script, "GameSessions")
                .Replace(AdministrationColumn + ",", "", StringComparison.Ordinal));

            string schema = Shape(await ReadTableDdlAsync(connection, null, "GameSessions", cancellationToken));
            if (schema == current)
                return;
            if (schema != legacy)
                throw Refused("The GameSessions table has an unsupported schema.");

            // The first check avoids locking an up-to-date database. Read again under the writer lock
            // because another initializer could have upgraded the table since that check.
            using SqliteTransaction transaction = connection.BeginTransaction(deferred: false);
            schema = Shape(await ReadTableDdlAsync(connection, transaction, "GameSessions", cancellationToken));
            if (schema == current)
                return;
            if (schema != legacy)
                throw Refused("The GameSessions schema changed while acquiring the write lock.");
            foreach (string table in new[] { "ManualGames", "ManualGameSessions", "ManualGameSessionPlayers" }) {
                string ddl = await ReadTableDdlAsync(connection, transaction, table, cancellationToken);
                if (Shape(ddl) != Shape(GetTableDdl(script, table)))
                    throw Refused("The database must already use the current ManualGames schema.");
            }

            await CheckIntegrityAsync(connection, transaction, cancellationToken);
            // Verify the backup against the complete original. For the before/after comparison, omit
            // the changing table definition and compare only its original columns. Check the new DDL separately.
            string preserved = await FingerprintAsync(connection, transaction, true, cancellationToken);
            string completeBefore = await FingerprintAsync(connection, transaction, false, cancellationToken);
            string backupPath = await BackupAsync(connection, completeBefore, "administration-0.27.0.0", cancellationToken);

            await SchemaVerification.ExecuteAsync(connection, transaction, "ALTER TABLE GameSessions ADD COLUMN " + AdministrationColumn, cancellationToken);

            if (Shape(await ReadTableDdlAsync(connection, transaction, "GameSessions", cancellationToken)) != current)
                throw Refused("The upgraded table does not match the EF model.");
            await CheckIntegrityAsync(connection, transaction, cancellationToken);
            if (preserved != await FingerprintAsync(connection, transaction, true, cancellationToken))
                throw Refused("An existing row or database object changed; the transaction will roll back.");

            await transaction.CommitAsync(cancellationToken);
            _logger.LogInformation("Added GameSession administration duration. Verified backup: {BackupFile}", Path.GetFileName(backupPath));
        } finally {
            if (openedHere)
                await dbContext.Database.CloseConnectionAsync();
        }
    }
}
