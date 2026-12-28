import Foundation

/// Vigila la carpeta donde macOS guarda las capturas, que suele ser el Escritorio.
final class ScreenshotInbox {
    private static let extensions: Set<String> = ["png", "jpg", "jpeg", "heic", "tiff"]
    private static let mark = "com.apple.metadata:kMDItemIsScreenCapture"

    private let folder: URL
    private var known: Set<String> = []
    private var watcher: DispatchSourceFileSystemObject?

    /// Archivo y contenido de una captura ya escrita del todo.
    var onScreenshot: (URL, Data) -> Void = { _, _ in }

    init(folder: URL) { self.folder = folder }

    /// La que se elige en las opciones de la app Captura de Pantalla.
    static func systemFolder() -> URL {
        let chosen = UserDefaults(suiteName: "com.apple.screencapture")?.string(forKey: "location") ?? "~/Desktop"
        return URL(fileURLWithPath: (chosen as NSString).expandingTildeInPath, isDirectory: true)
    }

    func start() {
        known = names()
        let descriptor = open(folder.path, O_EVTONLY)
        guard descriptor >= 0 else { return }   // sin permiso para ver la carpeta
        let watcher = DispatchSource.makeFileSystemObjectSource(fileDescriptor: descriptor, eventMask: .write, queue: .main)
        watcher.setEventHandler { [weak self] in self?.look() }
        watcher.setCancelHandler { close(descriptor) }
        watcher.resume()
        self.watcher = watcher
    }

    func stop() {
        watcher?.cancel()
        watcher = nil
    }

    private func names() -> Set<String> {
        Set((try? FileManager.default.contentsOfDirectory(atPath: folder.path)) ?? [])
    }

    private func look() {
        let now = names()
        for name in now.subtracting(known).sorted() where !name.hasPrefix(".") {
            let file = folder.appendingPathComponent(name)
            if Self.extensions.contains(file.pathExtension.lowercased()) { receive(file, attempt: 1) }
        }
        known = now
    }

    /// En el Escritorio aparecen muchas cosas: solo interesa lo que macOS marca como captura
    /// y es reciente. El archivo puede tardar un poco en estar completo.
    private func receive(_ file: URL, attempt: Int) {
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.12 * Double(attempt)) { [weak self] in
            guard let self else { return }
            if Self.isScreenshot(file), let data = try? Data(contentsOf: file), Pictures.decode(data) != nil {
                onScreenshot(file, data)
            } else if attempt < 6 {
                receive(file, attempt: attempt + 1)
            }
        }
    }

    static func isScreenshot(_ file: URL) -> Bool {
        guard getxattr(file.path, mark, nil, 0, 0, 0) > 0,
              let created = try? file.resourceValues(forKeys: [.creationDateKey]).creationDate else { return false }
        return Date().timeIntervalSince(created) < 60
    }
}
