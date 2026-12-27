using System.Text.Json;
using System.Text.Json.Serialization;
using BoardgameTracker.App.Theming;

namespace BoardgameTracker.App.LiveGames;

// Swift treats Reference as opaque text. Only the presentation clock uses Unix milliseconds.
internal sealed record LiveGamePayload(string Session, string Display, string Reference, string Game,
    string Group, string Badge, long? Start, string? Frozen, Dictionary<string, string> Colors,
    string? Status, string? Detail, string? ActionTitle, long? AvailableAt) {
    public static string Encode(LiveGameDisplay display) {
        var palette = ThemePalette.Get(display.Theme);
        string[] tokens = ["Surface", "TextPrimary", "TextSecondary", "Primary", "PrimaryForeground",
            "GameContextText", "GameContextBorder", "MarsStatus"];
        LiveGameItem? progress = display.Items.FirstOrDefault(item => item.Visible && item.Revision.HasValue);
        LiveGamePayload payload = new(display.Reference.SessionId.ToString(), display.Reference.DisplayId.ToString(),
            JsonSerializer.Serialize(display.Reference, LiveJson.Default.LiveGameReference),
            display.GameName, display.GroupName, display.BadgeText, display.NetStart?.ToUnixTimeMilliseconds(),
            display.FrozenDuration is { } duration
                ? FormatFrozenTime(duration)
                : null,
            tokens.ToDictionary(key => key, key => palette[key]), progress?.Text, progress?.Detail, progress?.ActionTitle,
            progress?.AvailableAt?.ToUnixTimeMilliseconds());
        return JsonSerializer.Serialize(payload, LiveJson.Default.LiveGamePayload);
    }

    private static string FormatFrozenTime(TimeSpan duration) {
        long hours = duration.Ticks / TimeSpan.TicksPerHour;
        return hours > 0
            ? FormattableString.Invariant($"{hours}:{duration.Minutes:00}:{duration.Seconds:00}")
            : FormattableString.Invariant($"{duration.Minutes}:{duration.Seconds:00}");
    }

    public static LiveGameReference Decode(string value)
        => JsonSerializer.Deserialize(value, LiveJson.Default.LiveGameReference) ?? throw new JsonException();
}

[JsonSerializable(typeof(LiveGameReference))]
[JsonSerializable(typeof(LiveGamePayload))]
internal partial class LiveJson : JsonSerializerContext { }
