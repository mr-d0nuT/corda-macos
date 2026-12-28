import CoreGraphics
import Foundation

enum GarmentKind: String, Codable {
    case picture, note, link
}

/// Una prenda: cada cosa que cuelga de la cuerda.
final class Garment: Equatable {
    let kind: GarmentKind
    var title: String
    var text: String
    var hungAt = Date()
    var pinned = false

    // Solo para imágenes
    var picture: CGImage?
    var file: URL?
    /// El archivo es una copia guardada por Cuerda, no una captura del usuario.
    var fileIsOwn = false
    var fingerprint = ""
    var recognizedText = ""

    init(_ kind: GarmentKind, title: String = "", text: String = "") {
        self.kind = kind
        self.title = title
        self.text = text
    }

    static func == (a: Garment, b: Garment) -> Bool { a === b }

    var hasFile: Bool {
        guard let file else { return false }
        return FileManager.default.fileExists(atPath: file.path)
    }

    /// Todas las palabras tienen que aparecer, sin distinguir mayúsculas ni tildes.
    func matches(_ query: String) -> Bool {
        query.split(whereSeparator: \.isWhitespace).allSatisfy { word in
            [title, text, recognizedText].contains {
                $0.range(of: word, options: [.caseInsensitive, .diacriticInsensitive]) != nil
            }
        }
    }
}
