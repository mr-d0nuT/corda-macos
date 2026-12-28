import Foundation

/// Un dedo sobre el trackpad. Milímetros desde la esquina inferior izquierda.
struct Touch: Equatable {
    var id: Int32
    var x, y: Double
    /// El largo de la huella. La palma y el canto de la mano la dejan mucho mayor que un dedo.
    var size = 8.0
}

/// Reconoce los gestos de los bordes. No sabe nada del trackpad ni de lo que hace cada gesto.
///
/// La regla es no estorbar: ante la duda, el dedo está moviendo el puntero. Un gesto solo cuenta si
/// empieza en la franja exterior, con un solo dedo, y avanza recto y pegado al borde. En cuanto algo
/// no cuadra se descarta, y no se vuelve a mirar hasta que se levantan todos los dedos.
struct EdgeGestures {
    enum Event: Equatable {
        /// Un dedo se ha apoyado en un borde. Aún puede no ser nada.
        case armed
        case began(Edge)
        /// Lo recorrido desde el aviso anterior. 1 es el lado entero, de esquina a esquina.
        case moved(Edge, Double)
        case ended(Edge)
        case swiped(Edge, forward: Bool)
        case doubleTapped(TapSpot)
    }

    var settings: EdgeSettings { didSet { if settings != oldValue { phase = .idle; lastTap = nil } } }
    let width, height: Double
    /// Lo que solo sabe el sistema: si se está escribiendo, hay un botón pulsado o falta la tecla pedida.
    var isBusy: () -> Bool = { false }

    private enum Phase {
        case idle
        case candidate(start: Touch, at: Double)
        case sliding(Edge, last: Touch, lostAt: Double?)
        /// No era para nosotros: se espera a que se levanten todos los dedos.
        case spent
    }

    private var phase = Phase.idle
    private var lastTap: (spot: TapSpot, at: Double)?
    private var lastFrame = 0.0
    /// Cuándo se dejó de mover el puntero.
    private var pointerUsedAt = -Double.infinity

    static let palm = 15.0
    /// Lo que hay que avanzar para que sea un gesto, y cuánto más a lo largo que a lo ancho.
    static let start = 4.0, straightness = 3.0
    static let swipe = 20.0, swipeTime = 0.8
    static let patience = 1.0
    static let tapTime = 0.22, doubleTapTime = 0.4
    static let corner = 14.0
    /// El trackpad pierde a veces el dedo un instante sin que se haya levantado.
    static let grace = 0.12
    static let pointerRest = 0.25

    init(settings: EdgeSettings, width: Double, height: Double) {
        self.settings = settings
        self.width = width
        self.height = height
    }

    var isSliding: Bool { if case .sliding = phase { return true } else { return false } }

    private var strip: Double {
        switch settings.width {
        case .narrow: return 3.5
        case .normal: return 5
        case .wide: return 8
        }
    }

    private var reach: Double {
        switch settings.area {
        case .whole: return height
        case .threeQuarters: return height * 0.75
        case .half: return height * 0.5
        }
    }

    /// Lo que hay del dedo al borde, hacia dentro.
    private func depth(_ touch: Touch, _ edge: Edge) -> Double {
        switch edge {
        case .left: return touch.x
        case .right: return width - touch.x
        case .top: return height - touch.y
        case .bottom: return touch.y
        }
    }

    private func isIn(_ touch: Touch, _ edge: Edge) -> Bool {
        guard depth(touch, edge) <= strip else { return false }
        return edge == .top || edge == .bottom || touch.y <= reach
    }

    private func spot(_ touch: Touch) -> TapSpot? {
        let near = touch.x <= Self.corner, far = touch.x >= width - Self.corner
        if touch.y >= height - Self.corner { return near ? .topLeft : far ? .topRight : nil }
        if touch.y <= Self.corner, near || far { return near ? .bottomLeft : .bottomRight }
        return touch.y <= strip ? .bottom : nil
    }

    private func matters(_ touch: Touch) -> Bool {
        if let spot = spot(touch), settings.action(spot) != .none { return true }
        return Edge.allCases.contains { settings.control($0) != .none && isIn(touch, $0) }
    }

    // MARK: Lectura

    /// - Parameter touches: los dedos apoyados ahora mismo.
    mutating func feed(_ touches: [Touch], at time: Double) -> [Event] {
        lastFrame = time
        guard settings.enabled else { phase = .idle; return [] }

        switch phase {
        case .idle:
            guard let touch = touches.first else { return [] }
            guard touches.count == 1, touch.size < Self.palm, matters(touch), time - pointerUsedAt > Self.pointerRest else {
                phase = .spent
                return []
            }
            phase = .candidate(start: touch, at: time)
            return [.armed]

        case .candidate(let start, let began):
            guard let touch = touches.first else {
                phase = .idle
                return tapped(start, began, time)
            }
            guard touches.count == 1, touch.id == start.id, touch.size < Self.palm else { phase = .spent; return [] }
            return follow(touch, from: start, since: began, at: time)

        case .sliding(let edge, let last, let lostAt):
            guard let touch = touches.first else {
                if let lostAt, time - lostAt > Self.grace { return finish(edge, .idle) }
                phase = .sliding(edge, last: last, lostAt: lostAt ?? time)
                return []
            }
            let step = edge == .left || edge == .right ? touch.y - last.y : touch.x - last.x
            // Otro dedo, la palma, irse hacia dentro o un salto que un dedo no da: se acabó.
            guard touches.count == 1, touch.size < Self.palm, depth(touch, edge) < strip + 9, abs(step) < 25 else { return finish(edge, .spent) }
            phase = .sliding(edge, last: touch, lostAt: nil)
            return step == 0 ? [] : [.moved(edge, step / length(edge))]

        case .spent:
            if touches.isEmpty {
                phase = .idle
                pointerUsedAt = time
            }
            return []
        }
    }

    /// Cierra el gesto si el dedo se ha levantado o el trackpad ha dejado de contar.
    mutating func expire(at time: Double) -> [Event] {
        guard case .sliding(let edge, _, let lostAt) = phase else { return [] }
        if let lostAt, time - lostAt > Self.grace { return finish(edge, .idle) }
        return time - lastFrame > 1.5 ? finish(edge, .idle) : []
    }

    private mutating func finish(_ edge: Edge, _ next: Phase) -> [Event] {
        phase = next
        return [.ended(edge)]
    }

    private func length(_ edge: Edge) -> Double {
        // Al dedo le cuesta llegar a la esquina misma: el recorrido completo termina un poco antes.
        (edge == .left || edge == .right ? reach : width) - 10
    }

    private mutating func follow(_ touch: Touch, from start: Touch, since began: Double, at time: Double) -> [Event] {
        let dx = touch.x - start.x, dy = touch.y - start.y
        let travelled = max(abs(dx), abs(dy))
        guard travelled >= Self.start else {
            // Un dedo que descansa en el borde no está esperando para deslizarse.
            if time - began > Self.patience { phase = .spent }
            return []
        }
        let upright = abs(dy) > abs(dx)
        let along = upright ? dy : dx, across = upright ? dx : dy
        let edges: [Edge] = upright ? [.left, .right] : [.top, .bottom]
        guard abs(along) >= Self.straightness * abs(across),
              let edge = edges.first(where: { settings.control($0) != .none && isIn(start, $0) }),
              depth(touch, edge) <= strip + 1.5, !isBusy() else {
            phase = .spent
            return []
        }
        guard settings.control(edge) == .tracks else {
            phase = .sliding(edge, last: touch, lostAt: nil)
            return [.began(edge)]
        }
        if time - began > Self.swipeTime { phase = .spent; return [] }
        guard abs(along) >= Self.swipe else { return [] }
        phase = .spent
        return [.swiped(edge, forward: along > 0)]
    }

    private mutating func tapped(_ start: Touch, _ began: Double, _ time: Double) -> [Event] {
        guard time - began <= Self.tapTime, let spot = spot(start), settings.action(spot) != .none, !isBusy() else {
            lastTap = nil
            return []
        }
        if let lastTap, lastTap.spot == spot, began - lastTap.at <= Self.doubleTapTime {
            self.lastTap = nil
            return [.doubleTapped(spot)]
        }
        lastTap = (spot, time)
        return []
    }
}
