import Foundation

/// Los idiomas de Corda. Sin elegir ninguno, el que prefiera el Mac; si no es ninguno de estos, inglés.
enum Language: String, Codable, CaseIterable {
    case english = "en", spanish = "es", catalan = "ca"

    static var chosen: Language?
    static var current: Language { chosen ?? system }

    private static let system = Bundle.preferredLocalizations(from: allCases.map(\.rawValue)).first.flatMap(Language.init) ?? .english

    /// Su nombre, en el propio idioma.
    var name: String {
        switch self {
        case .english: return "English"
        case .spanish: return "Castellano"
        case .catalan: return "Català"
        }
    }
}

/// Un texto en los tres idiomas. Van juntos para que no se quede ninguno sin traducir.
func t(_ spanish: String, _ catalan: String, _ english: String) -> String {
    switch Language.current {
    case .spanish: return spanish
    case .catalan: return catalan
    case .english: return english
    }
}
