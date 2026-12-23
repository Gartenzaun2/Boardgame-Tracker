import ActivityKit
import AppIntents
import Foundation

@available(iOS 27, *)
public struct BGTLiveAttributes: ActivityAttributes {
    public let session: String
    public let display: String

    public struct ContentState: Codable, Hashable {
        public let reference: String
        public let game: String
        public let group: String
        public let badge: String
        public let start: Int64?
        public let frozen: String?
        public let colors: [String: String]

        enum CodingKeys: String, CodingKey {
            case reference = "Reference", game = "Game", group = "Group", badge = "Badge"
            case start = "Start", frozen = "Frozen", colors = "Colors"
        }
    }

    enum CodingKeys: String, CodingKey {
        case session = "Session", display = "Display"
    }
}

@available(iOS 27, *)
public struct BGTLiveIntents: AppIntentsPackage {}

@available(iOS 27, *)
public struct SetBGTLivePauseIntent: LiveActivityIntent {
    public static let title: LocalizedStringResource = "Partie pausieren oder fortsetzen"
    public static let supportedModes: IntentModes = .background
    public static let allowedExecutionTargets: IntentExecutionTargets = .main

    @Parameter(title: "Partiestand") public var reference: String
    @Parameter(title: "Pausieren") public var paused: Bool

    public init() {}

    public init(reference: String, paused: Bool) {
        self.reference = reference
        self.paused = paused
    }

    public func perform() async throws -> some IntentResult {
        guard let callback = hostLock.withLock({ hostCallback }) else { throw LiveError.unavailable }
        let changed: Bool = await withCheckedContinuation { continuation in
            let context = Unmanaged.passRetained(PendingAction(continuation)).toOpaque()
            reference.withCString { callback($0, paused ? 1 : 2, context, completeAction) }
        }
        guard changed else { throw LiveError.unavailable }
        return .result()
    }
}

private enum LiveError: LocalizedError {
    case unavailable
    var errorDescription: String? { "Die Partie konnte nicht geändert werden." }
}

private let hostLock = NSLock()
nonisolated(unsafe) private var hostCallback: BGTLiveAction?
public typealias BGTLiveCompletion = @convention(c) (UnsafeMutableRawPointer, Int32) -> Void
public typealias BGTLiveAction = @convention(c) (UnsafePointer<CChar>, Int32, UnsafeMutableRawPointer, BGTLiveCompletion) -> Void
public typealias BGTLiveResult = @convention(c) (UnsafeMutableRawPointer, Int32, UnsafePointer<CChar>?, UnsafePointer<CChar>?) -> Void

private final class PendingAction {
    let continuation: CheckedContinuation<Bool, Never>
    init(_ continuation: CheckedContinuation<Bool, Never>) { self.continuation = continuation }
}

private func completeAction(_ context: UnsafeMutableRawPointer, _ changed: Int32) {
    Unmanaged<PendingAction>.fromOpaque(context).takeRetainedValue().continuation.resume(returning: changed == 1)
}

@c(bgt_live_activity_register)
public func registerLiveActivityHost(_ action: BGTLiveAction) {
    hostLock.withLock { hostCallback = action }
}

@available(iOS 27, *)
private typealias Live = Activity<BGTLiveAttributes>

@available(iOS 27, *)
private func current() -> [Live] {
    Live.activities.filter { $0.activityState != .dismissed && $0.activityState != .ended }
}

@available(iOS 27, *)
private func finishAll() async throws {
    for activity in current() {
        await activity.end(nil, dismissalPolicy: .immediate)
    }
    guard current().isEmpty else { throw LiveError.unavailable }
}

// The managed coordinator serializes these operations and owns all publication, including intents.
@c(bgt_live_activity_send)
public func sendLiveActivity(_ operation: Int32, _ payload: UnsafePointer<CChar>,
                             _ context: UnsafeMutableRawPointer, _ complete: BGTLiveResult) {
    guard #available(iOS 27, *) else { complete(context, -1, nil, nil); return }
    let data = Data(String(cString: payload).utf8)
    Task { @MainActor in
        do {
            let enabled = ActivityAuthorizationInfo().areActivitiesEnabled
            switch operation {
            case 0:
                let activities = current()
                if activities.count > 1 { try await finishAll() }
                if let activity = current().first {
                    activity.attributes.session.withCString { session in
                        activity.attributes.display.withCString { complete(context, enabled ? 1 : 0, session, $0) }
                    }
                } else {
                    complete(context, enabled ? 1 : 0, nil, nil)
                }
                return
            case 1, 2:
                guard enabled else { throw LiveError.unavailable }
                let decoder = JSONDecoder()
                let identity = try decoder.decode(BGTLiveAttributes.self, from: data)
                let state = try decoder.decode(BGTLiveAttributes.ContentState.self, from: data)
                let content = ActivityContent(state: state, staleDate: nil)
                let activity: Live
                if operation == 1 {
                    try await finishAll()
                    activity = try Live.request(attributes: identity, content: content, pushType: nil)
                } else {
                    guard let existing = current().first(where: {
                        $0.attributes.session == identity.session && $0.attributes.display == identity.display
                    }) else { throw LiveError.unavailable }
                    activity = existing
                    await activity.update(content)
                }
                guard activity.activityState == .active, activity.content.state == state,
                      current().map({ $0.id }) == [activity.id] else { throw LiveError.unavailable }
            case 3:
                try await finishAll()
            default:
                throw LiveError.unavailable
            }
            complete(context, 1, nil, nil)
        } catch {
            complete(context, -1, nil, nil)
        }
    }
}
