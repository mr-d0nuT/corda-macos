import Foundation

/// Lo que se puede dibujar con un solo dedo. Son pocos y a propósito: un círculo, una uve o un zigzag
/// salen solos al mover el puntero.
enum Symbol: String, CaseIterable {
    case infinity, cross, x, triangle, square, star, heart

    var sign: String {
        switch self {
        case .infinity: return "∞"
        case .cross: return "+"
        case .x: return "✕"
        case .triangle: return "△"
        case .square: return "□"
        case .star: return "☆"
        case .heart: return "♡"
        }
    }

    static var signs: String { allCases.map(\.sign).joined(separator: " ") }
}

/// Un trazo de un dedo, en milímetros y con la «y» hacia arriba.
struct Stroke {
    typealias Point = (x: Double, y: Double)

    /// Lo más pequeño que se admite, por su lado largo.
    static let smallest = 18.0
    private static let count = 64

    let points: [Point]
    let width: Double, height: Double
    let length: Double

    init(_ points: [Point]) {
        self.points = points
        let xs = points.map(\.x), ys = points.map(\.y)
        width = (xs.max() ?? 0) - (xs.min() ?? 0)
        height = (ys.max() ?? 0) - (ys.min() ?? 0)
        length = zip(points, points.dropFirst()).reduce(0) { $0 + hypot($1.1.x - $1.0.x, $1.1.y - $1.0.y) }
    }

    var size: Double { max(width, height) }

    /// Da bastantes vueltas como para querer ser un dibujo.
    var isScribble: Bool { size >= Self.smallest && length > 2.2 * hypot(width, height) }

    // MARK: De un trazo

    /// Lo que ha de medir, a lo ancho por cada uno de alto; lo que gira en total, en grados; lo que se puede
    /// apartar del modelo, y lo cerca que ha de pasar de sus puntas. En la muesca del corazón el giro puede salir para los dos lados.
    private static let rules: [Symbol: (aspect: ClosedRange<Double>, turn: ClosedRange<Double>, far: Double, tip: Double)] = [
        .infinity: (1.25...4.5, 0...130, 0.14, 1), .triangle: (0.55...2, 200...440, 0.11, 0.16), .square: (0.5...2.2, 230...440, 0.11, 0.14),
        .star: (0.65...1.55, 500...860, 0.13, 0.25), .heart: (0.65...1.7, 0...800, 0.08, 0.13)
    ]

    /// Se parece a uno de los dibujos, y a ninguno de los que no valen.
    var symbol: Symbol? {
        guard size >= Self.smallest, min(width, height) >= 6, let first = points.first, let last = points.last,
              hypot(last.x - first.x, last.y - first.y) < 0.35 * size else { return nil }
        let aspect = width / height, turn = turned
        let possible = Self.rules.filter { $0.value.aspect.contains(aspect) && $0.value.turn.contains(abs(turn.total)) }
        guard !possible.isEmpty else { return nil }
        let mine = Self.evenly(points, in: self)
        guard let best = Self.models.map({ (model: $0, distance: Self.distance(mine, $0.points)) }).min(by: { $0.distance < $1.distance }),
              let symbol = best.model.symbol, let rule = possible[symbol], best.distance < rule.far,
              best.model.tips.allSatisfy({ tip in mine.contains { hypot($0.x - tip.x, $0.y - tip.y) < rule.tip } }) else { return nil }
        switch symbol {
        case .infinity: return turn.sum >= 330 ? symbol : nil
        case .triangle, .square: return Self.straight(mine) > 0.42 ? symbol : nil
        default: return symbol
        }
    }

    /// Qué parte del dibujo va recta. Un redondel gira todo el rato; un cuadrado, solo en las puntas.
    private static func straight(_ points: [Point]) -> Double {
        let near = 4, places = near..<(points.count - near)
        return Double(places.filter { place in
            let a = points[place - near], b = points[place], c = points[place + near]
            let u = (x: b.x - a.x, y: b.y - a.y), v = (x: c.x - b.x, y: c.y - b.y)
            return abs(atan2(u.x * v.y - u.y * v.x, u.x * v.x + u.y * v.y)) < 15 * .pi / 180
        }.count) / Double(places.count)
    }

    /// Lo que gira en total, y sumando igual a un lado que a otro.
    private var turned: (total: Double, sum: Double) {
        let stride = max(3, size / 10)
        var corners = [points[0]]
        for point in points where hypot(point.x - corners[corners.count - 1].x, point.y - corners[corners.count - 1].y) >= stride { corners.append(point) }
        let steps = zip(corners, corners.dropFirst()).map { (x: $1.x - $0.x, y: $1.y - $0.y) }
        var total = 0.0, sum = 0.0
        for (a, b) in zip(steps, steps.dropFirst()) {
            let angle = atan2(a.x * b.y - a.y * b.x, a.x * b.x + a.y * b.y) * 180 / .pi
            total += angle
            sum += abs(angle)
        }
        return (total, sum)
    }

    /// Estirado hasta que `whole` ocupe un cuadrado de uno por uno.
    private static func fitted(_ points: [Point], in whole: Stroke) -> [Point] {
        let left = whole.points.map(\.x).min()!, bottom = whole.points.map(\.y).min()!
        return points.map { (($0.x - left) / max(whole.width, 0.001), ($0.y - bottom) / max(whole.height, 0.001)) }
    }

    /// Además, repartido en puntos a la misma distancia.
    private static func evenly(_ points: [Point], in whole: Stroke) -> [Point] {
        let step = whole.length / Double(count)
        var out = [points[0]], walked = 0.0
        for (from, to) in zip(points, points.dropFirst()) {
            let leg = hypot(to.x - from.x, to.y - from.y)
            while out.count < count, leg > 0, walked + leg >= step * Double(out.count) {
                let along = (step * Double(out.count) - walked) / leg
                out.append((from.x + (to.x - from.x) * along, from.y + (to.y - from.y) * along))
            }
            walked += leg
        }
        while out.count < count { out.append(points[points.count - 1]) }
        return fitted(out, in: whole)
    }

    /// Se puede empezar por cualquier sitio y dibujar en los dos sentidos.
    private static func distance(_ mine: [Point], _ model: [Point]) -> Double {
        var best = Double.infinity
        for way in [1, count - 1] {
            for start in 0..<count {
                var sum = 0.0, place = start
                for point in mine {
                    sum += hypot(point.x - model[place].x, point.y - model[place].y)
                    if sum >= best { break }
                    place = (place + way) % count
                }
                best = min(best, sum)
            }
        }
        return best / Double(count)
    }

    private struct Model {
        /// nil en los que se confundirían con alguno: si se parece más a ellos, no es nada.
        let symbol: Symbol?
        let points: [Point]
        /// Por donde tiene que pasar: es lo que distingue un cuadrado de un redondel.
        let tips: [Point]
    }

    private static let models: [Model] = {
        func round(_ place: (Double) -> Point) -> [Point] { (0...180).map { place(Double($0) / 90 * .pi) } }
        func corners(_ points: [Point]) -> [Point] { points + [points[0]] }
        let triangle: [Point] = [(0, 0), (1, 0), (0.5, 1)], square: [Point] = [(0, 0), (1, 0), (1, 1), (0, 1)]
        let star: [Point] = (0..<5).map { (cos((90 + 144 * Double($0)) * .pi / 180), sin((90 + 144 * Double($0)) * .pi / 180)) }
        let shapes: [(Symbol?, [Point], [Point])] = [
            (.infinity, round { (cos($0), sin($0) * cos($0)) }, []),
            (.triangle, corners(triangle), triangle),
            (.square, corners(square), square),
            (.star, corners(star), star),
            (.heart, round { (16 * pow(sin($0), 3), 13 * cos($0) - 5 * cos(2 * $0) - 2 * cos(3 * $0) - cos(4 * $0)) }, [(0, 5), (0, -17)]),
            (nil, round { (cos($0), sin($0)) }, []),
            (nil, round { (sin($0) * cos($0), cos($0)) }, []),
            (nil, corners([(0, 1), (1, 1), (0.5, 0)]), []),
            (nil, corners([(0, 0), (1, 1), (1, 0)]), []),
            (nil, corners([(0, 0), (1, 1), (0, 1)]), []),
            (nil, corners([(0.5, 0), (1, 0.5), (0.5, 1), (0, 0.5)]), [])
        ]
        // Nadie dibuja del todo derecho.
        return shapes.flatMap { shape in
            [-9.0, 0, 9].map { degrees in
                let c = cos(degrees * .pi / 180), s = sin(degrees * .pi / 180)
                func tilted(_ points: [Point]) -> [Point] { points.map { ($0.x * c - $0.y * s, $0.x * s + $0.y * c) } }
                let whole = Stroke(tilted(shape.1))
                return Model(symbol: shape.0, points: evenly(whole.points, in: whole), tips: fitted(tilted(shape.2), in: whole))
            }
        }
    }()

    // MARK: De dos trazos

    /// Recto: el principio o el final de una cruz.
    var isLine: Bool {
        guard let first = points.first, let last = points.last else { return false }
        let reach = hypot(last.x - first.x, last.y - first.y)
        return reach >= 14 && length < reach * 1.12
    }

    /// Dos rayas que se cortan por el medio: derechas o en aspa.
    static func crossing(_ one: Stroke, _ two: Stroke) -> Symbol? {
        guard one.isLine, two.isLine, let a = one.points.first, let b = one.points.last, let c = two.points.first, let d = two.points.last else { return nil }
        let u = (x: b.x - a.x, y: b.y - a.y), v = (x: d.x - c.x, y: d.y - c.y)
        let long = (hypot(u.x, u.y), hypot(v.x, v.y)), area = u.x * v.y - u.y * v.x
        guard max(long.0, long.1) < 2 * min(long.0, long.1), abs(area) > 0.85 * long.0 * long.1 else { return nil }
        let along = ((c.x - a.x) * v.y - (c.y - a.y) * v.x) / area, across = ((c.x - a.x) * u.y - (c.y - a.y) * u.x) / area
        guard (0.25...0.75).contains(along), (0.25...0.75).contains(across) else { return nil }
        /// Grados desde la horizontal o la vertical, la que esté más cerca: de 0 a 45.
        func tilt(_ line: Point) -> Double { atan2(min(abs(line.x), abs(line.y)), max(abs(line.x), abs(line.y))) * 180 / .pi }
        if tilt(u) < 18, tilt(v) < 18 { return .cross }
        return tilt(u) > 24 && tilt(v) > 24 ? .x : nil
    }
}
