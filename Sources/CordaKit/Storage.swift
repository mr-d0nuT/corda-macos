import Foundation

/// Lo que se elige en el menú.
struct Settings: Codable, Equatable {
    var hangPictures = true
    var hangNotes = true
    var hangLinks = true
    var hangFiles = true
    /// Ya se ha preguntado si debe arrancar al iniciar sesión.
    var askedAboutLogin = false
    var checkUpdates = true
    var lastUpdateCheck: Date?
    /// Sin elegir, el del Mac.
    var language: Language?
    var edges = EdgeSettings()
}

extension Settings {
    /// Lo que falte en el archivo, porque lo guardó una versión anterior, queda como de fábrica.
    init(from decoder: Decoder) throws {
        self.init()
        let saved = try decoder.container(keyedBy: CodingKeys.self)
        hangPictures = try saved.decodeIfPresent(Bool.self, forKey: .hangPictures) ?? hangPictures
        hangNotes = try saved.decodeIfPresent(Bool.self, forKey: .hangNotes) ?? hangNotes
        hangLinks = try saved.decodeIfPresent(Bool.self, forKey: .hangLinks) ?? hangLinks
        hangFiles = try saved.decodeIfPresent(Bool.self, forKey: .hangFiles) ?? hangFiles
        askedAboutLogin = try saved.decodeIfPresent(Bool.self, forKey: .askedAboutLogin) ?? askedAboutLogin
        checkUpdates = try saved.decodeIfPresent(Bool.self, forKey: .checkUpdates) ?? checkUpdates
        language = try? saved.decodeIfPresent(Language.self, forKey: .language)
        lastUpdateCheck = try saved.decodeIfPresent(Date.self, forKey: .lastUpdateCheck)
        edges = try saved.decodeIfPresent(EdgeSettings.self, forKey: .edges) ?? edges
    }
}

/// Ajustes y prendas que duran: lo fijado y los archivos guardados en Corda. Lo demás desaparece al salir.
final class Storage {
    private struct Record: Codable {
        var kind: GarmentKind
        var title: String
        var text: String
        var file: URL?
        var fileIsOwn: Bool
        var hungAt: Date
        var pinned: Bool
        var kept: Bool
        var origin: URL?
        var cameAsFile: Bool?
    }

    private let folder: URL
    let copies: URL
    let vault: FileVault
    private var settingsFile: URL { folder.appendingPathComponent("ajustes.json") }
    private var hungFile: URL { folder.appendingPathComponent("colgadas.json") }

    init(folder: URL) {
        self.folder = folder
        copies = folder.appendingPathComponent("Copias", isDirectory: true)
        vault = FileVault(folder: folder.appendingPathComponent("Archivos", isDirectory: true))
        try? FileManager.default.createDirectory(at: copies, withIntermediateDirectories: true)
    }

    static func forThisUser() -> Storage {
        let support = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        return inside(support)
    }

    static func inside(_ support: URL) -> Storage {
        let (folder, moved) = FormerName.adoptFolder(in: support)
        let storage = Storage(folder: folder)
        if moved {
            // Con el cambio de nombre macOS puede haber olvidado el arranque al iniciar sesión.
            var settings = storage.loadSettings()
            settings.askedAboutLogin = false
            storage.save(settings)
        }
        return storage
    }

    func loadSettings() -> Settings { load(settingsFile) ?? Settings() }
    func save(_ settings: Settings) { write(settings, to: settingsFile) }

    func saveHung(_ garments: [Garment]) {
        write(garments.map {
            Record(kind: $0.kind, title: $0.title, text: $0.text, file: $0.file, fileIsOwn: $0.fileIsOwn, hungAt: $0.hungAt,
                   pinned: $0.pinned, kept: $0.kept, origin: $0.origin, cameAsFile: $0.cameAsFile)
        }, to: hungFile)
    }

    func loadHung() -> [Garment] {
        let records: [Record] = load(hungFile) ?? []
        var pictures = 0
        return records.compactMap { record in
            let garment = Garment(record.kind, title: record.title, text: record.text)
            garment.pinned = record.pinned
            garment.kept = record.kept
            garment.origin = record.origin
            garment.cameAsFile = record.cameAsFile ?? (record.kind == .picture && record.kept)   // la 1.0.0 no lo anotaba
            garment.file = record.file.map { FormerName.current($0, in: folder) }
            garment.fileIsOwn = record.fileIsOwn
            garment.hungAt = record.hungAt
            if record.kind == .picture {
                guard let file = garment.file, let data = try? Data(contentsOf: file),
                      let picture = Pictures.decode(data) else { return nil }
                garment.picture = picture
                garment.fingerprint = Pictures.fingerprint(picture)
                pictures += 1
                if pictures > Clothesline.wholePictures { garment.lighten() }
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
