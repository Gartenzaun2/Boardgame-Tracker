using System.Text.Json;
using System.Text.Json.Serialization;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Application.Games.ManualGames.History.Transfer;

public sealed record ManualTransferGame(string Name, string BadgeText, int MinPlayers, int MaxPlayers,
    string ResultMode, string PointsMode, bool AllowNegativePoints, bool AllowTies,
    string PointsResultMode, bool CapturePlayerOrder, bool CapturePlayerColors) {
    [JsonIgnore]
    public ManualGameOptions Options => new(ManualTransferSchema.Parse<ManualResultMode>(ResultMode),
        ManualTransferSchema.Parse<ManualPointsMode>(PointsMode), AllowNegativePoints, AllowTies,
        ManualTransferSchema.Parse<ManualPointsResultMode>(PointsResultMode), CapturePlayerOrder, CapturePlayerColors);
}

public sealed record ManualTransferSession(string ResultMode, string PointsMode, bool? CooperativeWon, int? SharedPoints, ManualTransferPlayer[] Players);
public sealed record ManualTransferPlayer(Guid PlayerId, int? Points, PlayerColor? Color);

/// <summary>Validates the game configuration separately from historical sessions that may have used different scoring rules.</summary>
public sealed class ManualTransferSchema : IGameTransferSchema {
    public const string ModuleKey = "manual";
    public string GameKey => ModuleKey;
    public bool CanHandle(string key)
        => ManualGame.MatchesKey(key);

    public int SchemaVersion => 1;
    public static T Read<T>(JsonElement data)
        => data.Deserialize<T>(BgtFormat.JsonOptions) ?? throw new InvalidDataException("InvalidManualData");

    public static string Wire<T>(T value) where T : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
    public static T Parse<T>(string value) where T : struct, Enum {
        foreach (T mode in Enum.GetValues<T>())
            if (Wire(mode) == value)
                return mode;
        throw new InvalidDataException("InvalidManualMode");
    }

    /// <summary>Reconstructs historical rules from the modes and results carried by one exported session.</summary>
    /// <remarks>
    /// The session payload omits some original options. Allow negative points or shared ranks
    /// when the recorded values require them and keep placement decisions manual so today's
    /// game configuration cannot recalculate historical ranks.
    /// </remarks>
    public static ScoringRulesSnapshot ImportedSnapshot(ManualTransferSession data, IReadOnlyList<BgtGameSessionPlayer> players) {
        ManualResultMode result = Parse<ManualResultMode>(data.ResultMode);
        ManualPointsMode points = Parse<ManualPointsMode>(data.PointsMode);
        bool ties = players.Where(player => player.Placement.HasValue).GroupBy(player => player.Placement).Any(group => group.Count() > 1);
        ScoringRulesSnapshot snapshot = new(result, points, data.SharedPoints < 0 || data.Players.Any(player => player.Points < 0),
            result is ManualResultMode.Winner or ManualResultMode.Placements && ties, ManualPointsResultMode.Manual);
        snapshot.Validate();
        return snapshot;
    }

    public void Validate(BgtGame game, IReadOnlyList<BgtGameSession> sessions) {
        ManualTransferGame data = Read<ManualTransferGame>(game.Data);
        Game metadata = new(game.Key, data.Name, data.BadgeText, data.MinPlayers, data.MaxPlayers);
        ManualGame options = new(metadata, data.Options);
        if (data.Options.Normalize() != data.Options)
            throw new InvalidDataException("InvalidManualConfiguration");
        foreach (BgtGameSession gameSession in sessions) {
            ManualTransferSession result = Read<ManualTransferSession>(gameSession.Data);
            BgtFormat.CheckCollection(result.Players);
            BgtFormat.CheckIds(result.Players.Select(player => player.PlayerId));
            if (result.Players.Length is < 1 or > 12 || !result.Players.Select(player => player.PlayerId).ToHashSet().SetEquals(gameSession.Players.Select(player => player.PlayerId)))
                throw new InvalidDataException("InvalidManualParticipants");
            PlayerColor?[] colors = result.Players.Select(player => player.Color).ToArray();
            if (colors.Any(color => color.HasValue) && (colors.Any(color => color == null)
                || colors.Distinct().Count() != colors.Length || colors.Any(color => !Enum.IsDefined(color!.Value))))
                throw new InvalidDataException("InvalidManualColors");
            ScoringRulesSnapshot snapshot = ImportedSnapshot(result, gameSession.Players);
            ManualScoreInput[] values = result.Players.Select(player => new ManualScoreInput(player.PlayerId, player.Points,
                gameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == player.PlayerId).Placement)).ToArray();
            ManualHistoricalResult.FromValues(values, snapshot, result.CooperativeWon, result.SharedPoints);
        }
    }
}
