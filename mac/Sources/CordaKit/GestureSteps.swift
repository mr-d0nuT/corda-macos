import Foundation

/// Una parte de un gesto: lo que pasa desde que se apoyan los dedos hasta que se levantan todos.
struct GestureStep: Hashable {
    enum Direction: String, CaseIterable { case up = "U", down = "D", left = "L", right = "R" }

    enum Move: Hashable {
        case tap, hold
        case path([Direction])
        case circle(clockwise: Bool)
        case pinch, spread
        /// Con un solo dedo. Va siempre solo, sin encadenar.
        case symbol(Symbol)
    }

    var fingers: Int
    var move: Move
}

/// En el archivo de ajustes ocupa una palabra: «4:tap», «3:DR».
extension GestureStep: Codable {
    var code: String {
        switch move {
        case .tap: return "\(fingers):tap"
        case .hold: return "\(fingers):hold"
        case .path(let path): return "\(fingers):" + path.map(\.rawValue).joined()
        case .circle(let clockwise): return "\(fingers):" + (clockwise ? "cw" : "ccw")
        case .pinch: return "\(fingers):pinch"
        case .spread: return "\(fingers):spread"
        case .symbol(let symbol): return "\(fingers):\(symbol.rawValue)"
        }
    }

    init?(code: String) {
        let parts = code.split(separator: ":")
        guard parts.count == 2, let fingers = Int(parts[0]), StepReader.fingers.contains(fingers) else { return nil }
        self.fingers = fingers
        guard fingers > 1 else {
            guard let symbol = Symbol(rawValue: String(parts[1])) else { return nil }
            move = .symbol(symbol)
            return
        }
        switch parts[1] {
        case "tap": move = .tap
        case "hold": move = .hold
        case "cw": move = .circle(clockwise: true)
        case "ccw": move = .circle(clockwise: false)
        case "pinch": move = .pinch
        case "spread": move = .spread
        default:
            let path = parts[1].compactMap { Direction(rawValue: String($0)) }
            guard path.count == parts[1].count else { return nil }
            move = .path(path)
        }
    }

    init(from decoder: Decoder) throws {
        let saved = try decoder.singleValueContainer()
        guard let step = GestureStep(code: try saved.decode(String.self)) else {
            throw DecodingError.dataCorruptedError(in: saved, debugDescription: "gesto desconocido")
        }
        self = step
    }

    func encode(to encoder: Encoder) throws {
        var container = encoder.singleValueContainer()
        try container.encode(code)
    }
}

/// Convierte los dedos en pasos. No sabe qué hace cada gesto.
///
/// Con uno se mueve el puntero: solo cuentan los dibujos de `Symbol`, hechos de una vez. Con dos se desplaza, se amplía y se hace clic derecho:
/// solo se miran si hay algún gesto que los use, tienen que ser rápidos y han de ir encadenados
/// (`isEveryday`). Con tres o más no hay esas dudas.
struct StepReader {
    enum Event: Equatable {
        /// Se ha apoyado algún dedo.
        case began
        case step(GestureStep)
        /// Se está usando el Mac con normalidad.
        case other
        /// Con dedos bastantes, pero no se entiende.
        case unclear
        /// Con un dedo, algo que no es ningún dibujo conocido.
        case scribble
    }

    static let fingers = 1...5
    static let tapTime = 0.35, holdTime = 0.6
    /// Milímetros. Hasta `still` los dedos no se han movido.
    static let still = 6.0, stretch = 7.0
    /// Lo que se espera a que se apoyen todos los dedos antes de dar por hecho que no es un gesto.
    static let landing = 0.12
    /// Con dos dedos, más tiempo es estar desplazándose.
    static let quick = 1.5
    /// Un dibujo: lo que puede durar, lo que se puede parar el dedo y lo que se puede tardar en hacer la segunda raya de una cruz.
    static let drawing = 0.25...2.6, rest = 0.25, between = 0.45
    /// Lo que puede durar cada raya de una cruz.
    static let line = 0.6
    /// Más que en los bordes: aquí también se apoya el pulgar, que es ancho.
    static let palm = 24.0

    /// Lo que solo sabe el sistema: si se está escribiendo o hay un botón pulsado.
    var isBusy: () -> Bool = { false }

    /// Los dedos a partir de los que se mira: uno, dos o tres.
    var fewest = 3

    /// Nunca más de tres: los de una mano no se apoyan todos a la vez.
    static func fewest(for gestures: [[GestureStep]]) -> Int { min(3, gestures.joined().map(\.fingers).min() ?? 3) }

    /// Lo que se hace con dos dedos a todas horas, y saltaría sin querer: un solo paso, o varios sin
    /// ningún toque, pausa ni círculo, que es desplazarse y ampliar.
    static func isEveryday(_ steps: [GestureStep]) -> Bool {
        guard steps.allSatisfy({ $0.fingers == 2 }) else { return false }
        return steps.count < 2 || !steps.contains {
            switch $0.move {
            case .tap, .hold, .circle, .symbol: return true
            case .path, .pinch, .spread: return false
            }
        }
    }

    private struct Contact {
        var startedAt: Double
        var fingers = 0
        var spoiled = false
        var said = false
        var last: [Touch] = []
        var landed: [Int32: (x: Double, y: Double)] = [:]
        /// El camino del conjunto, sumando lo que avanzan los dedos que siguen apoyados: así no salta
        /// cuando se apoya o se levanta uno.
        var place = (x: 0.0, y: 0.0)
        var path = [(x: 0.0, y: 0.0)]
        /// Cuánto se han separado (o juntado) los dedos.
        var opened = 0.0
        var farthest = 0.0
        /// Dónde se apoyó el primero, cuándo avanzó por última vez y lo más que ha estado parado.
        var origin = (x: 0.0, y: 0.0)
        var movedAt: Double
        var rested = 0.0
        /// Se estaba arrastrando algo o escribiendo.
        var busy = false

        init(at time: Double) { (startedAt, movedAt) = (time, time) }
    }

    private var contact: Contact?
    /// La primera raya de una cruz.
    private var line: (stroke: Stroke, endedAt: Double)?

    init() {}

    mutating func feed(_ touches: [Touch], at time: Double) -> [Event] {
        guard var now = contact else {
            guard !touches.isEmpty else { return [] }
            var fresh = Contact(at: time)
            fresh.origin = (touches[0].x, touches[0].y)
            follow(&fresh, touches, at: time)
            contact = fresh
            return [.began]
        }
        guard !touches.isEmpty else {
            contact = nil
            if now.fingers == 1, now.said, fewest == 1 { return draw(now, at: time) }
            line = nil
            guard now.fingers >= max(fewest, 2), now.fingers > 2 || !now.said else { return now.said ? [] : [.other] }
            guard !now.spoiled, !isBusy(), let move = Self.understand(now, lasting: time - now.startedAt) else { return [.unclear] }
            return [.step(GestureStep(fingers: now.fingers, move: move))]
        }
        follow(&now, touches, at: time)
        defer { contact = now }
        guard !now.said else { return [] }
        if now.fingers < max(fewest, 2), time - now.startedAt > Self.landing {
            now.said = true
            return [.other]
        }
        if now.fingers == 2, time - now.startedAt > Self.quick {
            now.said = true
            return [.unclear]
        }
        return []
    }

    /// Un dedo solo: un dibujo de un trazo, o una de las dos rayas de una cruz.
    private mutating func draw(_ now: Contact, at time: Double) -> [Event] {
        let before = line, lasted = time - now.startedAt
        line = nil
        guard !now.spoiled, !now.busy, max(now.rested, time - now.movedAt) < Self.rest, Self.drawing.upperBound >= lasted, !isBusy() else { return [] }
        let stroke = Stroke(now.path.map { (now.origin.x + $0.x, now.origin.y + $0.y) })
        if lasted <= Self.line, stroke.isLine {
            if let before, now.startedAt - before.endedAt <= Self.between, let symbol = Stroke.crossing(before.stroke, stroke) {
                return [.step(GestureStep(fingers: 1, move: .symbol(symbol)))]
            }
            line = (stroke, time)
            return []
        }
        if lasted >= Self.drawing.lowerBound, let symbol = stroke.symbol { return [.step(GestureStep(fingers: 1, move: .symbol(symbol)))] }
        return stroke.isScribble ? [.scribble] : []
    }

    private func follow(_ now: inout Contact, _ touches: [Touch], at time: Double) {
        now.fingers = max(now.fingers, touches.count)
        if touches.count > Self.fingers.upperBound || touches.contains(where: { $0.size >= Self.palm }) { now.spoiled = true }
        let pairs = touches.compactMap { touch in now.last.first { $0.id == touch.id }.map { (old: $0, new: touch) } }
        if !pairs.isEmpty {
            let count = Double(pairs.count)
            now.place.x += pairs.reduce(0) { $0 + $1.new.x - $1.old.x } / count
            now.place.y += pairs.reduce(0) { $0 + $1.new.y - $1.old.y } / count
            if pairs.count > 1 { now.opened += Self.opening(pairs.map(\.new)) - Self.opening(pairs.map(\.old)) }
        }
        for touch in touches {
            let start = now.landed[touch.id] ?? (touch.x, touch.y)
            now.landed[touch.id] = start
            now.farthest = max(now.farthest, hypot(touch.x - start.x, touch.y - start.y))
        }
        if let last = now.path.last, hypot(now.place.x - last.x, now.place.y - last.y) >= 1 {
            now.path.append(now.place)
            now.rested = max(now.rested, time - now.movedAt)
            now.movedAt = time
            // El botón puede estar ya suelto cuando se levante el dedo.
            if fewest == 1, now.fingers == 1, !now.busy { now.busy = isBusy() }
        }
        now.last = touches
    }

    /// La distancia media de los dedos a su centro.
    private static func opening(_ touches: [Touch]) -> Double {
        let count = Double(touches.count)
        let x = touches.reduce(0) { $0 + $1.x } / count, y = touches.reduce(0) { $0 + $1.y } / count
        return touches.reduce(0) { $0 + hypot($1.x - x, $1.y - y) } / count
    }

    private static func understand(_ contact: Contact, lasting time: Double) -> GestureStep.Move? {
        let extent = contact.path.map { hypot($0.x, $0.y) }.max() ?? 0
        if abs(contact.opened) >= stretch, extent < abs(contact.opened) * 1.5 { return contact.opened > 0 ? .spread : .pinch }
        guard extent >= still else {
            // Girar la mano mueve los dedos, pero no el conjunto.
            guard contact.farthest < still + 3 else { return nil }
            return time <= tapTime ? .tap : time >= holdTime ? .hold : nil
        }
        return shape(contact.path)
    }

    /// Una vuelta, o los tramos rectos del camino.
    static func shape(_ path: [(x: Double, y: Double)]) -> GestureStep.Move? {
        var corners = [path[0]]
        for point in path where hypot(point.x - corners[corners.count - 1].x, point.y - corners[corners.count - 1].y) >= 4 { corners.append(point) }
        let strides = zip(corners, corners.dropFirst()).map { (x: $1.x - $0.x, y: $1.y - $0.y) }
        guard !strides.isEmpty else { return nil }

        var turned = 0.0
        for (a, b) in zip(strides, strides.dropFirst()) { turned += atan2(a.x * b.y - a.y * b.x, a.x * b.x + a.y * b.y) }
        if abs(turned) >= 300 * .pi / 180 { return .circle(clockwise: turned < 0) }

        // En diagonal no se decide: es la curva de una esquina, o no está claro.
        var runs: [(direction: GestureStep.Direction, length: Double)] = []
        for stride in strides {
            let wide = abs(stride.x), tall = abs(stride.y)
            guard max(wide, tall) >= 1.4 * min(wide, tall) else { continue }
            let direction: GestureStep.Direction = wide > tall ? (stride.x > 0 ? .right : .left) : (stride.y > 0 ? .up : .down)
            if runs.last?.direction == direction { runs[runs.count - 1].length += max(wide, tall) } else { runs.append((direction, max(wide, tall))) }
        }
        var directions: [GestureStep.Direction] = []
        for run in runs where run.length >= 7 && directions.last != run.direction { directions.append(run.direction) }
        return directions.isEmpty || directions.count > 6 ? nil : .path(directions)
    }
}

/// Junta los pasos seguidos y dice cuándo forman uno de los gestos grabados.
struct GestureChain {
    /// Lo que puede pasar entre un paso y el siguiente.
    static let pause = 0.5

    enum Outcome: Equatable {
        case none
        /// Podría seguir: si no llega otro paso en `pause`, hay que llamar a `settle`.
        case wait
        case found(Int)
    }

    var known: [[GestureStep]] { didSet { if known != oldValue { steps = [] } } }
    private var steps: [GestureStep] = []

    init(_ known: [[GestureStep]] = []) { self.known = known }

    /// - Returns: lo que ha pasado, por orden. Son dos cosas si el paso no continúa un gesto que ya estaba completo.
    mutating func add(_ step: GestureStep) -> [Outcome] {
        let longer = steps + [step]
        if let ready = known.firstIndex(of: steps), !known.contains(where: { $0.starts(with: longer) }) {
            steps = []
            return [.found(ready)] + add(step)
        }
        steps = longer
        // Lo de antes podía no tener que ver: vale el final más largo que encaje con alguno.
        while !steps.isEmpty, !known.contains(where: { $0.starts(with: steps) }) { steps.removeFirst() }
        guard !steps.isEmpty else { return [.none] }
        if known.contains(where: { $0.count > steps.count && $0.starts(with: steps) }) { return [.wait] }
        return [settle()]
    }

    /// No va a llegar ningún paso más.
    mutating func settle() -> Outcome {
        defer { steps = [] }
        return known.firstIndex(of: steps).map(Outcome.found) ?? .none
    }
}

/// Graba un gesto: hay que hacerlo dos veces igual para darlo por bueno.
struct GestureRecorder {
    enum Stage { case first, again, done }
    enum Outcome {
        case nothing, heard, confirmed, different
        /// Se hace a todas horas con dos dedos: no vale.
        case everyday
    }

    static let longest = 4
    /// Con más calma que al usarlo, para no cortar a quien aún lo está pensando.
    static let pause = 0.9

    private(set) var stage = Stage.first
    private(set) var steps: [GestureStep] = []
    /// Lo que se va haciendo en este intento.
    private(set) var attempt: [GestureStep] = []

    init() {}

    /// Para cambiar lo que hace uno ya grabado.
    init(done steps: [GestureStep]) {
        self.steps = steps
        stage = .done
    }

    mutating func add(_ step: GestureStep) {
        guard stage != .done else { return }
        if (attempt + [step]).contains(where: { $0.fingers == 1 }) { attempt = [step] } else if attempt.count < Self.longest { attempt.append(step) }
    }

    /// Ha pasado la pausa: el intento ha terminado.
    mutating func settle() -> Outcome {
        guard !attempt.isEmpty, stage != .done else { return .nothing }
        defer { attempt = [] }
        if stage == .first {
            guard !StepReader.isEveryday(attempt) else { return .everyday }
            steps = attempt
            stage = .again
            return .heard
        }
        guard attempt == steps else {
            self = GestureRecorder()
            return .different
        }
        stage = .done
        return .confirmed
    }

    mutating func discardAttempt() { attempt = [] }
}

/// Un gesto grabado y lo que hace.
struct CustomGesture: Codable, Equatable, Identifiable {
    var id = UUID()
    var steps: [GestureStep]
    var action: GestureAction
    /// La aplicación, el archivo, la dirección, el atajo o los minutos, según la función.
    var detail: String?
    var enabled = true
}

/// Los de otra versión que aquí no se entiendan se saltan, sin perder los demás.
struct CustomGestures: Codable, Equatable {
    var all: [CustomGesture] = []

    init(_ all: [CustomGesture] = []) { self.all = all }

    private struct Maybe: Decodable {
        let gesture: CustomGesture?
        init(from decoder: Decoder) throws { gesture = try? CustomGesture(from: decoder) }
    }

    init(from decoder: Decoder) throws {
        all = (try? decoder.singleValueContainer().decode([Maybe].self))?.compactMap(\.gesture) ?? []
    }

    func encode(to encoder: Encoder) throws {
        var container = encoder.singleValueContainer()
        try container.encode(all)
    }

    var active: [CustomGesture] { all.filter(\.enabled) }

    /// Cada gesto hace una sola cosa: el nuevo ocupa el sitio del que fuera igual.
    mutating func save(_ gesture: CustomGesture) {
        all.removeAll { $0.id != gesture.id && $0.steps == gesture.steps }
        if let index = all.firstIndex(where: { $0.id == gesture.id }) { all[index] = gesture } else { all.append(gesture) }
    }
}

// MARK: Cómo se dicen

extension GestureStep {
    var title: String {
        switch move {
        case .tap: return t("toque", "toc", "tap")
        case .hold: return t("mantener", "mantenir", "hold")
        case .path(let path): return path.map { $0 == .up ? "↑" : $0 == .down ? "↓" : $0 == .left ? "←" : "→" }.joined()
        case .circle(let clockwise): return clockwise ? "↻" : "↺"
        case .pinch: return t("juntar", "ajuntar", "pinch")
        case .spread: return t("separar", "separar", "spread")
        case .symbol(let symbol): return symbol.sign
        }
    }

    /// «4 dedos: toque + toque»
    static func title(_ steps: [GestureStep]) -> String {
        var text = "", fingers = 0
        for step in steps {
            if !text.isEmpty { text += " + " }
            if step.fingers == 1 { text += t("1 dedo: ", "1 dit: ", "1 finger: ") } else if step.fingers != fingers { text += t("\(step.fingers) dedos: ", "\(step.fingers) dits: ", "\(step.fingers) fingers: ") }
            fingers = step.fingers
            text += step.title
        }
        return text
    }
}

/// Los gestos que ya usa macOS. Corda no se los puede quitar: ocurrirían las dos cosas.
enum SystemGestures {
    static func clash(_ steps: [GestureStep], _ value: (String) -> Int? = { UserDefaults(suiteName: "com.apple.AppleMultitouchTrackpad")?.object(forKey: $0) as? Int }) -> Bool {
        func on(_ key: String, _ factory: Int) -> Bool { (value("Trackpad" + key) ?? factory) != 0 }
        return steps.contains { step in
            let three = step.fingers == 3
            // Con dos, cada toque es un clic derecho, y lo demás desplaza o amplía lo de debajo.
            if step.fingers == 2 { return step.move == .tap ? on("RightClick", 1) : step.move != .hold }
            switch step.move {
            case .tap: return three && on("ThreeFingerTapGesture", 0)
            case .hold, .symbol: return false
            case .pinch, .spread: return !three && on(step.fingers == 4 ? "FourFingerPinchGesture" : "FiveFingerPinchGesture", 2)
            case .path(let path):
                // Al empezar ya está decidido para macOS, aunque luego se tuerza.
                let wide = path[0] == .left || path[0] == .right
                return three && on("ThreeFingerDrag", 0) || on((three ? "ThreeFinger" : "FourFinger") + (wide ? "HorizSwipeGesture" : "VertSwipeGesture"), 2)
            case .circle:
                return three && on("ThreeFingerDrag", 0) || ["HorizSwipeGesture", "VertSwipeGesture"].contains { on((three ? "ThreeFinger" : "FourFinger") + $0, 2) }
            }
        }
    }
}
