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
        public let status: String?
        public let detail: String?
        public let actionTitle: String?
        public let availableAt: Int64?
        public let colors: [String: String]

        enum CodingKeys: String, CodingKey {
            case reference = "Reference", game = "Game", group = "Group", badge = "Badge"
            case status = "Status", detail = "Detail", actionTitle = "ActionTitle", availableAt = "AvailableAt"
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

@available(iOS 27, *)
public struct AdvanceBGTLiveIntent: LiveActivityIntent {
    public static let title: LocalizedStringResource = "Nächste Generation"
    public static let supportedModes: IntentModes = .background
    public static let allowedExecutionTargets: IntentExecutionTargets = .main

    @Parameter(title: "Partiestand") public var reference: String
    @Parameter(title: "Verfügbar ab") public var availableAt: Date

    public init() {}

    public init(reference: String, availableAt: Date) {
        self.reference = reference
        self.availableAt = availableAt
    }

    public func perform() async throws -> some IntentResult {
        guard Date() >= availableAt else { return .result() }
        guard let callback = hostLock.withLock({ hostCallback }) else { throw LiveError.unavailable }
        let changed: Bool = await withCheckedContinuation { continuation in
            let context = Unmanaged.passRetained(PendingAction(continuation)).toOpaque()
            reference.withCString { callback($0, 3, context, completeAction) }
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
public typealias BGTLivePending = @convention(c) (Int64) -> Int32
public typealias BGTLiveResult = @convention(c) (Int64, Int32, UnsafePointer<CChar>?, UnsafePointer<CChar>?) -> Void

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
private func finishAll(_ id: Int64, _ isPending: BGTLivePending) async throws {
    for activity in current() {
        guard isPending(id) == 1 else { throw LiveError.unavailable }
        await activity.end(nil, dismissalPolicy: .immediate)
    }
    guard current().isEmpty else { throw LiveError.unavailable }
}

// A managed timeout cannot cancel an ActivityKit call already in progress.
// Reject overlapping work without queuing stale payloads behind that call.
nonisolated(unsafe) private var sending = false

@c(bgt_live_activity_send)
public func sendLiveActivity(_ operation: Int32, _ payload: UnsafePointer<CChar>,
                             _ id: Int64, _ isPending: BGTLivePending, _ complete: BGTLiveResult) {
    guard #available(iOS 27, *) else { complete(id, -1, nil, nil); return }
    let accepted = hostLock.withLock {
        if sending { return false }
        sending = true
        return true
    }
    guard accepted else { complete(id, -1, nil, nil); return }
    let data = Data(String(cString: payload).utf8)
    Task.detached {
        var result: Int32 = -1
        var attributes: BGTLiveAttributes?
        defer {
            hostLock.withLock { sending = false }
            if let attributes {
                attributes.session.withCString { session in
                    attributes.display.withCString { complete(id, result, session, $0) }
                }
            } else {
                complete(id, result, nil, nil)
            }
        }
        do {
            guard isPending(id) == 1 else { return }
            let enabled = ActivityAuthorizationInfo().areActivitiesEnabled
            switch operation {
            case 0:
                let activities = current()
                if activities.count > 1 { try await finishAll(id, isPending) }
                attributes = current().first?.attributes
                result = enabled ? 1 : 0
                return
            case 1, 2:
                guard enabled else { throw LiveError.unavailable }
                let decoder = JSONDecoder()
                let identity = try decoder.decode(BGTLiveAttributes.self, from: data)
                let state = try decoder.decode(BGTLiveAttributes.ContentState.self, from: data)
                let content = ActivityContent(state: state, staleDate: nil)
                let activity: Live
                if operation == 1 {
                    try await finishAll(id, isPending)
                    guard isPending(id) == 1 else { return }
                    activity = try Live.request(attributes: identity, content: content, pushType: nil)
                } else {
                    guard let existing = current().first(where: {
                        $0.attributes.session == identity.session && $0.attributes.display == identity.display
                    }) else { throw LiveError.unavailable }
                    activity = existing
                    guard isPending(id) == 1 else { return }
                    await activity.update(content)
                }
                guard activity.activityState == .active, activity.content.state == state,
                      current().map({ $0.id }) == [activity.id] else { throw LiveError.unavailable }
            case 3:
                try await finishAll(id, isPending)
            default:
                throw LiveError.unavailable
            }
            result = 1
        } catch {
            result = -1
        }
    }
}
