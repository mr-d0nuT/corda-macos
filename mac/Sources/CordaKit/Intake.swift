import Foundation
import UniformTypeIdentifiers

/// Convierte lo que llega en prendas y decide si merece colgarse.
final class Intake {
    private let line: Clothesline
    private let settings: () -> Settings
    private let folder: URL
    private let vault: FileVault
    private var echoes = EchoFilter()

    /// Una prenda nueva, lista para colgar, y dónde si se ha elegido el sitio.
    var onArrival: (Garment, Clothesline.Spot?) -> Void = { _, _ in }

    /// - Parameters:
    ///   - folder: donde se guardan las imágenes que solo están en el portapapeles.
    ///   - vault: donde se guardan los archivos que se mueven o se copian a la cuerda.
    init(line: Clothesline, folder: URL, vault: FileVault, settings: @escaping () -> Settings) {
        self.line = line
        self.folder = folder
        self.vault = vault
        self.settings = settings
    }

    /// - Parameters:
    ///   - file: archivo del usuario, o nil si la imagen solo está en el portapapeles.
    ///   - asFile: se ha copiado el archivo, no es una captura.
    func picture(_ data: Data, file: URL? = nil, asFile: Bool = false) {
        guard settings().hangPictures, let image = Pictures.decode(data) else { return }
        let fingerprint = Pictures.fingerprint(image)
        let hanging = line.picture(withFingerprint: fingerprint)
        if echoes.isEcho(fingerprint, hanging: hanging != nil, newest: hanging != nil && hanging == line.newest) {
            // El archivo definitivo llega el último: la prenda pasa a apuntar a él.
            if let file, let hanging, hanging.fileIsOwn {
                attach(file, to: hanging, asFile: asFile)
                hanging.title = file.lastPathComponent
                line.edited()
            } else if let file, let hanging, hanging.file != file, !asFile, settings().screenshotsOnlyHere {
                _ = try? vault.trash(file)   // la misma captura otra vez: ya cuelga
            }
            return
        }

        let garment = Garment(.picture)
        garment.cameAsFile = asFile
        garment.picture = image
        garment.fingerprint = fingerprint
        if let file {
            attach(file, to: garment, asFile: asFile)
        } else {
            let copy = newCopy("png")
            if (try? data.write(to: copy, options: .atomic)) != nil {
                garment.file = copy
                garment.fileIsOwn = true
            }
        }
        garment.title = garment.file?.lastPathComponent ?? t("Imagen", "Imatge", "Image")
        onArrival(garment, nil)
    }

    /// Una captura en una carpeta del usuario se queda allí, con una copia por si la borra, o se muda a la de Corda.
    private func attach(_ file: URL, to garment: Garment, asFile: Bool) {
        let own = garment.fileIsOwn ? garment.file : nil
        garment.fileIsOwn = false
        if !asFile, settings().screenshotsOnlyHere, let moved = try? vault.keep(file, moving: true) {
            garment.file = moved
            garment.kept = true
            garment.onlyHere = true
            return
        }
        garment.file = file
        garment.spare = own
        guard own == nil, !asFile else { return }
        let copy = newCopy(file.pathExtension)
        // En el disco del Mac no ocupa más: macOS comparte el contenido entre las dos.
        if (try? FileManager.default.copyItem(at: file, to: copy)) != nil { garment.spare = copy }
    }

    private func newCopy(_ suffix: String) -> URL {
        try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        return folder.appendingPathComponent("captura_\(Self.stamp.string(from: Date())).\(suffix)")
    }

    func text(_ copied: String) {
        let text = copied.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !text.isEmpty, line.newest?.text != text else { return }
        if let address = Self.webAddress(text) {
            guard settings().hangLinks else { return }
            onArrival(Garment(.link, title: address.host ?? text, text: text), nil)
        } else {
            guard settings().hangNotes else { return }
            onArrival(Garment(.note, title: Self.firstLine(text), text: text), nil)
        }
    }

    /// Archivos copiados en el Finder. Cuelga un acceso directo a cada uno.
    func files(_ files: [URL]) {
        // Al revés, porque las nuevas entran por la izquierda: quedan en el orden en que venían.
        for file in files.prefix(Self.filesAtOnce).reversed() where line.garment(for: file) == nil {
            if let data = Self.pictureData(file), Pictures.decode(data) != nil {
                picture(data, file: file, asFile: true)
            } else if settings().hangFiles {
                onArrival(Self.garment(for: file), nil)
            }
        }
    }

    /// Qué se hace con un archivo al soltarlo en la cuerda.
    enum Drop { case shortcut, move, copy }

    /// Archivos soltados a mano: se cuelgan aunque estén desactivados en el menú.
    /// - Parameters:
    ///   - spot: dónde se han soltado.
    ///   - finish: recibe los que no se han podido mover o copiar.
    func drop(_ files: [URL], as way: Drop, at spot: Clothesline.Spot = .first, then finish: @escaping ([URL]) -> Void = { _ in }) {
        let vault = self.vault
        // Mover o copiar desde otro disco tarda: mientras, la cuerda sigue viva.
        DispatchQueue.global(qos: .userInitiated).async {
            let results = files.prefix(Self.filesAtOnce).map { file in
                (from: file, to: way == .shortcut ? file : try? vault.keep(file, moving: way == .move))
            }
            DispatchQueue.main.async {
                // Del último al primero, cada uno a la izquierda del anterior: quedan en el orden en que venían.
                var spot = spot
                for case let (from, to?) in results.reversed() {
                    if let hung = self.hangDropped(from, now: to, way, at: spot) { spot = .before(hung) }
                }
                finish(results.filter { $0.to == nil }.map(\.from))
            }
        }
    }

    /// - Returns: la prenda nueva, o nil si ya colgaba.
    private func hangDropped(_ from: URL, now file: URL, _ way: Drop, at spot: Clothesline.Spot) -> Garment? {
        // Si el original ya colgaba como acceso directo, esa misma prenda lo sigue.
        let known = way == .copy ? nil : line.garment(for: from)
        if known != nil && way == .shortcut { return nil }
        let garment = known ?? Self.garment(for: file)
        garment.file = file
        garment.title = file.lastPathComponent
        garment.kept = way != .shortcut || vault.contains(file)
        if way == .move && from != file { garment.origin = from }
        guard known == nil else {
            line.edited()
            return nil
        }
        onArrival(garment, spot)
        return garment
    }

    /// Las imágenes cuelgan a la vista; lo demás, con su primera página o su icono.
    private static func garment(for file: URL) -> Garment {
        guard let data = pictureData(file), let image = Pictures.decode(data) else {
            let garment = Garment(.file, title: file.lastPathComponent)
            garment.file = file
            return garment
        }
        let garment = Garment(.picture, title: file.lastPathComponent)
        garment.picture = image
        garment.cameAsFile = true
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
