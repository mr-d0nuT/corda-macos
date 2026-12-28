import AppKit
import IOKit

/// Lee los dedos del trackpad y avisa de los gestos de los bordes. Sin nadie tocándolo no gasta nada:
/// es el trackpad quien llama. No necesita permisos y no lee el teclado, solo si se acaba de usar.
///
/// El trackpad llama desde su propio hilo; lo compartido va protegido con `lock` y los avisos salen
/// por el principal, juntando los que lleguen seguidos.
final class Trackpad: @unchecked Sendable {
    typealias Event = EdgeGestures.Event

    private typealias Device = UnsafeMutableRawPointer
    private typealias FrameCallback = @convention(c) (UnsafeMutableRawPointer?, UnsafeMutableRawPointer?, Int32, Double, Int32) -> Int32

    private static let library = SystemLibrary("MultitouchSupport")
    private static let listDevices = library.function("MTDeviceCreateList", as: (@convention(c) () -> Unmanaged<CFArray>?).self)
    private static let register = library.function("MTRegisterContactFrameCallback", as: (@convention(c) (Device, FrameCallback) -> Void).self)
    private static let unregister = library.function("MTUnregisterContactFrameCallback", as: (@convention(c) (Device, FrameCallback) -> Void).self)
    private static let startDevice = library.function("MTDeviceStart", as: (@convention(c) (Device, Int32) -> Int32).self)
    private static let stopDevice = library.function("MTDeviceStop", as: (@convention(c) (Device) -> Int32).self)
    private static let surface = library.function("MTDeviceGetSensorSurfaceDimensions", as: (@convention(c) (Device, UnsafeMutablePointer<Int32>, UnsafeMutablePointer<Int32>) -> Int32).self)
    private static let family = library.function("MTDeviceGetFamilyID", as: (@convention(c) (Device, UnsafeMutablePointer<Int32>) -> Int32).self)
    private static let number = library.function("MTDeviceGetDeviceID", as: (@convention(c) (Device, UnsafeMutablePointer<UInt64>) -> Int32).self)
    private static let createActuator = library.function("MTActuatorCreateFromDeviceID", as: (@convention(c) (UInt64) -> Unmanaged<AnyObject>?).self)
    private static let openActuator = library.function("MTActuatorOpen", as: (@convention(c) (AnyObject) -> Int32).self)
    private static let closeActuator = library.function("MTActuatorClose", as: (@convention(c) (AnyObject) -> Int32).self)
    private static let actuate = library.function("MTActuatorActuate", as: (@convention(c) (AnyObject, Int32, UInt32, Float, Float) -> Int32).self)

    /// Al trackpad solo se le puede dar una función suelta, así que hay uno.
    private static weak var current: Trackpad?
    private static let onFrame: FrameCallback = { device, data, count, _, _ in
        if let device { Trackpad.current?.read(device, data, Int(count)) }
        return 0
    }

    private let lock = NSLock()
    private var gestures: [Device: EdgeGestures] = [:]
    private var actuators: [Device: AnyObject] = [:]
    private var inUse: Device?
    private var pending: [Event] = []
    private var settings = EdgeSettings()

    private var devices: [AnyObject] = []
    private var watcher: IONotificationPortRef?
    private var wakeObserver: NSObjectProtocol?
    private var restart: DispatchWorkItem?
    private let onEvent: @MainActor (Event) -> Void

    init(onEvent: @escaping @MainActor (Event) -> Void) { self.onEvent = onEvent }

    static var isPresent: Bool { !trackpads().isEmpty }

    /// Con todo lo que hace falta. Un ratón Magic también cuenta sus dedos, pero no tiene bordes.
    private static func trackpads() -> [AnyObject] {
        guard register != nil, startDevice != nil, stopDevice != nil, surface != nil,
              let all = listDevices?()?.takeRetainedValue() as? [AnyObject] else { return [] }
        return all.filter {
            var family: Int32 = 0
            _ = self.family?(pointer($0), &family)
            return family != 112 && family != 113 && size(pointer($0)) != nil
        }
    }

    private static func pointer(_ device: AnyObject) -> Device { Unmanaged.passUnretained(device).toOpaque() }

    /// En milímetros. El trackpad la da en centésimas.
    private static func size(_ device: Device) -> (width: Double, height: Double)? {
        var width: Int32 = 0, height: Int32 = 0
        guard surface?(device, &width, &height) == 0, width > 4000, height > 3000 else { return nil }
        return (Double(width) / 100, Double(height) / 100)
    }

    // MARK: Encender y apagar

    @MainActor
    func apply(_ settings: EdgeSettings) {
        let wasOn = !devices.isEmpty || watcher != nil
        lock.lock()
        self.settings = settings
        for device in gestures.keys { gestures[device]?.settings = settings }
        lock.unlock()
        if settings.enabled && !wasOn { start() }
        if !settings.enabled && wasOn { stop() }
    }

    @MainActor
    private func start() {
        Trackpad.current = self
        watch()
        connect()
    }

    @MainActor
    func stop() {
        restart?.cancel()
        disconnect()
        if let watcher { IONotificationPortDestroy(watcher) }
        watcher = nil
        if let wakeObserver { NSWorkspace.shared.notificationCenter.removeObserver(wakeObserver) }
        wakeObserver = nil
    }

    @MainActor
    private func connect() {
        devices = Self.trackpads()
        for object in devices {
            let device = Self.pointer(object)
            guard let size = Self.size(device) else { continue }
            var recognizer = EdgeGestures(settings: settings, width: size.width, height: size.height)
            recognizer.isBusy = { [weak self] in self?.isBusy() ?? true }
            var id: UInt64 = 0
            _ = Self.number?(device, &id)
            let actuator = Self.createActuator?(id)?.takeRetainedValue()
            let vibrates = actuator.map { Self.openActuator?($0) == 0 } ?? false
            lock.lock()
            gestures[device] = recognizer
            if vibrates { actuators[device] = actuator }
            lock.unlock()
            Self.register?(device, Self.onFrame)
            _ = Self.startDevice?(device, 0)
        }
    }

    @MainActor
    private func disconnect() {
        for object in devices {
            Self.unregister?(Self.pointer(object), Self.onFrame)
            _ = Self.stopDevice?(Self.pointer(object))
        }
        lock.lock()
        let old = actuators.values
        gestures = [:]
        actuators = [:]
        inUse = nil
        lock.unlock()
        old.forEach { _ = Self.closeActuator?($0) }
        devices = []
    }

    /// Al conectar o quitar un trackpad, o al despertar el Mac, hay que volver a empezar.
    @MainActor
    private func reconnectSoon() {
        restart?.cancel()
        let work = DispatchWorkItem { [weak self] in
            MainActor.assumeIsolated {
                guard let self, self.watcher != nil else { return }
                self.disconnect()
                self.connect()
            }
        }
        restart = work
        DispatchQueue.main.asyncAfter(deadline: .now() + 1, execute: work)
    }

    @MainActor
    private func watch() {
        guard let port = IONotificationPortCreate(kIOMainPortDefault) else { return }
        watcher = port
        IONotificationPortSetDispatchQueue(port, .main)
        let me = Unmanaged.passUnretained(self).toOpaque()
        for kind in [kIOFirstMatchNotification, kIOTerminatedNotification] {
            var found: io_iterator_t = 0
            IOServiceAddMatchingNotification(port, kind, IOServiceMatching("AppleMultitouchDevice"), { me, found in
                Trackpad.drain(found)
                guard let me else { return }
                MainActor.assumeIsolated { Unmanaged<Trackpad>.fromOpaque(me).takeUnretainedValue().reconnectSoon() }
            }, me, &found)
            Self.drain(found)   // lo que ya estaba; además, sin vaciarlo no avisa
        }
        wakeObserver = NSWorkspace.shared.notificationCenter.addObserver(forName: NSWorkspace.didWakeNotification, object: nil, queue: .main) { [weak self] _ in
            MainActor.assumeIsolated { self?.reconnectSoon() }
        }
    }

    private static func drain(_ found: io_iterator_t) {
        while case let service = IOIteratorNext(found), service != 0 { IOObjectRelease(service) }
    }

    // MARK: Lectura, en el hilo del trackpad

    /// Cada dedo ocupa 96 bytes: número, estado, posición de 0 a 1 y forma de la huella.
    private static let stride = 96

    private func read(_ device: Device, _ data: UnsafeMutableRawPointer?, _ count: Int) {
        var touches: [Touch] = []
        // El mismo reloj que `expire`, y no el que trae el trackpad: tienen que coincidir.
        let time = ProcessInfo.processInfo.systemUptime
        lock.lock()
        defer { lock.unlock() }
        guard let recognizer = gestures[device] else { return }
        if let data {
            for index in 0..<count {
                let finger = data + index * Self.stride
                let state = finger.load(fromByteOffset: 20, as: Int32.self)
                guard state == 3 || state == 4 else { continue }   // apoyado; los demás se acercan o se van
                touches.append(Touch(id: finger.load(fromByteOffset: 16, as: Int32.self),
                                     x: Double(finger.load(fromByteOffset: 32, as: Float.self)) * recognizer.width,
                                     y: Double(finger.load(fromByteOffset: 36, as: Float.self)) * recognizer.height,
                                     size: Double(finger.load(fromByteOffset: 60, as: Float.self))))
            }
        }
        let events = gestures[device]?.feed(touches, at: time) ?? []
        if !events.isEmpty { inUse = device }
        post(events)
    }

    /// Con `lock` cogido.
    private func post(_ events: [Event]) {
        guard !events.isEmpty else { return }
        let isFirst = pending.isEmpty
        for event in events {
            if case .moved(let edge, let more) = event, case .moved(edge, let part)? = pending.last {
                pending[pending.count - 1] = .moved(edge, part + more)
            } else {
                pending.append(event)
            }
        }
        guard isFirst else { return }
        DispatchQueue.main.async { [weak self] in
            MainActor.assumeIsolated { self?.deliver() }
        }
    }

    @MainActor
    private func deliver() {
        lock.lock()
        let events = pending
        pending = []
        lock.unlock()
        events.forEach(onEvent)
    }

    /// Mientras se desliza hay que llamarlo de vez en cuando, por si el trackpad deja de contar.
    @MainActor
    func expire() {
        lock.lock()
        defer { lock.unlock() }
        for device in gestures.keys { post(gestures[device]?.expire(at: ProcessInfo.processInfo.systemUptime) ?? []) }
    }

    private func isBusy() -> Bool {
        let state = CGEventSourceStateID.combinedSessionState
        if CGEventSource.secondsSinceLastEventType(state, eventType: .keyDown) < 0.4 { return true }
        if CGEventSource.buttonState(state, button: .left) || CGEventSource.buttonState(state, button: .right) { return true }
        // Se llama leyendo un fotograma, con `lock` ya cogido.
        return settings.needsKey && CGEventSource.flagsState(state).isDisjoint(with: [.maskSecondaryFn, .maskAlternate])
    }

    // MARK: Vibración

    @MainActor
    func tick(_ strength: EdgeSettings.Haptics) {
        let wave: Int32
        switch strength {
        case .off: return
        case .light: wave = 3
        case .medium: wave = 4
        case .strong: wave = 6
        }
        lock.lock()
        let actuator = inUse.flatMap { actuators[$0] }
        lock.unlock()
        if let actuator { _ = Self.actuate?(actuator, wave, 0, 0, 2) }
    }
}
