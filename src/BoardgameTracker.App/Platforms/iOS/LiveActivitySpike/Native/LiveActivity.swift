import ActivityKit
import AppIntents
import Foundation
import OSLog

@available(iOS 27, *)
public struct BGTLiveAttributes: ActivityAttributes {
    public struct ContentState: Codable, Hashable {
        public let netStart: Date
        public let pausedText: String?
    }

    public let sessionId: String
    public let game: String
    public let group: String
}

@available(iOS 27, *)
public struct BGTLiveIntents: AppIntentsPackage {}

@available(iOS 27, *)
public struct SetBGTLivePauseIntent: LiveActivityIntent {
    public static let title: LocalizedStringResource = "BGT-Testpartie pausieren oder fortsetzen"
    public static let supportedModes: IntentModes = .background
    public static let allowedExecutionTargets: IntentExecutionTargets = .main

    @Parameter(title: "Partie")
    public var sessionId: String

    @Parameter(title: "Pausieren")
    public var paused: Bool

    public init() {}

    public init(sessionId: String, paused: Bool) {
        self.sessionId = sessionId
        self.paused = paused
    }

    public func perform() async throws -> some IntentResult {
        UserDefaults.standard.set(Int(getpid()), forKey: "AP1b.NativeIntentProcess")
        let activities = Activity<BGTLiveAttributes>.activities.filter { $0.attributes.sessionId == sessionId }
        guard !activities.isEmpty, let callback = hostLock.withLock({ hostCallback }) else {
            liveLog.error("AP 1b action rejected: activity or host callback unavailable (PID \(getpid())).")
            throw LiveActivityError.hostUnavailable
        }

        let confirmed = await withCheckedContinuation { continuation in
            let context = Unmanaged.passRetained(PendingUpdate(continuation)).toOpaque()
            sessionId.withCString { callback($0, paused ? 1 : 0, context, completeUpdate) }
        }
        guard let confirmed else {
            liveLog.error("AP 1b action failed in host (PID \(getpid())).")
            throw LiveActivityError.actionFailed
        }

        for activity in activities {
            await activity.update(.init(state: confirmed, staleDate: nil))
        }
        return .result()
    }
}

private enum LiveActivityError: LocalizedError {
    case hostUnavailable
    case actionFailed

    var errorDescription: String? {
        "Die BGT-Testpartie konnte nicht geändert werden."
    }
}

private let liveLog = Logger(subsystem: "de.boardgametracker.app.liveactivityspike", category: "Activity")
private let hostLock = NSLock()
nonisolated(unsafe) private var hostCallback: BGTLiveAction?
public typealias BGTLiveCompletion = @convention(c) (UnsafeMutableRawPointer, Int32, Double, UnsafePointer<CChar>?) -> Void
public typealias BGTLiveAction = @convention(c) (UnsafePointer<CChar>, Int32, UnsafeMutableRawPointer, BGTLiveCompletion) -> Void

@available(iOS 27, *)
private final class PendingUpdate {
    let continuation: CheckedContinuation<BGTLiveAttributes.ContentState?, Never>

    init(_ continuation: CheckedContinuation<BGTLiveAttributes.ContentState?, Never>) {
        self.continuation = continuation
    }
}

@available(iOS 27, *)
private func completeUpdate(_ context: UnsafeMutableRawPointer, _ succeeded: Int32,
                            _ netStart: Double, _ pausedText: UnsafePointer<CChar>?) {
    let pending = Unmanaged<PendingUpdate>.fromOpaque(context).takeRetainedValue()
    let state: BGTLiveAttributes.ContentState? = succeeded == 0 ? nil : .init(
        netStart: Date(timeIntervalSince1970: netStart),
        pausedText: pausedText.map { String(cString: $0) })
    pending.continuation.resume(returning: state)
}

@c(bgt_live_activity_register)
public func registerLiveActivityHost(_ action: BGTLiveAction) {
    hostLock.withLock { hostCallback = action }
}

@c(bgt_live_activity_start)
public func startLiveActivity(_ sessionId: UnsafePointer<CChar>, _ game: UnsafePointer<CChar>,
                              _ group: UnsafePointer<CChar>, _ netStart: Double,
                              _ pausedText: UnsafePointer<CChar>?) -> Int32 {
    guard #available(iOS 27, *), ActivityAuthorizationInfo().areActivitiesEnabled else { return 0 }
    let id = String(cString: sessionId)
    guard !Activity<BGTLiveAttributes>.activities.contains(where: { $0.attributes.sessionId == id }) else {
        return 0
    }

    do {
        let attributes = BGTLiveAttributes(sessionId: id, game: String(cString: game), group: String(cString: group))
        let state = BGTLiveAttributes.ContentState(
            netStart: Date(timeIntervalSince1970: netStart),
            pausedText: pausedText.map { String(cString: $0) })
        _ = try Activity.request(attributes: attributes, content: .init(state: state, staleDate: nil), pushType: nil)
        return 1
    } catch {
        liveLog.error("AP 1b Activity.request failed: \(error.localizedDescription, privacy: .public)")
        return 0
    }
}

@c(bgt_live_activity_end)
public func endLiveActivity(_ sessionId: UnsafePointer<CChar>) {
    guard #available(iOS 27, *) else { return }
    let id = String(cString: sessionId)
    Task {
        for activity in Activity<BGTLiveAttributes>.activities where activity.attributes.sessionId == id {
            await activity.end(nil, dismissalPolicy: .immediate)
        }
    }
}
