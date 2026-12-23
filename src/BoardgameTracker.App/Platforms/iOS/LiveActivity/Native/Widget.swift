import ActivityKit
import AppIntents
import BGTLiveActivity
import SwiftUI
import WidgetKit

struct BGTWidgetIntents: AppIntentsPackage {
    static var includedPackages: [any AppIntentsPackage.Type] { [BGTLiveIntents.self] }
}

private typealias GameState = BGTLiveAttributes.ContentState

private extension GameState {
    func color(_ token: String) -> Color {
        guard let hex = colors[token], let rgb = UInt32(hex.dropFirst(), radix: 16) else { return .primary }
        return Color(red: Double(rgb >> 16 & 255) / 255, green: Double(rgb >> 8 & 255) / 255,
                     blue: Double(rgb & 255) / 255)
    }

    @ViewBuilder var clock: some View {
        if let frozen {
            Text(frozen).monospacedDigit()
        } else if let start {
            Text(.durationOffset(to: Date(timeIntervalSince1970: Double(start) / 1000)),
                 format: .time(pattern: .hourMinute(padHourToLength: 1, roundSeconds: .down)))
                .monospacedDigit()
        }
    }

    var action: some View {
        Button(intent: SetBGTLivePauseIntent(reference: reference, paused: frozen == nil)) {
            Label(frozen == nil ? "Pause" : "Fortsetzen", systemImage: frozen == nil ? "pause.fill" : "play.fill")
                .frame(maxWidth: .infinity, minHeight: 32)
                .foregroundStyle(color("PrimaryForeground"))
        }
        .buttonStyle(.borderedProminent)
        .tint(color("Primary"))
    }

    var capsule: some View {
        Text(badge).font(.system(size: 13, weight: .bold)).lineLimit(1)
            .foregroundStyle(color("GameContextText")).padding(.horizontal, 8).frame(height: 24)
            .overlay(Capsule().strokeBorder(color("GameContextBorder"), lineWidth: 2))
            .accessibilityLabel(game)
    }
}

private func logo(_ size: CGFloat) -> some View {
    Image("appiconfg").resizable().scaledToFit().frame(width: size, height: size)
        .accessibilityLabel("Boardgame Tracker")
}

@main
struct BGTLiveActivityWidget: Widget {
    var body: some WidgetConfiguration {
        ActivityConfiguration(for: BGTLiveAttributes.self) { context in
            let state = context.state
            VStack(spacing: 8) {
                HStack(spacing: 10) {
                    logo(42)
                    VStack(alignment: .leading) {
                        Text(state.game).bold().lineLimit(2)
                        Text(state.group).foregroundStyle(state.color("TextSecondary")).lineLimit(1)
                    }
                    Spacer(minLength: 0)
                    state.clock.font(.headline).layoutPriority(1)
                }
                .foregroundStyle(state.color("TextPrimary"))
                state.action
            }
            .padding()
            .activityBackgroundTint(state.color("Surface"))
            .widgetURL(URL(string: "boardgametracker://live/\(context.attributes.session)"))
        } dynamicIsland: { context in
            let state = context.state
            return DynamicIsland {
                DynamicIslandExpandedRegion(.leading) { logo(30) }
                DynamicIslandExpandedRegion(.trailing) { state.clock.font(.headline) }
                DynamicIslandExpandedRegion(.bottom) {
                    VStack(spacing: 6) {
                        HStack(spacing: 6) {
                            if !state.badge.isEmpty { state.capsule }
                            Text(state.game).bold().lineLimit(1)
                        }
                        Text(state.group).font(.subheadline).lineLimit(1)
                        state.action
                    }
                    .foregroundStyle(state.color("TextPrimary"))
                    .padding(8).background(state.color("Surface"), in: RoundedRectangle(cornerRadius: 16))
                }
            } compactLeading: {
                logo(20)
            } compactTrailing: {
                state.clock.font(.caption).lineLimit(1).minimumScaleFactor(0.75)
            } minimal: {
                logo(20)
            }
            .widgetURL(URL(string: "boardgametracker://live/\(context.attributes.session)"))
        }
    }
}
