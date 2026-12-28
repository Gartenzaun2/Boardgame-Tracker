using BoardgameTracker.Core.GameSessions;
using Theme = BoardgameTracker.Application.Settings.Navigation.AppTheme;

namespace BoardgameTracker.App.LiveGames;

/// <summary>Stable callback codes shared with the native activity intents.</summary>
public enum LiveGameAction { Pause = 1, Resume = 2, Module = 3 }

/// <summary>The native renderer returns this snapshot unchanged. Revision belongs to the optional module action.</summary>
public sealed record LiveGameReference(Guid SessionId, Guid DisplayId, DateTimeOffset ModifiedAt, GameSessionTiming Timing, long? Revision = null);

/// <summary>Additional status and one action. AvailableAt is the earliest permitted real time, or null without a lock.</summary>
public sealed record LiveGameContent(string Status, string StatusColorToken, string Detail, string ActionTitle, long Revision, DateTimeOffset? AvailableAt);

/// <summary>Presentation snapshot for native adapters, including a running or frozen net clock.</summary>
public sealed record LiveGameDisplay(LiveGameReference Reference, string GameKey, string GameName, string BadgeText, string GroupName, Theme Theme, DateTimeOffset? NetStart, TimeSpan? FrozenDuration, string DurationText, LiveGameAction Action, LiveGameContent? Content);

public readonly record struct LiveGameStatus(bool Available, Guid? DisplayId, Guid? SessionId);
