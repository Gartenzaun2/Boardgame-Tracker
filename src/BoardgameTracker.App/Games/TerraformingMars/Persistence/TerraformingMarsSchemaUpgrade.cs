using System.Data;
using System.Text.RegularExpressions;
using BoardgameTracker.Application.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using BoardgameTracker.App.Persistence.SQLite;
using static BoardgameTracker.App.Persistence.SQLite.SchemaVerification;

namespace BoardgameTracker.App.Games.TerraformingMars.Persistence;

/// <summary>Adds only the module tables and indexes to the supported post-administration schema.</summary>
public sealed class TerraformingMarsSchemaUpgrade : IDatabaseInitializationStep {
    private readonly ILogger<TerraformingMarsSchemaUpgrade> _logger;

    public TerraformingMarsSchemaUpgrade(ILogger<TerraformingMarsSchemaUpgrade> logger) {
        _logger = logger;
    }

    /// <summary>Verifies existing module objects or adds the complete module to a recognized database.</summary>
    /// <remarks>
    /// Any existing module table triggers validation instead of a partial repair. For a new installation
    /// of the module, hold the SQLite writer lock through the backup and schema changes. Exclude only
    /// the new tables from the final comparison with the original database. Failure before commit
    /// rolls back the additions when the transaction is disposed.
    /// </remarks>
    public async Task ExecuteAsync(BoardgameTrackerDbContext dbContext, CancellationToken cancellationToken = default) {
        bool openedHere = dbContext.Database.GetDbConnection().State != ConnectionState.Open;
        if (openedHere)
            await dbContext.Database.OpenConnectionAsync(cancellationToken);
        try {
            SqliteConnection connection = (SqliteConnection)dbContext.Database.GetDbConnection();
            string script = dbContext.Database.GenerateCreateScript();
            string[] statements = script.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            HashSet<string> tables = statements.Where(statement => statement.StartsWith("CREATE TABLE \"TerraformingMars", StringComparison.Ordinal))
                .Select(statement => statement.Split('"')[1]).ToHashSet();
            if (tables.Count != 4)
                throw Refused("Unexpected module model.");

            using SqliteTransaction transaction = connection.BeginTransaction(deferred: false);
            var objects = await ReadObjectsAsync(connection, transaction, cancellationToken);
            string[] additions = statements.Where(statement => tables.Any(table =>
                statement.StartsWith($"CREATE TABLE \"{table}\"", StringComparison.Ordinal)
                || statement.Contains($" ON \"{table}\"", StringComparison.Ordinal))).ToArray();
            if (objects.Any(item => tables.Contains(item.Table))) {
                ValidateModule(additions, objects);
                return;
            }

            foreach (string statement in statements.Where(statement => statement.StartsWith("CREATE TABLE ", StringComparison.Ordinal))) {
                string table = statement.Split('"')[1];
                if (!tables.Contains(table) && Shape(statement) != Shape(await ReadTableDdlAsync(connection, transaction, table, cancellationToken)))
                    throw Refused("Unsupported source table: " + table);
            }

            await CheckIntegrityAsync(connection, transaction, cancellationToken);
            string before = await FingerprintAsync(connection, transaction, false, cancellationToken);
            string path = await BackupAsync(connection, before, "terraforming-mars-0.28.0.0", cancellationToken);
            foreach (string statement in additions)
                await SchemaVerification.ExecuteAsync(connection, transaction, statement, cancellationToken);

            ValidateModule(additions, await ReadObjectsAsync(connection, transaction, cancellationToken));
            await CheckIntegrityAsync(connection, transaction, cancellationToken);
            if (before != await FingerprintAsync(connection, transaction, false, cancellationToken, tables))
                throw Refused("Existing database objects or rows changed.");
            await transaction.CommitAsync(cancellationToken);
            _logger.LogInformation("Added Terraforming Mars tables. Verified backup: {BackupFile}", Path.GetFileName(path));
        } finally {
            if (openedHere)
                await dbContext.Database.CloseConnectionAsync();
        }
    }

    private static void ValidateModule(string[] statements, List<(string Type, string Name, string Table, string? Sql)> objects) {
        foreach (string statement in statements) {
            string name = statement.Split('"')[1];
            string? actual = objects.SingleOrDefault(item => item.Name == name).Sql;
            if (actual == null || Regex.Replace(actual, @"\s+", " ") != Regex.Replace(statement, @"\s+", " "))
                throw Refused("Missing or unsupported module object: " + name);
        }
    }
}
