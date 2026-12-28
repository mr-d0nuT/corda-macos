import CoreGraphics
import Foundation

enum GarmentKind: String, Codable {
    case picture, note, link, file
}

/// Una prenda: cada cosa que cuelga de la cuerda.
final class Garment: Equatable {
    let kind: GarmentKind
    var title: String
    var text: String
    var hungAt = Date()
    var pinned = false

    /// El archivo colgado o, en las imágenes, el que las contiene.
    var file: URL?
    /// El archivo se ha movido o copiado a la carpeta de Cuerda. Sigue colgado al reiniciar.
    var kept = false
    /// De dónde vino, si lo que se movió fue el original.
    var origin: URL?
    /// Orden de llegada; lo pone la cuerda.
    var arrival = 0

    // Solo para imágenes
    var picture: CGImage?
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
