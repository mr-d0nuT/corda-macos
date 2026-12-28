import AppKit
import Carbon.HIToolbox

/// Atajos que funcionan en cualquier aplicación, sin pedir permiso de accesibilidad.
@MainActor
final class HotKeys {
    private static let signature: OSType = 0x43524441   // "CRDA"
    private static var actions: [UInt32: () -> Void] = [:]
    private static var handler: EventHandlerRef?

    /// Registra ⌃⌥ más la tecla indicada.
    /// - Returns: false si otra aplicación ya lo usa.
    static func add(_ key: Int, _ action: @escaping () -> Void) -> Bool {
        install()
        let id = UInt32(actions.count + 1)
        var reference: EventHotKeyRef?
        let status = RegisterEventHotKey(UInt32(key), UInt32(controlKey | optionKey), EventHotKeyID(signature: signature, id: id),
                                         GetApplicationEventTarget(), 0, &reference)
        guard status == noErr else { return false }
        actions[id] = action
        return true
    }

    private static func install() {
        guard handler == nil else { return }
        var kind = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
        InstallEventHandler(GetApplicationEventTarget(), { _, event, _ in
            var id = EventHotKeyID()
            GetEventParameter(event, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID), nil,
                              MemoryLayout<EventHotKeyID>.size, nil, &id)
            let number = id.id
            MainActor.assumeIsolated { HotKeys.actions[number]?() }
            return noErr
        }, 1, &kind, nil, &handler)
    }
}
