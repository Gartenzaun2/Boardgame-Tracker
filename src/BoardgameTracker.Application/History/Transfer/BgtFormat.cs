using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BoardgameTracker.Core.Names;
using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Application.History.Transfer;

public sealed record BgtFile(int FormatVersion, string AppVersion, DateTimeOffset ExportedAtUtc,
    BgtGame[] Games, BgtPlayer[] Players, BgtGroup[] Groups, BgtGameSession[] GameSessions);
public sealed record BgtGame(Guid Id, string Key,
    [property: JsonNumberHandling(JsonNumberHandling.Strict)] int SchemaVersion, JsonElement Data);
public sealed record BgtPlayer(Guid Id, string Name, bool IsGuest, bool IsArchived, DateTimeOffset CreatedAt);
// IsTemporary is retained in the group envelope; imports ignore it.
public sealed record BgtGroup(Guid Id, string Name, bool IsTemporary, bool IsArchived, BgtGroupPlayer[] GroupPlayers);
public sealed record BgtGroupPlayer(Guid PlayerId, int DefaultOrder);
public sealed record BgtGameSession(Guid Id, Guid GameId, Guid GroupId, DateTimeOffset StartedAt,
    DateTimeOffset EndedAt, DateTimeOffset ModifiedAt, BgtGameSessionPlayer[] Players, JsonElement Data,
    long PausedDurationTicks = 0, long? AdministrationDurationTicks = null);
public sealed record BgtGameSessionPlayer(Guid PlayerId, int? Order, int? Placement);

/// <summary>
/// Validates a module's game and session payloads before import planning. The shared reader
/// checks the file envelope and delegates version support and conversion of game-specific JSON
/// to the matching schema without opening a database.
/// </summary>
public interface IGameTransferSchema {
    string GameKey { get; }
    bool CanHandle(string gameKey)
        => gameKey == GameKey;
    int SchemaVersion { get; }
    bool SupportsVersion(int version)
        => version == SchemaVersion;
    JsonElement NormalizeGameSessionData(int version, JsonElement data)
        => data;
    void Validate(BgtGame game, IReadOnlyList<BgtGameSession> gameSessions);
}

/// <summary>Reads bounded history files and checks shared identities, references and module payloads for both import and export.</summary>
public sealed class BgtFormat(IEnumerable<IGameTransferSchema> schemas) {
    public const int CurrentVersion = 3;
    public const int MaximumBytes = 16 * 1024 * 1024;
    public const int MaximumItems = 10000;
    public const int MaximumStringLength = 1000;
    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web) {
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        MaxDepth = 32,
        WriteIndented = true
    };

    /// <summary>Validates the original file versions before returning data in the current format.</summary>
    /// <remarks>
    /// Inspect raw JSON first because binding to records can hide duplicate properties and the
    /// difference between a missing field and an explicit null. Version 3 requires the administration
    /// duration field even when unknown. Older envelopes always yield an unknown duration.
    /// Module payloads are normalized using their original schema versions before those versions are replaced.
    /// </remarks>
    public async Task<BgtFile> ReadAsync(Stream stream, CancellationToken cancellationToken = default) {
        using MemoryStream buffer = new();
        byte[] chunk = new byte[8192];
        int count;
        while ((count = await stream.ReadAsync(chunk, cancellationToken)) != 0) {
            if (buffer.Length + count > MaximumBytes)
                throw new InvalidDataException("SizeLimit");
            await buffer.WriteAsync(chunk.AsMemory(0, count), cancellationToken);
        }
        string json = new UTF8Encoding(false, true).GetString(buffer.ToArray());
        using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("InvalidFile");
        try {
            CheckProperties(root);
        } catch (InvalidOperationException exception) {
            // The kind-checked traversal can still fail while decoding malformed JSON strings.
            throw new InvalidDataException("InvalidJsonText", exception);
        }
        if (!root.TryGetProperty("formatVersion", out JsonElement version) || version.ValueKind != JsonValueKind.Number
            || !version.TryGetInt32(out int value) || value <= 0)
            throw new InvalidDataException("InvalidFormatVersion");
        if (value is not (1 or 2 or CurrentVersion))
            throw new InvalidDataException("UpdateRequired");
        BgtFile file = JsonSerializer.Deserialize<BgtFile>(json, JsonOptions) ?? throw new InvalidDataException("InvalidFile");
        if (value == CurrentVersion && root.GetProperty("gameSessions").EnumerateArray()
            .Any(session => session.ValueKind == JsonValueKind.Object && !session.TryGetProperty("administrationDurationTicks", out _)))
            throw new InvalidDataException("MissingAdministrationDuration");
        Validate(file);
        Dictionary<Guid, BgtGame> games = file.Games.ToDictionary(game => game.Id);
        IGameTransferSchema Resolve(string key)
            => schemas.Single(schema => schema.CanHandle(key));
        return file with {
            FormatVersion = CurrentVersion,
            GameSessions = file.GameSessions.Select(session => session with {
                AdministrationDurationTicks = value < 3 ? null : session.AdministrationDurationTicks,
                Data = Resolve(games[session.GameId].Key).NormalizeGameSessionData(
                    games[session.GameId].SchemaVersion, session.Data)
            }).ToArray(),
            Games = file.Games.Select(game => game with { SchemaVersion = Resolve(game.Key).SchemaVersion }).ToArray()
        };
    }

    private static void CheckProperties(JsonElement element) {
        if (element.ValueKind == JsonValueKind.Object) {
            HashSet<string> names = new(StringComparer.Ordinal);
            foreach (JsonProperty property in element.EnumerateObject()) {
                if (!names.Add(property.Name))
                    throw new InvalidDataException("DuplicateProperty");
                CheckProperties(property.Value);
            }
        } else if (element.ValueKind == JsonValueKind.Array) {
            if (element.GetArrayLength() > MaximumItems)
                throw new InvalidDataException("CollectionLimit");
            foreach (JsonElement child in element.EnumerateArray())
                CheckProperties(child);
        } else if (element.ValueKind == JsonValueKind.String && element.GetString()!.Length > MaximumStringLength)
            throw new InvalidDataException("StringLimit");
    }

    public void Validate(BgtFile file) {
        if (file.FormatVersion <= 0)
            throw new InvalidDataException("InvalidFormatVersion");
        if (file.FormatVersion is not (1 or 2 or CurrentVersion))
            throw new InvalidDataException("UpdateRequired");
        if (file.AppVersion is null || file.AppVersion.Length > 100)
            throw new InvalidDataException("InvalidMetadata");
        CheckCollection(file.Games);
        CheckCollection(file.Players);
        CheckCollection(file.Groups);
        CheckCollection(file.GameSessions);
        // Exported DTOs must satisfy the same general limits as incoming JSON.
        CheckProperties(JsonSerializer.SerializeToElement(file, JsonOptions));
        CheckIds(file.Games.Select(game => game.Id));
        CheckIds(file.Players.Select(player => player.Id));
        CheckIds(file.Groups.Select(group => group.Id));
        CheckIds(file.GameSessions.Select(gameSession => gameSession.Id));
        CheckNames(file.Players.Select(player => player.Name));
        CheckNames(file.Groups.Select(group => group.Name));
        if (file.Games.Select(game => game.Key).Distinct(StringComparer.Ordinal).Count() != file.Games.Length)
            throw new InvalidDataException("DuplicateGame");
        Dictionary<Guid, BgtPlayer> players = file.Players.ToDictionary(player => player.Id);
        Dictionary<Guid, BgtGroup> groups = file.Groups.ToDictionary(group => group.Id);
        Dictionary<Guid, BgtGame> games = file.Games.ToDictionary(game => game.Id);
        foreach (BgtGroup group in file.Groups) {
            CheckCollection(group.GroupPlayers);
            CheckOrder(group.GroupPlayers.Select(player => player.DefaultOrder));
            CheckIds(group.GroupPlayers.Select(player => player.PlayerId));
            if (group.GroupPlayers.Any(player => !players.ContainsKey(player.PlayerId)))
                throw new InvalidDataException("MissingPlayer");
        }
        foreach (BgtGameSession gameSession in file.GameSessions) {
            CheckCollection(gameSession.Players);
            if (!games.ContainsKey(gameSession.GameId) || !groups.TryGetValue(gameSession.GroupId, out BgtGroup? group))
                throw new InvalidDataException("MissingDependency");
            try {
                GameSession.ValidateStartingOrder(gameSession.Players.Select(player => player.Order).ToArray());
            } catch (ArgumentException exception) {
                throw new InvalidDataException("InvalidOrder", exception);
            }
            CheckIds(gameSession.Players.Select(player => player.PlayerId));
            if (!gameSession.Players.Select(player => player.PlayerId).ToHashSet().SetEquals(group.GroupPlayers.Select(player => player.PlayerId))
                || gameSession.Players.Any(player => player.Placement < 1 || player.Placement > gameSession.Players.Length)
                || gameSession.EndedAt < gameSession.StartedAt || gameSession.ModifiedAt < gameSession.EndedAt
                || gameSession.PausedDurationTicks < 0
                || gameSession.PausedDurationTicks > (gameSession.EndedAt - gameSession.StartedAt).Ticks
                || gameSession.AdministrationDurationTicks < 0
                || gameSession.AdministrationDurationTicks > (gameSession.EndedAt - gameSession.StartedAt).Ticks - gameSession.PausedDurationTicks)
                throw new InvalidDataException("InvalidGameSession");
        }
        foreach (BgtGame game in file.Games) {
            if (game.SchemaVersion <= 0)
                throw new InvalidDataException("InvalidSchemaVersion");
            IGameTransferSchema schema = schemas.SingleOrDefault(schema => schema.CanHandle(game.Key))
                ?? throw new InvalidDataException("UpdateRequired");
            if (!schema.SupportsVersion(game.SchemaVersion))
                throw new InvalidDataException("UpdateRequired");
            schema.Validate(game, file.GameSessions.Where(gameSession => gameSession.GameId == game.Id).ToArray());
        }
    }

    internal static void CheckCollection<T>(T[]? items) where T : class {
        // Nullable annotations on the array do not constrain its elements during deserialization.
        if (items is null || items.Any(item => item is null))
            throw new InvalidDataException("InvalidCollection");
    }

    public static void CheckIds(IEnumerable<Guid> values) {
        Guid[] ids = values.ToArray();
        if (ids.Length > MaximumItems || ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length)
            throw new InvalidDataException("InvalidIds");
    }

    public static void CheckOrder(IEnumerable<int> values) {
        int[] order = values.Order().ToArray();
        if (order.Length == 0 || !order.SequenceEqual(Enumerable.Range(1, order.Length)))
            throw new InvalidDataException("InvalidOrder");
    }

    private static void CheckNames(IEnumerable<string> values) {
        string[] names = values.Select(EntityName.Normalize).ToArray();
        if (names.Distinct(EntityName.Comparer).Count() != names.Length)
            throw new InvalidDataException("DuplicateName");
    }
}
