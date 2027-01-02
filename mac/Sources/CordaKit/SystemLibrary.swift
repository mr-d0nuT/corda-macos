import Foundation

/// Funciones de macOS sin interfaz pública: no hay otra manera de leer el trackpad entero ni de
/// cambiar la luz de la pantalla y del teclado. Se buscan al usarlas; si una versión de macOS las
/// quita, aquello deja de estar disponible y lo demás sigue igual.
struct SystemLibrary {
    private let handle: UnsafeMutableRawPointer?

    init(_ name: String) {
        handle = dlopen("/System/Library/PrivateFrameworks/\(name).framework/\(name)", RTLD_NOW)
    }

    func function<T>(_ name: String, as type: T.Type) -> T? {
        guard let handle, let address = dlsym(handle, name) else { return nil }
        return unsafeBitCast(address, to: type)
    }
}
