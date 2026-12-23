import ActivityKit
import AppIntents
import BGTLiveActivity
import SwiftUI
import UIKit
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

    // Give the dynamic time source the same bounded slot as the frozen text.
    func clock(width: CGFloat, font: Font) -> some View {
        clockText
            .font(font)
            .monospacedDigit()
            .lineLimit(1)
            .minimumScaleFactor(0.6)
            .multilineTextAlignment(.trailing)
            .frame(width: width, alignment: .trailing)
    }

    @ViewBuilder private var clockText: some View {
        if let frozen {
            Text(frozen)
        } else if let start {
            Text(.durationOffset(to: Date(timeIntervalSince1970: Double(start) / 1000)),
                 format: .time(pattern: .hourMinute(padHourToLength: 1, roundSeconds: .down)))
        }
    }

    func action(backgroundOpacity: Double) -> some View {
        Button(intent: SetBGTLivePauseIntent(reference: reference, paused: frozen == nil)) {
            Label(frozen == nil ? "Pause" : "Fortsetzen", systemImage: frozen == nil ? "pause.fill" : "play.fill")
                .frame(maxWidth: .infinity, minHeight: 32)
                .foregroundStyle(color("PrimaryForeground"))
                .padding(.horizontal, 12)
                .padding(.vertical, 4)
                .background(color("Primary").opacity(backgroundOpacity), in: Capsule())
        }
        .buttonStyle(.plain)
    }

    var capsule: some View {
        Text(badge).font(.system(size: 13, weight: .bold)).lineLimit(1)
            .foregroundStyle(color("GameContextText")).padding(.horizontal, 8).frame(height: 24)
            .overlay(Capsule().strokeBorder(color("GameContextBorder"), lineWidth: 2))
            .accessibilityLabel(game)
    }
}

private struct Logo: View {
    @Environment(\.displayScale) private var scale
    let size: CGFloat

    var body: some View {
        // Embed the decoded pixels in the widget snapshot instead of a named image reference.
        if let url = Bundle.main.url(forResource: scale > 2 ? "BGTLogo@3x" : "BGTLogo@2x", withExtension: "png"),
           let data = try? Data(contentsOf: url),
           let image = UIImage(data: data, scale: scale > 2 ? 3 : 2) {
            Image(uiImage: image)
                .renderingMode(.original)
                .resizable()
                .scaledToFit()
                .frame(width: size, height: size)
                .accessibilityLabel("Boardgame Tracker")
        }
    }
}

@main
struct BGTLiveActivityWidget: Widget {
    @Environment(\.accessibilityReduceTransparency) private var reduceTransparency
    @Environment(\.colorSchemeContrast) private var contrast

    private var needsOpaqueBackground: Bool { reduceTransparency || contrast == .increased }
    private var surfaceOpacity: Double { needsOpaqueBackground ? 1 : 0.6 }
    private var actionOpacity: Double { needsOpaqueBackground ? 1 : 0.8 }

    var body: some WidgetConfiguration {
        ActivityConfiguration(for: BGTLiveAttributes.self) { context in
            let state = context.state
            VStack(spacing: 0) {
                HStack(spacing: 2) {
                    Logo(size: 76)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(state.game).font(.title3.bold()).lineLimit(2)
                        Text(state.group).font(.subheadline).lineLimit(2)
                    }
                    .frame(maxWidth: .infinity, alignment: .leading)
                    state.clock(width: 72, font: .title3.weight(.semibold))
                }
                .foregroundStyle(state.color("TextPrimary"))
                state.action(backgroundOpacity: actionOpacity)
            }
            .padding([.horizontal, .bottom])
            .padding(.top, 4)
            .activityBackgroundTint(state.color("Surface").opacity(surfaceOpacity))
            .widgetURL(URL(string: "boardgametracker://live/\(context.attributes.session)"))
        } dynamicIsland: { context in
            let state = context.state
            return DynamicIsland {
                DynamicIslandExpandedRegion(.leading) { Logo(size: 30) }
                DynamicIslandExpandedRegion(.trailing) { state.clock(width: 66, font: .subheadline) }
                DynamicIslandExpandedRegion(.bottom) {
                    VStack(spacing: 6) {
                        HStack(spacing: 6) {
                            if !state.badge.isEmpty { state.capsule }
                            Text(state.game).bold().lineLimit(1)
                        }
                        Text(state.group).font(.subheadline).lineLimit(1)
                        state.action(backgroundOpacity: actionOpacity)
                    }
                    .foregroundStyle(state.color("TextPrimary"))
                    .padding(8).background(state.color("Surface").opacity(surfaceOpacity), in: RoundedRectangle(cornerRadius: 16))
                }
            } compactLeading: {
                Logo(size: 20)
            } compactTrailing: {
                state.clock(width: 58, font: .caption)
            } minimal: {
                Logo(size: 20)
            }
            .widgetURL(URL(string: "boardgametracker://live/\(context.attributes.session)"))
        }
    }
}
