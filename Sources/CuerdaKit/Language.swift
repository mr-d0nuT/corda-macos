import Foundation

/// Los idiomas de Cuerda. Sin elegir ninguno, el que prefiera el Mac.
enum Language: String, Codable {
    case spanish = "es", catalan = "ca"

    static var chosen: Language?
    static var current: Language { chosen ?? system }

    private static let system = Bundle.preferredLocalizations(from: ["es", "ca"]).first.flatMap(Language.init) ?? .spanish
}

/// Un texto en los dos idiomas. Van juntos para que no se quede uno sin traducir.
func t(_ spanish: String, _ catalan: String) -> String { Language.current == .catalan ? catalan : spanish }
