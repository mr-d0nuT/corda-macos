import Foundation
@testable import CordaKit

/// Azar que sale siempre igual.
struct Dice: RandomNumberGenerator {
    var seed: UInt64
    mutating func next() -> UInt64 {
        seed &+= 0x9E37_79B9_7F4A_7C15
        var z = seed
        z = (z ^ (z >> 30)) &* 0xBF58_476D_1CE4_E5B9
        z = (z ^ (z >> 27)) &* 0x94D0_49BB_1331_11EB
        return z ^ (z >> 31)
    }
    mutating func pick(_ range: ClosedRange<Double>) -> Double { .random(in: range, using: &self) }
    mutating func chance(_ part: Double) -> Bool { pick(0...1) < part }
}

/// Un dedo que dibuja como una persona, torcido y sin cerrar del todo, o que mueve el puntero.
struct Finger {
    typealias Point = (Double, Double)
    var dice: Dice
    var reader: StepReader = { var reader = StepReader(); reader.fewest = 1; return reader }()
    var time = 10.0
    private(set) var found: [Symbol] = []

    init(seed: UInt64) { dice = Dice(seed: seed) }

    mutating func said() -> [Symbol] { defer { found = [] }; return found }

    mutating func feed(_ touches: [Touch]) {
        time += 0.01
        for case .step(let step) in reader.feed(touches, at: time) { if case .symbol(let symbol) = step.move { found.append(symbol) } }
    }

    mutating func rest(_ seconds: Double) {
        for _ in 0..<Int(seconds * 100) { feed([]) }
    }

    /// Recorre el camino arrancando y frenando poco a poco, y levanta el dedo.
    mutating func follow(_ path: [Point], lasting: Double, still: Double = 0) {
        var lengths = [0.0]
        for (a, b) in zip(path, path.dropFirst()) { lengths.append(lengths[lengths.count - 1] + hypot(b.0 - a.0, b.1 - a.1)) }
        let frames = max(4, Int(lasting * 100)), whole = lengths[lengths.count - 1]
        var leg = 0
        for frame in 0...frames {
            let part = Double(frame) / Double(frames), wanted = whole * (0.75 * part + 0.25 * (part * part * (3 - 2 * part)))
            while leg < path.count - 2, lengths[leg + 1] < wanted { leg += 1 }
            let along = min(1, max(0, (wanted - lengths[leg]) / max(0.0001, lengths[leg + 1] - lengths[leg])))
            feed([touch(path[leg].0 + (path[leg + 1].0 - path[leg].0) * along, path[leg].1 + (path[leg + 1].1 - path[leg].1) * along)])
        }
        if still > 0, let last = path.last { for _ in 0..<Int(still * 100) { feed([touch(last.0, last.1)]) } }
        feed([])
    }

    private mutating func touch(_ x: Double, _ y: Double) -> Touch { Touch(id: 1, x: x + dice.pick(-0.1...0.1), y: y + dice.pick(-0.1...0.1), size: 8) }

    // MARK: Dibujar

    /// Los puntos perfectos, cerrados, en una caja de dos por dos.
    private mutating func perfect(_ symbol: Symbol) -> [Point] {
        func round(_ place: (Double) -> Point) -> [Point] { (0..<120).map { place(Double($0) / 60 * .pi) } }
        func corners(_ points: [Point]) -> [Point] {
            points.indices.flatMap { index -> [Point] in
                let a = points[index], b = points[(index + 1) % points.count]
                return (0..<(120 / points.count)).map { let part = Double($0) / Double(120 / points.count); return (a.0 + (b.0 - a.0) * part, a.1 + (b.1 - a.1) * part) }
            }
        }
        switch symbol {
        case .infinity:
            // Dos maneras de hacerlo: más redondo o más estirado.
            let tall = dice.pick(0.7...1.2), bernoulli = dice.chance(0.5)
            return round { bernoulli ? (cos($0) / (1 + pow(sin($0), 2)), tall * 1.2 * sin($0) * cos($0) / (1 + pow(sin($0), 2))) : (cos($0), tall * 0.9 * sin($0) * cos($0)) }
        case .triangle: return corners([(-1, -0.85), (1, -0.85), (dice.pick(-0.15...0.15), 0.85)])
        case .square: return corners([(-1, -0.9), (1, -0.9), (1, 0.9), (-1, 0.9)])
        case .star: return corners((0..<5).map { (cos((90 + 144 * Double($0)) * .pi / 180), sin((90 + 144 * Double($0)) * .pi / 180)) })
        case .heart:
            let dip = dice.pick(0.35...0.6)
            return round { let s = sin($0), c = cos($0); return (s * s * s, (13 * c - 5 * cos(2 * $0) - 2 * cos(3 * $0) - cos(4 * $0)) / 16 - (dip - 0.45) * exp(-s * s * 8) * (c > 0 ? 1 : 0)) }
        case .cross, .x: return []
        }
    }

    mutating func draw(_ symbol: Symbol) {
        rest(0.7)
        let size = dice.pick(13...24), tilt = dice.pick(-9...9) * .pi / 180, center = (dice.pick(45...85), dice.pick(34...46))
        func put(_ point: Point) -> Point { (center.0 + size * (point.0 * cos(tilt) - point.1 * sin(tilt)), center.1 + size * (point.0 * sin(tilt) + point.1 * cos(tilt))) }
        if symbol == .cross || symbol == .x {
            var lines: [[Point]] = symbol == .cross ? [[(-1, 0), (1, 0)], [(0, 1), (0, -1)]] : [[(-0.8, 0.8), (0.8, -0.8)], [(0.8, 0.8), (-0.8, -0.8)]]
            if dice.chance(0.5) { lines.reverse() }
            for (index, line) in lines.enumerated() {
                let move = (dice.pick(-0.25...0.25), dice.pick(-0.25...0.25)), scale = dice.pick(0.8...1.2), bend = dice.pick(-0.08...0.08)
                let middle = (-(line[1].1 - line[0].1) * bend / 2, (line[1].0 - line[0].0) * bend / 2)
                let path = [line[0], middle, line[1]].map { put(($0.0 * scale + move.0, $0.1 * scale + move.1)) }
                follow(path, lasting: dice.pick(0.15...0.4))
                if index == 0 { rest(dice.pick(0.12...0.35)) }
            }
            return rest(0.1)
        }
        var points = perfect(symbol)
        // Lo natural es empezar por una punta; los redondos, por donde sea.
        let corner: Int
        switch symbol {
        case .triangle: corner = 40
        case .square: corner = 30
        case .star: corner = 24
        case .heart: corner = 60
        default: corner = 1
        }
        let start = Int(dice.pick(0...119)) / corner * corner
        points = Array(points[start...] + points[..<start])
        if dice.chance(0.5) { points = [points[0]] + points.dropFirst().reversed() }
        // Sin llegar a cerrar, o pasándose.
        let extra = Int(dice.pick(-7...7))
        points = extra < 0 ? Array(points.dropLast(-extra)) : points + points.prefix(extra + 1)
        let wide = dice.pick(0.85...1.15), waves = (1...3).map { _ in (dice.pick(-0.045...0.045), dice.pick(0...6.28), dice.pick(-0.045...0.045), dice.pick(0...6.28)) }
        points = points.enumerated().map { index, point in
            let part = Double(index) / 120 * 2 * .pi
            var (x, y) = (point.0 * wide, point.1)
            for (number, wave) in waves.enumerated() { x += wave.0 * sin(part * Double(number + 1) + wave.1); y += wave.2 * sin(part * Double(number + 1) + wave.3) }
            return put((x, y))
        }
        // Las esquinas nunca salen del todo en punta.
        let soft = Int(dice.pick(0...3))
        points = points.indices.map { index in
            let near = points[max(0, index - soft)...min(points.count - 1, index + soft)], count = Double(near.count)
            return (near.reduce(0) { $0 + $1.0 } / count, near.reduce(0) { $0 + $1.1 } / count)
        }
        follow(points, lasting: dice.pick(0.6...2.2))
        rest(0.1)
    }

    // MARK: Mover el puntero

    enum Habit: CaseIterable { case aim, clutch, circle, shake, wander, lasso, zigzag }

    /// Lo que se hace a todas horas con un dedo.
    mutating func live(_ habit: Habit) {
        func clip(_ point: Point) -> Point { (min(128, max(2, point.0)), min(78, max(2, point.1))) }
        func arc(_ from: Point, _ angle: Double, _ length: Double, _ bend: Double) -> [Point] {
            (0...10).map { let part = Double($0) / 10, off = bend * length * sin(part * .pi)
                return clip((from.0 + length * part * cos(angle) - off * sin(angle), from.1 + length * part * sin(angle) + off * cos(angle))) }
        }
        rest(dice.pick(0.08...0.9))
        let start = (dice.pick(25...105), dice.pick(15...65))
        switch habit {
        case .aim, .wander:
            var path = [start], angle = dice.pick(0...6.28)
            for _ in 0..<Int(habit == .aim ? dice.pick(1...3.9) : dice.pick(3...9)) {
                path += arc(path[path.count - 1], angle, exp(dice.pick(1...3.8)), dice.pick(-0.2...0.2)).dropFirst()
                angle = habit == .aim ? dice.pick(0...6.28) : angle + dice.pick(-2.6...2.6)
            }
            follow(path, lasting: dice.pick(0.15...2), still: dice.chance(0.5) ? dice.pick(0...0.4) : 0)
        case .clutch:
            let angle = dice.pick(0...6.28)
            for _ in 0..<Int(dice.pick(2...4.9)) {
                let length = dice.pick(14...45), x = dice.pick(25...105), y = dice.pick(15...65), turn = angle + dice.pick(-0.4...0.4), bend = dice.pick(-0.1...0.1)
                follow(arc((x, y), turn, length, bend), lasting: dice.pick(0.12...0.4))
                rest(dice.pick(0.08...0.35))
            }
        case .circle:
            let size = dice.pick(6...22), tall = dice.pick(0.6...1.3), from = dice.pick(0...6.28), turns = dice.pick(0.8...3), way = dice.chance(0.5) ? 1.0 : -1
            follow((0...60).map { let angle = from + way * Double($0) / 60 * turns * 2 * .pi; return clip((start.0 + size * cos(angle), start.1 + size * tall * sin(angle))) }, lasting: turns * dice.pick(0.35...0.9))
        case .shake, .zigzag:
            let angle = dice.pick(0...6.28), size = dice.pick(10...40), drift = habit == .shake ? dice.pick(0...2) : dice.pick(4...14), times = Int(dice.pick(3...8))
            follow((0...times).map { let side = $0 % 2 == 0 ? -0.5 : 0.5, ahead = drift * Double($0)
                return clip((start.0 + size * side * cos(angle) - ahead * sin(angle), start.1 + size * side * sin(angle) + ahead * cos(angle))) }, lasting: Double(times) * dice.pick(0.08...0.25))
        case .lasso:
            // Rodear algo con el puntero, a ojo.
            let waves = (0..<4).map { _ in (dice.pick(-0.2...0.2), dice.pick(0...6.28)) }, size = dice.pick(10...26), from = dice.pick(0...6.28)
            follow((0...70).map { step in
                let angle = from + Double(step) / 70 * 2 * .pi, far = size * (1 + waves.enumerated().reduce(0) { $0 + $1.element.0 * sin(Double($1.offset + 1) * angle + $1.element.1) })
                return clip((start.0 + far * cos(angle), start.1 + far * sin(angle)))
            }, lasting: dice.pick(0.6...2))
        }
    }
}
