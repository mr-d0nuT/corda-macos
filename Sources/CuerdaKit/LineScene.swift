import AppKit

/// La cuerda y sus prendas en movimiento. No sabe de ventanas: solo avanza en el tiempo y
/// se dibuja, y por eso la documentación y las pruebas usan esta misma escena.
///
/// Las coordenadas crecen hacia abajo, con el origen en la esquina superior izquierda.
final class LineScene {
    static let height: CGFloat = 196
    private static let gap: CGFloat = 20
    private static let knotGap: CGFloat = 26
    private static let margin: CGFloat = 28

    /// Un valor con inercia: muelle amortiguado hacia un objetivo.
    private struct Spring {
        var value: CGFloat
        var speed: CGFloat = 0

        mutating func pull(to target: CGFloat, stiffness: CGFloat, friction: CGFloat, _ dt: CGFloat) {
            speed += ((target - value) * stiffness - speed * friction) * dt
            value += speed * dt
        }
    }

    private struct Paint: Equatable {
        var hovered, selected: Bool
        var text: String
        var title: String
        var kept: Bool
        var origin: URL?
        var scale: CGFloat
    }

    private final class Hanger {
        let garment: Garment
        var x = Spring(value: 0)
        var sway = Spring(value: 0)     // grados de vaivén de la tela
        var unroll = Spring(value: 1)   // 0 enrollada, 1 extendida
        var zoom: CGFloat = 0
        var target: CGFloat = 0
        var placed = false
        var fallen = false              // ya no cuelga: solo guarda el hueco
        var painted: Paint?
        var cloth: Sprite?

        init(_ garment: Garment) { self.garment = garment }
    }

    private var hangers: [Hanger] = []
    private var time: CGFloat = 0
    private var copied: (garment: Garment, until: CGFloat)?
    private var message: (text: String, until: CGFloat)?
    private var labels: [String: Sprite] = [:]
    private var pieces: Pieces?

    private(set) var hovered: Garment?
    private(set) var crossHovered = false
    var selected: Garment?
    var showsNumbers = false
    /// Hay un archivo en el aire: la cuerda enseña dónde soltarlo.
    var awaitingDrop = false
    /// La que se está cambiando de sitio con el ratón, y a qué distancia de él cuelga.
    private(set) var carried: Garment?
    private var grip: CGFloat = 0
    /// Las prendas nuevas se desenrollan solo si la cuerda está a la vista.
    var visible = false

    var width: CGFloat = 0 { didSet { if width != oldValue { arrange(jump: true) } } }
    var scale: CGFloat = 2
    var theme = Theme() { didSet { if theme != oldValue { labels = [:] } } }

    var hasGaps: Bool { hangers.contains(where: \.fallen) }
    var rope: RopeShape { RopeShape(width: width) }

    // MARK: Qué cuelga

    /// Pone las prendas indicadas, de izquierda a derecha, y conserva los huecos abiertos.
    func show(_ garments: [Garment]) {
        var next = garments.map { garment -> Hanger in
            if let known = hangers.first(where: { $0.garment == garment }) {
                if known.fallen {
                    known.fallen = false
                    unroll(known)
                }
                return known
            }
            let new = Hanger(garment)
            unroll(new)
            return new
        }
        // Cada hueco sigue a la derecha de la misma vecina que tenía.
        for (index, hanger) in hangers.enumerated() where hanger.fallen && !next.contains(where: { $0 === hanger }) {
            let neighbour = hangers[..<index].reversed().lazy.compactMap { left in next.firstIndex { $0 === left } }.first
            next.insert(hanger, at: neighbour.map { $0 + 1 } ?? 0)
        }
        hangers = next
        if let hovered, !garments.contains(hovered) { self.hovered = nil }
        if let selected, !garments.contains(selected) { self.selected = nil }
        if let carried, !garments.contains(carried) { self.carried = nil }
        arrange(jump: false)
    }

    private func unroll(_ hanger: Hanger) {
        if visible { hanger.unroll = Spring(value: 0.08) }
    }

    /// Suelta la prenda y deja su hueco abierto hasta `closeGaps`, para que las demás no se
    /// muevan mientras se descuelgan varias seguidas.
    /// - Returns: el punto de la cuerda y la postura que tenía, de donde parte la caída.
    func letGo(_ garment: Garment) -> (rope: CGPoint, posture: CGAffineTransform)? {
        guard let hanger = hangers.first(where: { $0.garment == garment && !$0.fallen }) else { return nil }
        hanger.fallen = true
        return (CGPoint(x: hanger.x.value, y: rope.height(at: hanger.x.value)), posture(hanger))
    }

    func closeGaps() {
        guard hasGaps else { return }
        hangers.removeAll(where: \.fallen)
        arrange(jump: false)
    }

    func say(_ text: String) { message = (text, time + 1.8) }

    func markCopied(_ garment: Garment) {
        copied = (garment, time + 1.3)
        hangers.first { $0.garment == garment }?.sway.speed += 34
    }

    /// Una racha al desplegar la cuerda.
    func gust() { hangers.forEach { $0.sway.speed += 40 } }

    // MARK: Cambiar de sitio

    func pickUp(_ garment: Garment, at x: CGFloat) {
        closeGaps()
        guard let hanger = hangers.first(where: { $0.garment == garment }) else { return }
        carried = garment
        grip = hanger.x.value - x
    }

    /// Lleva la prenda recogida hasta el ratón. Las de su lado del nudo le abren sitio.
    func carry(to pointer: CGFloat) {
        guard let carried, let old = hangers.firstIndex(where: { $0.garment == carried }) else { return }
        let hanger = hangers.remove(at: old)
        let x = min(width, max(0, pointer + grip))
        let start = carried.pinned ? 0 : hangers.firstIndex { !$0.garment.pinned } ?? hangers.count
        let new = start + hangers.filter { $0.garment.pinned == carried.pinned && $0.target < x }.count
        hangers.insert(hanger, at: new)
        if new != old { arrange(jump: false) }
        hanger.sway.speed -= (x - hanger.x.value) * 1.5   // la tela se queda un poco atrás
        hanger.x = Spring(value: x)
    }

    /// - Returns: la prenda soltada y la que queda a su derecha en su lado del nudo.
    func putDown() -> (garment: Garment, before: Garment?)? {
        guard let carried, let index = hangers.firstIndex(where: { $0.garment == carried }) else { return nil }
        self.carried = nil
        let next = hangers[(index + 1)...].first?.garment
        return (carried, next?.pinned == carried.pinned ? next : nil)
    }

    /// Se deja sin colocar: hay que volver a llamar a `show` para que regrese a su sitio.
    func cancelCarry() { carried = nil }

    // MARK: Colocación

    /// Reparte las prendas por su anchura. Si no caben, se solapan sin salirse.
    private func arrange(jump: Bool) {
        guard width > 0, !hangers.isEmpty else { return }
        var centers: [CGFloat] = []
        var cursor: CGFloat = 0
        for (index, hanger) in hangers.enumerated() {
            let size = GarmentArt.cloth(hanger.garment).width
            if index > 0 {
                cursor += Self.gap + (hangers[index - 1].garment.pinned && !hanger.garment.pinned ? Self.knotGap : 0)
            }
            centers.append(cursor + size / 2)
            cursor += size
        }
        let first = centers[0]
        let span = centers[centers.count - 1] - first
        let edges = cursor - span
        let room = max(0, width - Self.margin * 2 - edges)
        let squeeze = span > room ? room / span : 1
        let left = (width - (span * squeeze + edges)) / 2 + first
        for (hanger, center) in zip(hangers, centers) {
            hanger.target = left + (center - first) * squeeze
            if jump || !hanger.placed {
                hanger.x = Spring(value: hanger.target)
                hanger.placed = true
            }
        }
    }

    // MARK: Movimiento

    func advance(_ elapsed: CGFloat) {
        guard elapsed > 0 else { return }
        // Pasos cortos: los muelles siguen estables aunque se pierda algún fotograma.
        let steps = Int((min(0.1, elapsed) / 0.012).rounded(.up))
        let dt = min(0.1, elapsed) / CGFloat(steps)
        for _ in 0..<steps {
            time += dt
            for hanger in hangers {
                if hanger.garment != carried { hanger.x.pull(to: hanger.target, stiffness: 110, friction: 17, dt) }
                if hanger.fallen { continue }
                // La brisa avanza de izquierda a derecha, como una ola.
                let x = hanger.x.value
                let wind = 1.7 * sin(time * 0.95 - x * 0.0065) + 0.6 * sin(time * 2.3 - x * 0.013)
                hanger.sway.pull(to: wind, stiffness: 27, friction: 2.1, dt)
                hanger.sway.value = min(20, max(-20, hanger.sway.value))
                hanger.unroll.pull(to: 1, stiffness: 190, friction: 17, dt)
                hanger.zoom += ((hanger.garment == hovered ? 1 : 0) - hanger.zoom) * min(1, dt * 13)
            }
        }
    }

    /// Postura respecto al punto de la cuerda: extensión, vaivén, tamaño e inclinación.
    private func posture(_ hanger: Hanger) -> CGAffineTransform {
        let zoom = 1 + 0.04 * hanger.zoom
        return CGAffineTransform(scaleX: 1, y: max(0.02, hanger.unroll.value))
            .concatenating(CGAffineTransform(skew: hanger.sway.value * .pi / 180))
            .concatenating(CGAffineTransform(scaleX: zoom, y: zoom))
            .concatenating(CGAffineTransform(rotationAngle: rope.slope(at: hanger.x.value)))
    }

    private func placement(_ hanger: Hanger) -> CGAffineTransform {
        posture(hanger).concatenating(CGAffineTransform(translationX: hanger.x.value, y: rope.height(at: hanger.x.value)))
    }

    // MARK: Ratón

    /// La prenda bajo el ratón, o la que se está moviendo, va encima de las demás.
    private var stack: [Hanger] {
        let top = carried ?? hovered
        return hangers.filter { $0.garment != top } + hangers.filter { $0.garment == top }
    }

    func garment(at point: CGPoint) -> (garment: Garment, onCross: Bool)? {
        for hanger in stack.reversed() where !hanger.fallen {
            let local = point.applying(placement(hanger).inverted())
            guard GarmentArt.cloth(hanger.garment).contains(local) else { continue }
            let cross = GarmentArt.cross(hanger.garment)
            return (hanger.garment, hypot(local.x - cross.x, local.y - cross.y) <= 12)
        }
        return nil
    }

    /// - Parameter point: posición del ratón, o nil si ha salido de la cuerda.
    func pointerMoved(to point: CGPoint?) {
        let hit = point.flatMap(garment(at:))
        crossHovered = hit?.onCross ?? false
        guard hit?.garment != hovered else { return }
        hovered = hit?.garment
        if let point, let hanger = hangers.first(where: { $0.garment == hovered }) {
            hanger.sway.speed += point.x < hanger.x.value ? -26 : 26
        }
    }

    // MARK: Dibujo

    /// Lo que no cambia de una prenda a otra se dibuja una sola vez.
    private struct Pieces {
        let width, scale: CGFloat
        let rope, knot, woodPin, redPin, cross, hotCross: Sprite

        init(width: CGFloat, scale: CGFloat) {
            self.width = width
            self.scale = scale
            rope = GarmentArt.rope(width: width, scale: scale)
            knot = GarmentArt.knot(scale: scale)
            woodPin = GarmentArt.pin(red: false, scale: scale)
            redPin = GarmentArt.pin(red: true, scale: scale)
            cross = GarmentArt.crossButton(hot: false, scale: scale)
            hotCross = GarmentArt.crossButton(hot: true, scale: scale)
        }
    }

    func render(in context: CGContext) {
        guard width > 0 else { return }
        if pieces?.width != width || pieces?.scale != scale { pieces = Pieces(width: width, scale: scale) }
        guard let pieces else { return }
        context.interpolationQuality = .high
        if awaitingDrop {
            // Este fondo además hace falta: macOS no deja soltar nada donde la ventana es transparente.
            let area = CGRect(x: 6, y: 4, width: width - 12, height: Self.height - 8)
            context.fill(.rounded(area, 12), Theme.accent.copy(alpha: 0.16)!)
            context.stroke(.rounded(area, 12), theme.ink.copy(alpha: 0.45)!, width: 1.5, dash: [7, 6])
            draw("Suelta el archivo para tenderlo", size: 12.5, at: CGPoint(x: width / 2, y: Self.height - 22), context)
        }
        context.draw(pieces.rope)
        if hangers.isEmpty && !awaitingDrop {
            draw("Aún no hay nada tendido. Haz una captura con ⌘⇧4, copia algo o suelta aquí un archivo.", size: 12.5, at: CGPoint(x: width / 2, y: rope.height(at: width / 2) + 36), context)
        }
        drawKnot(pieces.knot, context)

        let loose = hangers.filter { !$0.garment.pinned && !$0.fallen }
        for hanger in stack where !hanger.fallen {
            let garment = hanger.garment
            let paint = Paint(hovered: garment == hovered, selected: garment == selected, text: garment.text, title: garment.title,
                              kept: garment.kept, origin: garment.origin, scale: scale)
            if hanger.painted != paint {
                hanger.painted = paint
                hanger.cloth = GarmentArt.sprite(garment, hovered: paint.hovered, selected: paint.selected, scale: scale)
            }
            context.saveGState()
            context.concatenate(placement(hanger))
            context.setAlpha(min(1, max(0, hanger.unroll.value * 2.5)))
            if let cloth = hanger.cloth { context.draw(cloth) }
            let pin = garment.pinned ? pieces.redPin : pieces.woodPin
            let offset = GarmentArt.pinOffset(garment)
            context.draw(pin, at: CGPoint(x: -offset, y: 0))
            context.draw(pin, at: CGPoint(x: offset, y: 0))

            if garment == hovered && garment != carried { context.draw(crossHovered ? pieces.hotCross : pieces.cross, at: GarmentArt.cross(garment)) }
            let foot = CGPoint(x: 0, y: GarmentArt.cloth(garment).maxY + 4)
            if let copied, copied.garment == garment, time < copied.until {
                draw("✓  Copiado", size: 11, at: foot, context)
            } else if showsNumbers, let number = loose.firstIndex(where: { $0 === hanger }), number < 9 {
                draw("⌘ \(number + 1)", size: 11, at: foot, context)
            }
            context.restoreGState()
        }
        if let message, time < message.until { draw(message.text, size: 11.5, at: CGPoint(x: width / 2, y: Self.height - 18), context) }
    }

    private func draw(_ text: String, size: CGFloat, at point: CGPoint, _ context: CGContext) {
        let key = "\(size)·\(scale)·\(text)"
        let sprite = labels[key] ?? GarmentArt.label(text, size: size, theme: theme, scale: scale)
        labels[key] = sprite
        context.draw(sprite, at: point)
    }

    /// El nudo separa lo fijado, a su izquierda, del resto.
    private func drawKnot(_ knot: Sprite, _ context: CGContext) {
        guard let next = hangers.firstIndex(where: { !$0.garment.pinned }), next > 0 else { return }
        let left = hangers[next - 1], right = hangers[next]
        let x = (left.x.value + GarmentArt.cloth(left.garment).maxX + right.x.value + GarmentArt.cloth(right.garment).minX) / 2
        context.draw(knot, at: CGPoint(x: x, y: rope.height(at: x)))
    }
}

/// Los dibujos de una prenda que cae.
struct FallingArt {
    private let cloth, pin: Sprite
    private let hanging: CGAffineTransform
    private let pinOffset: CGFloat

    init(_ garment: Garment, hanging: CGAffineTransform, scale: CGFloat) {
        cloth = GarmentArt.sprite(garment, scale: scale)
        pin = GarmentArt.pin(red: garment.pinned, scale: scale)
        self.hanging = hanging
        pinOffset = GarmentArt.pinOffset(garment)
    }

    /// Dibuja el instante indicado, con el origen en el punto de la cuerda.
    func render(at time: CGFloat, in context: CGContext) {
        context.interpolationQuality = .high
        context.draw(cloth, posture: FallMotion.cloth(at: time, hanging: hanging, pinOffset: pinOffset), opacity: FallMotion.clothOpacity(at: time))
        for right in [false, true] {
            let (posture, opacity) = FallMotion.pin(at: time, right: right, hanging: hanging, pinOffset: pinOffset)
            context.draw(pin, posture: posture, opacity: opacity)
        }
    }
}
