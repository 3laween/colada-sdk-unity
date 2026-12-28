import Colada
import Foundation

private final class ColadaUnityBridge: @unchecked Sendable {
  typealias Callback = @convention(c) (UnsafePointer<CChar>) -> Void

  static let shared = ColadaUnityBridge()

  private enum State { case stopped, starting, running }

  private enum Operation {
    case setUser(id: String, name: String?, email: String?, phoneNumber: String?)
    case clearUser
    case track(ColadaEventPayload)
    case flush
    case handleDeepLink(URL)
    case consumeDeferredDeepLink(requestId: String)
  }

  private struct Config: Decodable {
    let publicTenantKey: String
    let debug: Bool
    let existingDeviceId: String?
  }

  private struct ColadaEventPayload: Decodable {
    struct Metadata: Decodable {
      let amount: Double?
      let currency: String?
      let orderId: String?
      let name: String?
      let email: String?
      let phoneNumber: String?
      let userMetadata: [String: String]?
    }
    let eventName: String
    let metadata: Metadata?
    let eventId: String?
  }

  private static let trackHeadStart: TimeInterval = 0.1

  private static let startTimeout: TimeInterval = 5

  private let lock = NSLock()
  private var state = State.stopped
  private var callback: Callback?
  private var startError: ColadaError?
  private var debug = false

  private let operations: AsyncStream<Operation>
  private let queue: AsyncStream<Operation>.Continuation

  private init() {
    var continuation: AsyncStream<Operation>.Continuation!
    operations = AsyncStream { continuation = $0 }
    queue = continuation
  }

  func setCallback(_ newCallback: Callback?) {
    locked { callback = newCallback }
  }

  func initialize(_ json: String) {
    guard let config = decode(Config.self, json) else {
      sendInitializeFailed(code: "InvalidConfig", message: "The settings could not be read.")
      return
    }
    let canStart: Bool = locked {
      guard state == .stopped else { return false }
      state = .starting
      startError = nil
      debug = config.debug
      return true
    }
    guard canStart else { return }

    Task {
      try? await ColadaSDK.shared.configure(
        apiKey: config.publicTenantKey,
        strictMode: false,
        debug: config.debug,
        existingDeviceId: config.existingDeviceId,
        logSink: { [self] level, message, error in log(level, message, error) }
      )

      if let error = locked({ startError }) {
        locked { state = .stopped }
        sendInitializeFailed(code: Self.code(for: error), message: "The iOS SDK could not start: \(error)")
        return
      }
      guard let deviceId = await deviceId(within: Self.startTimeout) else {
        locked { state = .stopped }
        sendInitializeFailed(code: "InvalidConfig", message: "The iOS SDK did not start.")
        return
      }

      locked { state = .running }
      send("initialized", ["deviceId": deviceId])
      Task { await observeAttribution() }
      await runOperations()
    }
  }

  private func deviceId(within timeout: TimeInterval) async -> String? {
    await withCheckedContinuation { continuation in
      let answer = Once(continuation)
      Task { answer.resume(await ColadaSDK.shared.deviceIdentity) }
      Task {
        try? await Task.sleep(nanoseconds: UInt64(timeout * 1_000_000_000))
        answer.resume(nil)
      }
    }
  }

  private func observeAttribution() async {
    for await result in await ColadaSDK.shared.observeAttribution() {
      send("attribution", Self.attribution(result))
    }
  }

  func setUser(id: String, name: String?, email: String?, phoneNumber: String?) {
    queue.yield(.setUser(id: id, name: name, email: email, phoneNumber: phoneNumber))
  }

  func clearUser() {
    queue.yield(.clearUser)
  }

  func track(_ json: String) {
    guard let event = decode(ColadaEventPayload.self, json) else {
      sendLog(level: "error", message: "An event could not be read and was not sent.", code: "InvalidEvent")
      return
    }
    queue.yield(.track(event))
  }

  func flush() {
    queue.yield(.flush)
  }

  func handleDeepLink(_ text: String) {
    guard let url = URL(string: text) else {
      sendLog(level: "warn", message: "A link was ignored because it is not a valid URL.")
      return
    }
    queue.yield(.handleDeepLink(url))
  }

  func consumeDeferredDeepLink(requestId: String) {
    queue.yield(.consumeDeferredDeepLink(requestId: requestId))
  }

  private func runOperations() async {
    var lastTrack = Date.distantPast
    func giveHeadStart() async {
      let wait = Self.trackHeadStart - Date().timeIntervalSince(lastTrack)
      if wait > 0 { try? await Task.sleep(nanoseconds: UInt64(wait * 1_000_000_000)) }
    }

    for await operation in operations {
      switch operation {
      case .track(let event):
        lastTrack = Date()
        Task { await report(event) }
      case .setUser(let id, let name, let email, let phoneNumber):
        await giveHeadStart()
        try? await ColadaSDK.shared.setExternalUserId(
          id, name: name, email: email, phoneNumber: phoneNumber)
      case .clearUser:
        await giveHeadStart()
        await ColadaSDK.shared.clearUser()
      case .flush:
        Task { await ColadaSDK.shared.flush() }
      case .handleDeepLink(let url):
        Task { await ColadaSDK.shared.handleDeepLink(url) }
      case .consumeDeferredDeepLink(let requestId):
        let link = await ColadaSDK.shared.consumeDeferredDeepLink()
        let extras = link?.hasDestination == true ? link?.extras : nil
        send("deepLink", ["extras": extras], requestId: requestId)
      }
    }
  }

  private func report(_ event: ColadaEventPayload) async {
    guard let name = AttributionEventName(rawValue: event.eventName) else {
      sendLog(
        level: "error", message: "Unknown event '\(event.eventName)' was not sent.",
        code: "InvalidEvent")
      return
    }
    let data = event.metadata
    let result: AttributionEventResult?
    if name == .completeRegistration {
      result = try? await ColadaSDK.shared.reportRegistration(
        userInfo: ColadaUserInfo(
          name: data?.name, email: data?.email, phoneNumber: data?.phoneNumber,
          userMetadata: data?.userMetadata ?? [:]),
        eventId: event.eventId)
    } else {
      let hasPrice = data?.amount != nil
      result = try? await ColadaSDK.shared.reportEvent(
        name,
        metadata: hasPrice
          ? AttributionEventMetadata(
            amount: data?.amount, currency: data?.currency, orderId: data?.orderId)
          : nil,
        eventId: event.eventId)
    }
    if result?.success == true, locked({ debug }) {
      sendLog(
        level: "info",
        message: result?.duplicate == true
          ? "\(event.eventName) event was already sent successfully."
          : "\(event.eventName) event sent successfully.")
    }
  }

  private func log(_ level: ColadaLogLevel, _ message: String, _ error: Error?) {
    let coladaError = error as? ColadaError
    if let coladaError, coladaError == .deviceIdentityUnavailable {
      locked { if state == .starting { startError = coladaError } }
    }
    let name: String
    switch level {
    case .debug: name = "debug"
    case .info: name = "info"
    case .warn: name = "warn"
    case .error: name = "error"
    @unknown default: name = "info"
    }
    sendLog(
      level: name, message: message, error: error.map { String(describing: $0) },
      code: coladaError.map(Self.code(for:)))
  }

  private func sendLog(level: String, message: String, error: String? = nil, code: String? = nil) {
    send("log", ["level": level, "message": message, "error": error, "code": code])
  }

  private func sendInitializeFailed(code: String, message: String) {
    send("initializeFailed", ["code": code, "message": message])
  }

  private func send(_ type: String, _ data: [String: Any?], requestId: String? = nil) {
    guard let callback = locked({ callback }) else { return }
    var message: [String: Any] = ["type": type, "data": data.compactMapValues { $0 }]
    message["requestId"] = requestId
    guard let json = try? JSONSerialization.data(withJSONObject: message),
      let text = String(data: json, encoding: .utf8)
    else { return }
    text.withCString(callback)
  }

  private static func attribution(_ result: AttributionHandshakeResult) -> [String: Any?] {
    let link = DeferredDeepLink(extras: result.extras)
    return [
      "matched": result.matched,
      "utmSource": result.utmSource,
      "utmCampaign": result.utmCampaign,
      "utmMedium": result.utmMedium,
      "utmContent": result.utmContent,
      "utmTerm": result.utmTerm,
      "clickId": result.clickId,
      "attributionId": result.attributionId,
      "extras": result.extras,
      "deferredDeepLink": link.hasDestination ? ["extras": link.extras] : nil,
    ]
  }

  private static func code(for error: ColadaError) -> String {
    switch error {
    case .deliveryFailed: return "DeliveryFailed"
    case .backendRejected: return "Rejected"
    case .networkError: return "Network"
    case .tokenExpired: return "TokenExpired"
    case .blockedByTrackingPrevention: return "TrackingBlocked"
    case .deviceIdentityUnavailable: return "DeviceIdentityUnavailable"
    case .invalidConfiguration, .invalidExternalUserId: return "InvalidConfig"
    case .encodingFailed, .invalidEventMetadata, .invalidConversionValue, .missingExternalUserId,
      .strictModeViolation:
      return "InvalidEvent"
    @unknown default: return "Unknown"
    }
  }

  private func decode<T: Decodable>(_ type: T.Type, _ json: String) -> T? {
    try? JSONDecoder().decode(type, from: Data(json.utf8))
  }

  private func locked<T>(_ body: () -> T) -> T {
    lock.lock()
    defer { lock.unlock() }
    return body()
  }
}

private final class Once: @unchecked Sendable {
  private let lock = NSLock()
  private var continuation: CheckedContinuation<String?, Never>?

  init(_ continuation: CheckedContinuation<String?, Never>) {
    self.continuation = continuation
  }

  func resume(_ value: String?) {
    lock.lock()
    let waiting = continuation
    continuation = nil
    lock.unlock()
    waiting?.resume(returning: value)
  }
}

private func text(_ pointer: UnsafePointer<CChar>?) -> String? {
  pointer.map { String(cString: $0) }
}

@_cdecl("colada_unity_set_callback")
public func coladaUnitySetCallback(_ callback: (@convention(c) (UnsafePointer<CChar>) -> Void)?) {
  ColadaUnityBridge.shared.setCallback(callback)
}

@_cdecl("colada_unity_initialize")
public func coladaUnityInitialize(_ configJson: UnsafePointer<CChar>?) {
  ColadaUnityBridge.shared.initialize(text(configJson) ?? "")
}

@_cdecl("colada_unity_set_user")
public func coladaUnitySetUser(
  _ userId: UnsafePointer<CChar>?, _ name: UnsafePointer<CChar>?,
  _ email: UnsafePointer<CChar>?, _ phoneNumber: UnsafePointer<CChar>?
) {
  ColadaUnityBridge.shared.setUser(
    id: text(userId) ?? "", name: text(name), email: text(email), phoneNumber: text(phoneNumber))
}

@_cdecl("colada_unity_clear_user")
public func coladaUnityClearUser() {
  ColadaUnityBridge.shared.clearUser()
}

@_cdecl("colada_unity_track")
public func coladaUnityTrack(_ eventJson: UnsafePointer<CChar>?) {
  ColadaUnityBridge.shared.track(text(eventJson) ?? "")
}

@_cdecl("colada_unity_flush")
public func coladaUnityFlush() {
  ColadaUnityBridge.shared.flush()
}

@_cdecl("colada_unity_handle_deep_link")
public func coladaUnityHandleDeepLink(_ url: UnsafePointer<CChar>?) {
  ColadaUnityBridge.shared.handleDeepLink(text(url) ?? "")
}

@_cdecl("colada_unity_consume_deferred_deep_link")
public func coladaUnityConsumeDeferredDeepLink(_ requestId: UnsafePointer<CChar>?) {
  ColadaUnityBridge.shared.consumeDeferredDeepLink(requestId: text(requestId) ?? "")
}
