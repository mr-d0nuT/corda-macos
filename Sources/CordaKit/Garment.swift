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

    /// El archivo colgado o, en las imágenes, el que las contiene. Si lo han borrado, la copia de reserva.
    var file: URL? {
        get {
            guard let spare, let chosen, !FileManager.default.fileExists(atPath: chosen.path) else { return chosen }
            return spare
        }
        set { chosen = newValue }
    }
    private var chosen: URL?
    /// Copia de una captura que está en una carpeta del usuario: aunque la borre de allí, sigue colgada.
    var spare: URL?
    /// El archivo se ha movido o copiado a la carpeta de Corda. Sigue colgado al reiniciar.
    var kept = false
    /// Es una captura que solo está en la cuerda: al descolgarla, su archivo va a la papelera.
    var onlyHere = false
    /// De dónde vino, si lo que se movió fue el original.
    var origin: URL?
    /// Es una imagen, pero llegó como archivo y no como captura: cuelga como una hoja.
    var cameAsFile = false
    /// La primera página, cuando macOS sabe enseñarla.
    var preview: CGImage?
    /// Orden de llegada; lo pone la cuerda.
    var arrival = 0

    // Solo para imágenes
    /// Entera. Si se había aligerado, se vuelve a leer del archivo; nil si ya no está.
    var picture: CGImage? {
        get { whole ?? (small == nil ? nil : file.flatMap { try? Data(contentsOf: $0) }.flatMap(Pictures.decode)) }
        set { (whole, small) = (newValue, nil) }
    }
    private var whole: CGImage?
    private var small: CGImage?
    var isWhole: Bool { whole != nil }
    /// Para dibujarla en la cuerda, que no necesita tanto detalle.
    var look: CGImage? { whole ?? small }
    /// El archivo es una copia guardada por Corda, no una captura del usuario.
    var fileIsOwn = false
    var fingerprint = ""
    /// Nil si aún no se ha leído.
    var recognizedText: String?

    init(_ kind: GarmentKind, title: String = "", text: String = "") {
        self.kind = kind
        self.title = title
        self.text = text
    }

    static func == (a: Garment, b: Garment) -> Bool { a === b }

    var isPaper: Bool { kind == .file || cameAsFile }
    /// Lo que se ve en la hoja.
    var page: CGImage? { look ?? preview }

    /// Una captura entera ocupa decenas de megas en memoria. Se queda una pequeña mientras el archivo esté.
    func lighten() {
        guard let whole, hasFile, let small = Pictures.shrink(whole) else { return }
        (self.whole, self.small) = (nil, small)
    }

    var hasFile: Bool {
        guard let file else { return false }
        return FileManager.default.fileExists(atPath: file.path)
    }

    /// Todas las palabras tienen que aparecer, sin distinguir mayúsculas ni tildes.
    func matches(_ query: String) -> Bool {
        query.split(whereSeparator: \.isWhitespace).allSatisfy { word in
            [title, text, recognizedText ?? ""].contains {
                $0.range(of: word, options: [.caseInsensitive, .diacriticInsensitive]) != nil
            }
        }
    }
}
