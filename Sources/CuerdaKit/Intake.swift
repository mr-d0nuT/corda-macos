import Foundation
import UniformTypeIdentifiers

/// Convierte lo que llega en prendas y decide si merece colgarse.
final class Intake {
    private let line: Clothesline
    private let settings: () -> Settings
    private let folder: URL
    private let vault: FileVault
    private var echoes = EchoFilter()

    /// Una prenda nueva, lista para colgar.
    var onArrival: (Garment) -> Void = { _ in }

    /// - Parameters:
    ///   - folder: donde se guardan las imágenes que solo están en el portapapeles.
    ///   - vault: donde se guardan los archivos que se mueven o se copian a la cuerda.
    init(line: Clothesline, folder: URL, vault: FileVault, settings: @escaping () -> Settings) {
        self.line = line
        self.folder = folder
        self.vault = vault
        self.settings = settings
    }

    /// - Parameter file: archivo del usuario, o nil si la imagen solo está en el portapapeles.
    func picture(_ data: Data, file: URL? = nil) {
        guard settings().hangPictures, let image = Pictures.decode(data) else { return }
        let fingerprint = Pictures.fingerprint(image)
        let hanging = line.picture(withFingerprint: fingerprint)
        if echoes.isEcho(fingerprint, hanging: hanging != nil, newest: hanging != nil && hanging == line.newest) {
            // El archivo definitivo llega el último: la prenda pasa a apuntar a él.
            if let file, let hanging, hanging.fileIsOwn {
                hanging.file = file
                hanging.fileIsOwn = false
                hanging.title = file.lastPathComponent
            }
            return
        }

        let garment = Garment(.picture)
        garment.picture = image
        garment.fingerprint = fingerprint
        if let file {
            garment.file = file
        } else {
            let copy = folder.appendingPathComponent("captura_\(Self.stamp.string(from: Date())).png")
            try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
            if (try? data.write(to: copy, options: .atomic)) != nil {
                garment.file = copy
                garment.fileIsOwn = true
            }
        }
        garment.title = garment.file?.lastPathComponent ?? "Imagen"
        onArrival(garment)
    }

    func text(_ copied: String) {
        let text = copied.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !text.isEmpty, line.newest?.text != text else { return }
        if let address = Self.webAddress(text) {
            guard settings().hangLinks else { return }
            onArrival(Garment(.link, title: address.host ?? text, text: text))
        } else {
            guard settings().hangNotes else { return }
            onArrival(Garment(.note, title: Self.firstLine(text), text: text))
        }
    }

    /// Archivos copiados en el Finder. Cuelga un acceso directo a cada uno.
    func files(_ files: [URL]) {
        // Al revés, porque las nuevas entran por la izquierda: quedan en el orden en que venían.
        for file in files.prefix(Self.filesAtOnce).reversed() where line.garment(for: file) == nil {
            if let data = Self.pictureData(file), Pictures.decode(data) != nil {
                picture(data, file: file)
            } else if settings().hangFiles {
                onArrival(Self.garment(for: file))
            }
        }
    }

    /// Qué se hace con un archivo al soltarlo en la cuerda.
    enum Drop { case shortcut, move, copy }

    /// Archivos soltados a mano: se cuelgan aunque estén desactivados en el menú.
    /// - Parameter finish: recibe los que no se han podido mover o copiar.
    func drop(_ files: [URL], as way: Drop, then finish: @escaping ([URL]) -> Void = { _ in }) {
        let vault = self.vault
        // Mover o copiar desde otro disco tarda: mientras, la cuerda sigue viva.
        DispatchQueue.global(qos: .userInitiated).async {
            let results = files.prefix(Self.filesAtOnce).map { file in
                (from: file, to: way == .shortcut ? file : try? vault.keep(file, moving: way == .move))
            }
            DispatchQueue.main.async {
                for case let (from, to?) in results.reversed() { self.hangDropped(from, now: to, way) }
                finish(results.filter { $0.to == nil }.map(\.from))
            }
        }
    }

    private func hangDropped(_ from: URL, now file: URL, _ way: Drop) {
        // Si el original ya colgaba como acceso directo, esa misma prenda lo sigue.
        let known = way == .copy ? nil : line.garment(for: from)
        if known != nil && way == .shortcut { return }
        let garment = known ?? Self.garment(for: file)
        garment.file = file
        garment.title = file.lastPathComponent
        garment.kept = way != .shortcut || vault.contains(file)
        if way == .move && from != file { garment.origin = from }
        if known == nil { onArrival(garment) } else { line.edited() }
    }

    /// Las imágenes cuelgan a la vista; lo demás, con su icono y su nombre.
    private static func garment(for file: URL) -> Garment {
        guard let data = pictureData(file), let image = Pictures.decode(data) else {
            let garment = Garment(.file, title: file.lastPathComponent)
            garment.file = file
            return garment
        }
        let garment = Garment(.picture, title: file.lastPathComponent)
        garment.picture = image
        garment.fingerprint = Pictures.fingerprint(image)
        garment.file = file
        return garment
    }

    /// Copiar una carpeta entera de archivos no debe vaciar la cuerda.
    static let filesAtOnce = 6
    private static let largestPicture = 60_000_000

    /// Contenido del archivo si es una imagen que ya está en el Mac y no es enorme.
    private static func pictureData(_ file: URL) -> Data? {
        let keys: Set<URLResourceKey> = [.contentTypeKey, .fileSizeKey, .ubiquitousItemDownloadingStatusKey]
        guard let about = try? file.resourceValues(forKeys: keys), about.contentType?.conforms(to: .image) == true,
              (about.fileSize ?? 0) <= largestPicture, about.ubiquitousItemDownloadingStatus != .notDownloaded else { return nil }
        return try? Data(contentsOf: file)
    }

    static func webAddress(_ text: String) -> URL? {
        guard !text.contains(where: \.isWhitespace), let url = URL(string: text), url.host?.isEmpty == false,
              ["http", "https"].contains(url.scheme?.lowercased()) else { return nil }
        return url
    }

    static func firstLine(_ text: String) -> String {
        let line = text.trimmingCharacters(in: .whitespacesAndNewlines).split(separator: "\n").first ?? ""
        return String(line.prefix(60)).trimmingCharacters(in: .whitespaces)
    }

    private static let stamp: DateFormatter = {
        let format = DateFormatter()
        format.locale = Locale(identifier: "en_US_POSIX")
        format.dateFormat = "yyyyMMdd_HHmmss_SSS"
        return format
    }()
}
