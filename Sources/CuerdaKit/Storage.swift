import Foundation

/// Lo que se elige en el menú.
struct Settings: Codable, Equatable {
    var hangPictures = true
    var hangNotes = true
    var hangLinks = true
    /// Ya se ha preguntado si debe arrancar al iniciar sesión.
    var askedAboutLogin = false
}

/// Ajustes y prendas fijadas. Lo que no se fija no se guarda: desaparece al salir.
final class Storage {
    private struct PinnedRecord: Codable {
        var kind: GarmentKind
        var title: String
        var text: String
        var file: URL?
        var fileIsOwn: Bool
        var hungAt: Date
    }

    private let folder: URL
    let copies: URL
    private var settingsFile: URL { folder.appendingPathComponent("ajustes.json") }
    private var pinnedFile: URL { folder.appendingPathComponent("fijadas.json") }

    init(folder: URL) {
        self.folder = folder
        copies = folder.appendingPathComponent("Copias", isDirectory: true)
        try? FileManager.default.createDirectory(at: copies, withIntermediateDirectories: true)
    }

    static func forThisUser() -> Storage {
        let support = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        return Storage(folder: support.appendingPathComponent("Cuerda", isDirectory: true))
    }

    func loadSettings() -> Settings { load(settingsFile) ?? Settings() }
    func save(_ settings: Settings) { write(settings, to: settingsFile) }

    func savePinned(_ garments: [Garment]) {
        write(garments.map {
            PinnedRecord(kind: $0.kind, title: $0.title, text: $0.text, file: $0.file, fileIsOwn: $0.fileIsOwn, hungAt: $0.hungAt)
        }, to: pinnedFile)
    }

    func loadPinned() -> [Garment] {
        let records: [PinnedRecord] = load(pinnedFile) ?? []
        return records.compactMap { record in
            let garment = Garment(record.kind, title: record.title, text: record.text)
            garment.pinned = true
            garment.file = record.file
            garment.fileIsOwn = record.fileIsOwn
            garment.hungAt = record.hungAt
            if record.kind == .picture {
                guard let file = record.file, let data = try? Data(contentsOf: file),
                      let picture = Pictures.decode(data) else { return nil }
                garment.picture = picture
                garment.fingerprint = Pictures.fingerprint(picture)
            }
            return garment
        }
    }

    /// Borra las copias de sesiones anteriores que ya no cuelgan.
    func cleanCopies(keeping garments: [Garment], now: Date = Date()) {
        let inUse = Set(garments.compactMap { $0.file?.lastPathComponent })
        let files = (try? FileManager.default.contentsOfDirectory(at: copies, includingPropertiesForKeys: [.contentModificationDateKey])) ?? []
        for file in files where file.lastPathComponent.hasPrefix("captura_") && !inUse.contains(file.lastPathComponent) {
            guard let date = try? file.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate,
                  now.timeIntervalSince(date) > 24 * 3600 else { continue }
            try? FileManager.default.removeItem(at: file)
        }
    }

    private func load<T: Decodable>(_ file: URL) -> T? {
        guard let data = try? Data(contentsOf: file) else { return nil }
        return try? JSONDecoder().decode(T.self, from: data)   // archivo dañado: se empieza de cero
    }

    private func write<T: Encodable>(_ value: T, to file: URL) {
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.prettyPrinted, .sortedKeys]
        try? encoder.encode(value).write(to: file, options: .atomic)
    }
}
