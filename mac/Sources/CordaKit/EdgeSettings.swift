import Foundation

/// Lo que se regula deslizando el dedo por un borde del trackpad.
enum EdgeControl: String, Codable, CaseIterable {
    case none, volume, brightness, keyboard, tracks
    /// Hacia abajo baja la cuerda y hacia arriba la recoge.
    case line

    /// Subir y bajar la cuerda solo tiene sentido en los lados.
    static let sides = allCases, ends = allCases.filter { $0 != .line }
}

/// Lo que se hace con un doble toque en una esquina.
enum EdgeAction: String, Codable, CaseIterable {
    case none, mute, playPause, nextTrack, previousTrack, showLine, searchLine, missionControl, screenSaver, sleepScreen, lockScreen
}

enum Edge: String, Codable, CaseIterable { case left, right, top, bottom }

/// Los sitios donde cuenta un doble toque.
enum TapSpot: String, Codable, CaseIterable { case topLeft, topRight, bottomLeft, bottomRight, bottom }

struct EdgeSettings: Codable, Equatable {
    enum Width: String, Codable, CaseIterable { case narrow, normal, wide }
    enum Area: String, Codable, CaseIterable { case whole, threeQuarters, half }
    enum Haptics: String, Codable, CaseIterable { case off, light, medium, strong }

    var enabled = false
    var left = EdgeControl.brightness
    var right = EdgeControl.volume
    var top = EdgeControl.keyboard
    var bottom = EdgeControl.tracks
    /// Vacías de fábrica: con «Tocar para hacer clic», dos toques en una esquina también son un doble clic.
    var topLeft = EdgeAction.none
    var topRight = EdgeAction.none
    var bottomLeft = EdgeAction.none
    var bottomRight = EdgeAction.none
    var bottomTap = EdgeAction.none
    var width = Width.normal
    /// Qué parte de los lados cuenta, desde abajo.
    var area = Area.whole
    var haptics = Haptics.medium
    /// Ajuste fino siempre, sin mantener ⌥ ⇧.
    var fine = false
    /// Solo cuenta con fn o ⌥ pulsada.
    var needsKey = false
    var holdsPointer = true

    init() {}

    /// Lo que falte o no se entienda, porque lo guardó otra versión, queda como de fábrica.
    init(from decoder: Decoder) throws {
        self.init()
        let saved = try decoder.container(keyedBy: CodingKeys.self)
        func read<T: Decodable>(_ key: CodingKeys, _ value: inout T) {
            if let found = try? saved.decodeIfPresent(T.self, forKey: key) { value = found }
        }
        read(.enabled, &enabled)
        read(.left, &left); read(.right, &right); read(.top, &top); read(.bottom, &bottom)
        read(.topLeft, &topLeft); read(.topRight, &topRight); read(.bottomLeft, &bottomLeft); read(.bottomRight, &bottomRight)
        read(.bottomTap, &bottomTap)
        read(.width, &width); read(.area, &area); read(.haptics, &haptics)
        read(.fine, &fine); read(.needsKey, &needsKey); read(.holdsPointer, &holdsPointer)
    }

    func control(_ edge: Edge) -> EdgeControl {
        switch edge {
        case .left: return left
        case .right: return right
        case .top: return top
        case .bottom: return bottom
        }
    }

    func action(_ spot: TapSpot) -> EdgeAction {
        switch spot {
        case .topLeft: return topLeft
        case .topRight: return topRight
        case .bottomLeft: return bottomLeft
        case .bottomRight: return bottomRight
        case .bottom: return bottomTap
        }
    }
}
