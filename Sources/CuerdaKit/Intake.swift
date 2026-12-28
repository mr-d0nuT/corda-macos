import Foundation

/// Convierte lo que llega en prendas y decide si merece colgarse.
final class Intake {
    private let line: Clothesline
    private let settings: () -> Settings
    private let folder: URL
    private var echoes = EchoFilter()

    /// Una prenda nueva, lista para colgar.
    var onArrival: (Garment) -> Void = { _ in }

    /// - Parameter folder: donde se guardan las imágenes que solo están en el portapapeles.
    init(line: Clothesline, folder: URL, settings: @escaping () -> Settings) {
        self.line = line
        self.folder = folder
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
