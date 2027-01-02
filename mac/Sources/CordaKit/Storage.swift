import CoreGraphics
import Foundation

/// Lo que se elige en el menú.
struct Settings: Codable, Equatable {
    var hangPictures = true
    var hangNotes = true
    var hangLinks = true
    var hangFiles = true
    /// Las capturas no se quedan en el Escritorio: su archivo se guarda en la carpeta de Corda.
    var screenshotsOnlyHere = false
    /// Ya se ha preguntado si debe arrancar al iniciar sesión.
    var askedAboutLogin = false
    var checkUpdates = true
    var lastUpdateCheck: Date?
    /// Sin elegir, el del Mac.
    var language: Language?
    var edges = EdgeSettings()
    var gestures = CustomGestures()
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
        screenshotsOnlyHere = try saved.decodeIfPresent(Bool.self, forKey: .screenshotsOnlyHere) ?? screenshotsOnlyHere
        askedAboutLogin = try saved.decodeIfPresent(Bool.self, forKey: .askedAboutLogin) ?? askedAboutLogin
        checkUpdates = try saved.decodeIfPresent(Bool.self, forKey: .checkUpdates) ?? checkUpdates
        language = try? saved.decodeIfPresent(Language.self, forKey: .language)
        lastUpdateCheck = try saved.decodeIfPresent(Date.self, forKey: .lastUpdateCheck)
        edges = try saved.decodeIfPresent(EdgeSettings.self, forKey: .edges) ?? edges
        gestures = try saved.decodeIfPresent(CustomGestures.self, forKey: .gestures) ?? gestures
    }
}

/// Los ajustes y todo lo que cuelga, que sigue ahí al reiniciar.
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
        // Desde la 1.5.0
        var spare: URL?
        var onlyHere: Bool?
        var fingerprint: String?
        var recognizedText: String?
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
                   pinned: $0.pinned, kept: $0.kept, origin: $0.origin, cameAsFile: $0.cameAsFile,
                   spare: $0.spare, onlyHere: $0.onlyHere, fingerprint: $0.fingerprint, recognizedText: $0.recognizedText)
        }, to: hungFile)
    }

    /// Las imágenes se leen a la vez en todos los núcleos: con cientos colgadas, una detrás de otra tardaría.
    func loadHung() -> [Garment] {
        let records: [Record] = load(hungFile) ?? []
        // Las que se quedan enteras en memoria son las últimas en llegar.
        let recent = Set(records.indices.filter { records[$0].kind == .picture }.sorted { records[$0].hungAt > records[$1].hungAt }.prefix(Clothesline.wholePictures))
        var garments = [Garment?](repeating: nil, count: records.count)
        garments.withUnsafeMutableBufferPointer { slots in
            let slots = UncheckedSlots(slots: slots)
            DispatchQueue.concurrentPerform(iterations: records.count) { index in
                autoreleasepool { slots.slots[index] = garment(records[index], whole: recent.contains(index)) }
            }
        }
        return garments.compactMap { $0 }
    }

    /// Cada hilo escribe solo en su sitio.
    private struct UncheckedSlots: @unchecked Sendable { let slots: UnsafeMutableBufferPointer<Garment?> }

    private func garment(_ record: Record, whole: Bool) -> Garment? {
        let file = record.file.map { FormerName.current($0, in: folder) }, spare = record.spare.map { FormerName.current($0, in: folder) }
        let cameAsFile = record.cameAsFile ?? (record.kind == .picture && record.kept)   // la 1.0.0 no lo anotaba
        var picture: CGImage?
        if record.kind == .picture {
            picture = [file, spare].lazy.compactMap { $0 }.compactMap { try? Data(contentsOf: $0) }.compactMap(Pictures.decode).first
            // De una captura sin archivo no queda nada; a un archivo que ahora no está se le sigue guardando el sitio.
            if picture == nil && !cameAsFile { return nil }
        }
        let garment = Garment(record.kind == .picture && picture == nil ? .file : record.kind, title: record.title, text: record.text)
        garment.pinned = record.pinned
        garment.kept = record.kept
        garment.onlyHere = record.onlyHere ?? false
        garment.origin = record.origin
        garment.cameAsFile = cameAsFile && garment.kind == .picture
        garment.file = file
        garment.spare = spare
        garment.fileIsOwn = record.fileIsOwn
        garment.hungAt = record.hungAt
        garment.recognizedText = record.recognizedText
        if let picture {
            garment.picture = picture
            garment.fingerprint = record.fingerprint.flatMap { $0.isEmpty ? nil : $0 } ?? Pictures.fingerprint(picture)
            if !whole { garment.lighten() }
        }
        return garment
    }

    /// Borra las copias de sesiones anteriores que ya no cuelgan.
    func cleanCopies(keeping garments: [Garment], now: Date = Date()) {
        let inUse = Set(garments.flatMap { [$0.file, $0.spare] }.compactMap { $0?.lastPathComponent })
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
