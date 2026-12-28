import ServiceManagement

/// Arrancar al iniciar sesión. Es el mismo interruptor que aparece en Ajustes del Sistema,
/// en General › Ítems de inicio.
enum LoginItem {
    static var enabled: Bool { SMAppService.mainApp.status == .enabled }

    static func set(_ enabled: Bool) throws {
        if enabled {
            try SMAppService.mainApp.register()
        } else {
            try SMAppService.mainApp.unregister()
        }
    }
}
