import AppKit
import AudioToolbox
import CoreAudio

/// Lo que se puede subir y bajar, de 0 a 1.
@MainActor
protocol Levels {
    /// - Returns: nil si ahora no se puede cambiar, como el volumen de algunas pantallas externas.
    func level(_ control: EdgeControl) -> Double?
    func set(_ control: EdgeControl, to level: Double)
    var muted: Bool? { get }
    func setMuted(_ muted: Bool)
}

/// Los niveles de este Mac. Se cambian directamente, sin simular teclas y sin permisos.
@MainActor
final class SystemLevels: Levels {
    func level(_ control: EdgeControl) -> Double? {
        switch control {
        case .volume: return volume.map(Double.init)
        case .brightness: return Self.display().flatMap { Self.brightness(of: $0) }.map(Double.init)
        case .keyboard: return keyboards.first.flatMap { brightness(ofKeyboard: $0) }.map(Double.init)
        case .none, .tracks, .line: return nil
        }
    }

    func set(_ control: EdgeControl, to level: Double) {
        let level = Float(min(1, max(0, level)))
        switch control {
        case .volume: setVolume(level)
        case .brightness: if let display = Self.display() { _ = Self.setBrightness?(display, level) }
        case .keyboard: keyboards.forEach { setBrightness(level, ofKeyboard: $0) }
        case .none, .tracks, .line: break
        }
    }

    // MARK: Sonido

    private static func address(_ selector: AudioObjectPropertySelector, _ scope: AudioObjectPropertyScope = kAudioDevicePropertyScopeOutput) -> AudioObjectPropertyAddress {
        AudioObjectPropertyAddress(mSelector: selector, mScope: scope, mElement: kAudioObjectPropertyElementMain)
    }

    private var output: AudioDeviceID? {
        var address = Self.address(kAudioHardwarePropertyDefaultOutputDevice, kAudioObjectPropertyScopeGlobal)
        var device = AudioDeviceID(kAudioObjectUnknown), size = UInt32(MemoryLayout<AudioDeviceID>.size)
        guard AudioObjectGetPropertyData(AudioObjectID(kAudioObjectSystemObject), &address, 0, nil, &size, &device) == noErr,
              device != kAudioObjectUnknown else { return nil }
        return device
    }

    /// El aparato por el que suena, si deja cambiar esa propiedad.
    private func writable(_ address: inout AudioObjectPropertyAddress) -> AudioDeviceID? {
        var can = DarwinBoolean(false)
        guard let output, AudioObjectHasProperty(output, &address),
              AudioObjectIsPropertySettable(output, &address, &can) == noErr, can.boolValue else { return nil }
        return output
    }

    private var volume: Float? {
        var address = Self.address(kAudioHardwareServiceDeviceProperty_VirtualMainVolume)
        var value: Float32 = 0, size = UInt32(MemoryLayout<Float32>.size)
        guard let device = writable(&address), AudioObjectGetPropertyData(device, &address, 0, nil, &size, &value) == noErr else { return nil }
        return value
    }

    private func setVolume(_ level: Float) {
        var address = Self.address(kAudioHardwareServiceDeviceProperty_VirtualMainVolume), value = Float32(level)
        guard let device = writable(&address) else { return }
        AudioObjectSetPropertyData(device, &address, 0, nil, UInt32(MemoryLayout<Float32>.size), &value)
    }

    var muted: Bool? {
        var address = Self.address(kAudioDevicePropertyMute)
        var value: UInt32 = 0, size = UInt32(MemoryLayout<UInt32>.size)
        guard let device = writable(&address), AudioObjectGetPropertyData(device, &address, 0, nil, &size, &value) == noErr else { return nil }
        return value != 0
    }

    func setMuted(_ muted: Bool) {
        var address = Self.address(kAudioDevicePropertyMute), value: UInt32 = muted ? 1 : 0
        guard let device = writable(&address) else { return }
        AudioObjectSetPropertyData(device, &address, 0, nil, UInt32(MemoryLayout<UInt32>.size), &value)
    }

    // MARK: Pantalla

    private static let displays = SystemLibrary("DisplayServices")
    private static let canChange = displays.function("DisplayServicesCanChangeBrightness", as: (@convention(c) (CGDirectDisplayID) -> Bool).self)
    private static let getBrightness = displays.function("DisplayServicesGetBrightness", as: (@convention(c) (CGDirectDisplayID, UnsafeMutablePointer<Float>) -> Int32).self)
    private static let setBrightness = displays.function("DisplayServicesSetBrightness", as: (@convention(c) (CGDirectDisplayID, Float) -> Int32).self)

    /// La del puntero si macOS sabe cambiar su luz; si no, la primera que se deje.
    private static func display() -> CGDirectDisplayID? {
        var under: CGDirectDisplayID = 0, count: UInt32 = 0
        if let pointer = CGEvent(source: nil)?.location { CGGetDisplaysWithPoint(pointer, 1, &under, &count) }
        var all = [CGDirectDisplayID](repeating: 0, count: 16), total: UInt32 = 0
        CGGetActiveDisplayList(16, &all, &total)
        return ((count > 0 ? [under] : []) + all.prefix(Int(total))).first { canChange?($0) == true }
    }

    private static func brightness(of display: CGDirectDisplayID) -> Float? {
        var value: Float = 0
        return getBrightness?(display, &value) == 0 ? value : nil
    }

    // MARK: Luz del teclado

    private static let lights = SystemLibrary("CoreBrightness")
    private lazy var keyboard: NSObject? = {
        _ = Self.lights
        return (NSClassFromString("KeyboardBrightnessClient") as? NSObject.Type)?.init()
    }()
    private static let list = NSSelectorFromString("copyKeyboardBacklightIDs")
    private static let read = NSSelectorFromString("brightnessForKeyboard:")
    private static let write = NSSelectorFromString("setBrightness:forKeyboard:")

    private var keyboards: [UInt64] {
        guard let keyboard, [Self.list, Self.read, Self.write].allSatisfy(keyboard.responds) else { return [] }
        return (keyboard.perform(Self.list)?.takeRetainedValue() as? [NSNumber] ?? []).map(\.uint64Value)
    }

    private func brightness(ofKeyboard id: UInt64) -> Float? {
        guard let keyboard else { return nil }
        return unsafeBitCast(keyboard.method(for: Self.read), to: (@convention(c) (NSObject, Selector, UInt64) -> Float).self)(keyboard, Self.read, id)
    }

    private func setBrightness(_ level: Float, ofKeyboard id: UInt64) {
        guard let keyboard else { return }
        _ = unsafeBitCast(keyboard.method(for: Self.write), to: (@convention(c) (NSObject, Selector, Float, UInt64) -> Bool).self)(keyboard, Self.write, level, id)
    }
}

/// Lo que se hace de una vez, sin nivel.
enum SystemCommand {
    enum Playback: UInt32 { case toggle = 2, next = 4, previous = 5 }

    private static let media = SystemLibrary("MediaRemote")
    private static let send = media.function("MRMediaRemoteSendCommand", as: (@convention(c) (UInt32, CFDictionary?) -> Bool).self)
    private static let session = SystemLibrary("login")
    private static let lock = session.function("SACLockScreenImmediate", as: (@convention(c) () -> Int32).self)

    /// Va a lo que esté sonando: Música, Spotify, el navegador…
    static func playback(_ command: Playback) { _ = send?(command.rawValue, nil) }

    static func lockScreen() { _ = lock?() }

    static func sleepScreen() {
        let command = Process()
        command.executableURL = URL(fileURLWithPath: "/usr/bin/pmset")
        command.arguments = ["displaysleepnow"]
        try? command.run()
    }

    static func open(_ app: String) {
        NSWorkspace.shared.openApplication(at: URL(fileURLWithPath: app), configuration: NSWorkspace.OpenConfiguration())
    }
}
