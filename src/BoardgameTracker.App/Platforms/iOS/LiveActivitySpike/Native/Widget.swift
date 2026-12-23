import ActivityKit
import AppIntents
import BGTLiveActivity
import SwiftUI
import WidgetKit

struct BGTSpikeWidgetIntents: AppIntentsPackage {
    static var includedPackages: [any AppIntentsPackage.Type] { [BGTLiveIntents.self] }
}

@main
struct BGTLiveActivityWidget: Widget {
    var body: some WidgetConfiguration {
        ActivityConfiguration(for: BGTLiveAttributes.self) { context in
            HStack(spacing: 12) {
                Image("appiconfg")
                    .resizable()
                    .scaledToFit()
                    .frame(width: 42, height: 42)
                    .accessibilityHidden(true)
                VStack(alignment: .leading) {
                    Text(context.attributes.game).bold()
                    Text(context.attributes.group)
                    if let pausedText = context.state.pausedText {
                        Text(pausedText).monospacedDigit()
                    } else {
                        Text(.durationOffset(to: context.state.netStart),
                             format: .time(pattern: .hourMinute(padHourToLength: 1, roundSeconds: .down)))
                            .monospacedDigit()
                            .multilineTextAlignment(.leading)
                    }
                }
                Spacer()
                let isPaused = context.state.pausedText != nil
                Button(intent: SetBGTLivePauseIntent(sessionId: context.attributes.sessionId, paused: !isPaused)) {
                    Label(isPaused ? "Fortsetzen" : "Pause", systemImage: isPaused ? "play.fill" : "pause.fill")
                        .labelStyle(.iconOnly)
                }
                .buttonStyle(.bordered)
            }
            .padding()
        } dynamicIsland: { context in
            DynamicIsland {
                DynamicIslandExpandedRegion(.center) { Text(context.attributes.game) }
            } compactLeading: {
                Text("BGT")
            } compactTrailing: {
                Image(systemName: "timer")
            } minimal: {
                Image(systemName: "timer")
            }
        }
    }
}
