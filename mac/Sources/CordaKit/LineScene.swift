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
        var hasPage: Bool
        var arriving: Int
        var language: Language
        var scale: CGFloat
    }

    private final class Hanger {
        let garment: Garment
        var x = Spring(value: 0)
        var sway = Spring(value: 0)     // grados de vaivén de la tela
        var unroll = Spring(value: 1)   // 0 enrollada, 1 extendida
        var clip = Spring(value: 1)     // 0 pinza abierta, 1 cerrada
        var arriving = 0                // cuántos archivos trae, si aún se está arrastrando
        var leaving = false             // el archivo se ha ido sin soltarse: se enrolla
        var zoom: CGFloat = 0
        var target: CGFloat = 0
        var placed = false
        var fallen = false              // ya no cuelga: solo guarda el hueco
        var painted: Paint?
        var cloth: Sprite?

        init(_ garment: Garment) { self.garment = garment }
        var isGuest: Bool { arriving > 0 }
    }

    private var hangers: [Hanger] = []
    private var time: CGFloat = 0
    private var copied: (garment: Garment, until: CGFloat)?
    private var message: (text: String, until: CGFloat)?
    private var labels: [String: Sprite] = [:]
    private var pieces: Pieces?

    private(set) var hovered: Garment?
    private(set) var hoveredPart = GarmentPart.cloth
    var selected: Garment?
    var showsNumbers = false
    /// Hay un archivo en el aire: la cuerda enseña dónde soltarlo.
    var awaitingDrop = false
    /// La que se está cambiando de sitio con el ratón, y a qué distancia de él cuelga.
    private(set) var carried: Garment?
    private var grip: CGFloat = 0
    /// Lo que se ve de la zona de soltar: aparece y se va poco a poco.
    private var zone: CGFloat = 0
    private var working: (text: String, since: CGFloat)?
    /// Lo que asoma: la cuerda puede ser mucho más larga que la pantalla. Las posiciones de las prendas
    /// son siempre las de la pantalla; al desplazarla se mueven todas.
    private(set) var offset: CGFloat = 0
    private var length: CGFloat = 0
    private var panning = false
    /// A dónde se está yendo sola, si no la mueve nadie con los dedos.
    private var glide: CGFloat?
    private var pointer: CGFloat = 0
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
        // Cada hueco, y el archivo que se arrastra, sigue a la derecha de la misma vecina que tenía.
        for (index, hanger) in hangers.enumerated() where (hanger.fallen || hanger.isGuest) && !next.contains(where: { $0 === hanger }) {
            let neighbour = hangers[..<index].reversed().lazy.compactMap { left in next.firstIndex { $0 === left } }.first
            next.insert(hanger, at: neighbour.map { $0 + 1 } ?? 0)
        }
        hangers = next
        if let hovered, !garments.contains(hovered) { self.hovered = nil }
        if let selected, !garments.contains(selected) { self.selected = nil }
        if let carried, carried != guest, !garments.contains(carried) { self.carried = nil }
        arrange(jump: false)
    }

    private func unroll(_ hanger: Hanger) {
        if visible { hanger.unroll = Spring(value: 0.08) }
    }

    /// Suelta la prenda y deja su hueco abierto hasta `closeGaps`, para que las demás no se
    /// muevan mientras se descuelgan varias seguidas.
    /// - Returns: el punto de la cuerda y la postura que tenía, de donde parte la caída.
    func letGo(_ garment: Garment) -> (rope: CGPoint, posture: CGAffineTransform)? {
        // Una que no se ve no cae: lo haría en la pantalla de al lado.
        guard let hanger = hangers.first(where: { $0.garment == garment && !$0.fallen }), isInSight(hanger) else { return nil }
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

    // MARK: Desplazar la cuerda

    private var limit: CGFloat { max(0, length - width) }
    /// No cabe entera en la pantalla.
    var isLong: Bool { limit > 0 }

    /// Dos dedos sobre el trackpad: la cuerda va con ellos. En los extremos cede un poco, como una goma.
    /// - Parameter distance: hacia la derecha, positiva.
    func pan(by distance: CGFloat) {
        glide = nil
        panning = true
        let over = max(-offset, offset - limit, 0)
        let outward = distance > 0 ? offset <= 0 : offset >= limit
        shift(by: outward ? -distance * 0.5 / (1 + over / 30) : -distance)
    }

    /// Los dedos se han levantado: si se había pasado del extremo, vuelve.
    func panEnded() { panning = false }

    /// La inercia que sigue a los dedos. Se para en los extremos.
    func coast(by distance: CGFloat) {
        panning = false
        glide = nil
        if (0...limit).contains(offset) { shift(by: -distance) }
    }

    /// Con la rueda del ratón, que va a saltos: se llega deslizándose.
    func roll(by distance: CGFloat) { glide = min(limit, max(0, (glide ?? offset) - distance)) }

    /// La trae a la vista, con algo de la vecina.
    func reveal(_ garment: Garment) {
        guard let hanger = hangers.first(where: { $0.garment == garment }), !panning else { return }
        let half = GarmentArt.cloth(garment).width / 2 + Self.margin + 40
        let place = hanger.target + offset
        let from = glide ?? offset
        let wanted = min(limit, max(0, min(place - half, max(from, place + half - width))))
        guard wanted != from else { return }
        if visible { glide = wanted } else { shift(by: wanted - offset) }
    }

    func rewind() {
        if visible { glide = 0 } else { shift(by: -offset) }
    }

    private func shift(by step: CGFloat) {
        guard step != 0 else { return }
        offset += step
        for hanger in hangers {
            hanger.target -= step
            if hanger.garment == carried { continue }   // esa va con el ratón
            hanger.x.value -= step
            hanger.sway.speed = min(150, max(-150, hanger.sway.speed + step * 0.8))   // la tela se queda un poco atrás
        }
    }

    /// Lo que se mueve sola: vuelve de los extremos, se desliza o sigue a la prenda que se lleva al borde.
    private func drift(_ dt: CGFloat) {
        if carried != nil, isLong {
            let zone: CGFloat = 80
            let push = pointer < zone ? (pointer - zone) / zone : max(0, (pointer - (width - zone)) / zone)
            let step = min(limit - offset, max(-offset, max(-1, min(1, push)) * 1100 * dt))
            guard push != 0, step != 0 else { return }
            shift(by: step)
            carry(to: pointer)
        } else if let glide {
            let left = min(limit, max(0, glide)) - offset
            shift(by: abs(left) < 0.4 ? left : left * min(1, dt * 11))
            if abs(left) < 0.4 { self.glide = nil }
        } else if !panning {
            let back = min(limit, max(0, offset)) - offset
            shift(by: abs(back) < 0.4 ? back : back * min(1, dt * 12))
        }
    }

    private func isInSight(_ hanger: Hanger) -> Bool {
        let half = GarmentArt.cloth(hanger.garment).width / 2 + 30   // con lo que añade el vaivén
        return hanger.x.value > -half && hanger.x.value < width + half
    }

    /// Cuántas quedan fuera a cada lado.
    var outOfSight: (left: Int, right: Int) {
        let hanging = hangers.filter { !$0.fallen && !$0.isGuest }
        return (hanging.filter { $0.x.value < 0 }.count, hanging.filter { $0.x.value > width }.count)
    }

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
        self.pointer = pointer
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
        let next = hangers[(index + 1)...].first { !$0.fallen }?.garment
        return (carried, next?.pinned == carried.pinned ? next : nil)
    }

    /// Se deja sin colocar: hay que volver a llamar a `show` para que regrese a su sitio.
    func cancelCarry() { carried = nil }

    // MARK: Archivos en el aire

    /// El archivo que se arrastra sobre la cuerda, o el soltado que espera a saber qué se hace con él.
    var guest: Garment? { hangers.first { $0.isGuest && !$0.leaving }?.garment }

    /// El archivo se convierte en una hoja que sigue al ratón, y las demás le abren sitio.
    func invite(_ garment: Garment, count: Int, at x: CGFloat) {
        closeGaps()
        hangers.removeAll(where: \.isGuest)
        let hanger = Hanger(garment)
        hanger.arriving = max(1, count)
        hanger.clip = Spring(value: 0)
        hanger.unroll = Spring(value: 0.08)
        hanger.x = Spring(value: x)
        hanger.placed = true
        hangers.append(hanger)
        carried = garment
        grip = 0
        working = nil
        carry(to: x)
        arrange(jump: false)
    }

    /// Se ha soltado: la pinza se cierra y la cuerda acusa el tirón.
    /// - Returns: dónde ha quedado.
    func settleGuest() -> Clothesline.Spot {
        guard let guest, carried == guest, let (_, neighbour) = putDown(),
              let hanger = hangers.first(where: { $0.garment == guest }) else { return .first }
        for other in hangers where !other.fallen {
            let distance = other.x.value - hanger.x.value
            other.sway.speed += other === hanger ? 46 : (distance < 0 ? -44 : 44) * exp(-abs(distance) / 260)
        }
        return neighbour.map { .before($0) } ?? .last
    }

    /// Lo que se está haciendo con lo soltado, por si tarda.
    func guestIsBusy(_ text: String) { working = (text, time) }

    /// La prenda definitiva ocupa el sitio y la postura de la que esperaba.
    func welcome(_ garment: Garment) {
        guard let guest, carried != guest, let index = hangers.firstIndex(where: { $0.garment == guest }) else { return }
        let old = hangers[index], new = Hanger(garment)
        (new.x, new.target, new.placed, new.sway, new.unroll, new.clip) = (old.x, old.target, true, old.sway, old.unroll, old.clip)
        hangers[index] = new
        working = nil
    }

    /// El archivo se ha ido, o no se ha elegido nada: la hoja se enrolla y se cierra el hueco.
    func dismissGuest(_ garment: Garment) {
        guard let hanger = hangers.first(where: { $0.garment == garment && $0.isGuest }) else { return }
        if carried == garment { carried = nil }
        hanger.leaving = true
        working = nil
    }

    /// Con la cuerda recogida no hay a quién enseñárselo.
    func forgetGuest() {
        hangers.removeAll(where: \.isGuest)
        zone = 0
        working = nil
    }

    /// Dónde abrir el menú para que no tape la hoja.
    func placeUnder(_ garment: Garment) -> CGPoint {
        guard let hanger = hangers.first(where: { $0.garment == garment }) else { return CGPoint(x: width / 2, y: Self.height) }
        let paper = GarmentArt.cloth(garment)
        return CGPoint(x: hanger.target + paper.minX, y: rope.height(at: hanger.target) + paper.maxY + 8)
    }

    // MARK: Colocación

    /// Reparte las prendas por su anchura: centradas si caben y, si no, a lo largo de una cuerda más larga.
    private func arrange(jump: Bool) {
        guard width > 0 else { return }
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
        length = cursor + Self.margin * 2
        if jump { offset = min(limit, max(0, offset)) }
        let left = max(Self.margin, (width - cursor) / 2) - offset
        for (hanger, center) in zip(hangers, centers) {
            hanger.target = left + center
            if jump || !hanger.placed {
                hanger.x = Spring(value: hanger.target)
                hanger.placed = true
            }
        }
    }

    /// A dónde va cada una: a su sitio o, si por ahí pasa la que se lleva con el ratón, a un lado.
    private func places() -> [CGFloat] {
        var places = hangers.map(\.target)
        guard let carried, let index = hangers.firstIndex(where: { $0.garment == carried }) else { return places }
        for side: CGFloat in [-1, 1] {
            var edge = hangers[index].x.value + side * (GarmentArt.cloth(carried).width / 2 + Self.gap)
            for next in side < 0 ? Array((0..<index).reversed()) : Array((index + 1)..<hangers.count) where !hangers[next].fallen {
                let half = GarmentArt.cloth(hangers[next].garment).width / 2
                let push = min(90, max(0, side * (edge + side * half - places[next])))
                places[next] += side * push
                edge = places[next] + side * (half + Self.gap / 2)
            }
        }
        return places
    }

    // MARK: Movimiento

    func advance(_ elapsed: CGFloat) {
        guard elapsed > 0 else { return }
        drift(min(0.1, elapsed))
        // Pasos cortos: los muelles siguen estables aunque se pierda algún fotograma.
        let steps = Int((min(0.1, elapsed) / 0.012).rounded(.up))
        let dt = min(0.1, elapsed) / CGFloat(steps)
        let places = self.places()
        for _ in 0..<steps {
            time += dt
            zone += ((awaitingDrop || (guest != nil && guest == carried) ? 1 : 0) - zone) * min(1, dt * 14)
            for (hanger, place) in zip(hangers, places) {
                if hanger.garment != carried { hanger.x.pull(to: place, stiffness: 110, friction: 17, dt) }
                if hanger.fallen { continue }
                // La brisa avanza de izquierda a derecha, como una ola.
                let x = hanger.x.value
                let wind = 1.7 * sin(time * 0.95 - x * 0.0065) + 0.6 * sin(time * 2.3 - x * 0.013)
                hanger.sway.pull(to: wind, stiffness: 27, friction: 2.1, dt)
                hanger.sway.value = min(20, max(-20, hanger.sway.value))
                hanger.unroll.pull(to: hanger.leaving ? 0 : 1, stiffness: 190, friction: 17, dt)
                hanger.clip.pull(to: hanger.isGuest && hanger.garment == carried ? 0 : 1, stiffness: 520, friction: 24, dt)
                hanger.zoom += ((hanger.garment == hovered ? 1 : 0) - hanger.zoom) * min(1, dt * 13)
            }
            if hangers.contains(where: { $0.leaving && $0.unroll.value < 0.08 }) {
                hangers.removeAll { $0.leaving && $0.unroll.value < 0.08 }
                arrange(jump: false)
            }
        }
    }

    /// Postura respecto al punto de la cuerda: extensión, vaivén, tamaño e inclinación.
    private func posture(_ hanger: Hanger) -> CGAffineTransform {
        let zoom = 1 + 0.04 * hanger.zoom
        let sway = hanger.sway.value * .pi / 180
        return CGAffineTransform(scaleX: 1, y: max(0.02, hanger.unroll.value))
            // La tela cede; el papel es rígido y gira entero alrededor de su pinza.
            .concatenating(hanger.garment.isPaper ? CGAffineTransform(rotationAngle: -sway * 0.8) : CGAffineTransform(skew: sway))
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

    func garment(at point: CGPoint) -> (garment: Garment, part: GarmentPart)? {
        for hanger in stack.reversed() where !hanger.fallen && !hanger.isGuest {
            let local = point.applying(placement(hanger).inverted())
            func isOn(_ button: CGPoint) -> Bool { hypot(local.x - button.x, local.y - button.y) < GarmentArt.buttonReach }
            // Los dos botones asoman por fuera de la prenda.
            if isOn(GarmentArt.pinButton(hanger.garment)) { return (hanger.garment, .pin) }
            // Lo fijado no tiene cruz: para descolgarlo con ella hay que soltarlo antes.
            if !hanger.garment.pinned && isOn(GarmentArt.cross(hanger.garment)) { return (hanger.garment, .cross) }
            if GarmentArt.cloth(hanger.garment).contains(local) { return (hanger.garment, .cloth) }
        }
        return nil
    }

    /// - Parameter point: posición del ratón, o nil si ha salido de la cuerda.
    func pointerMoved(to point: CGPoint?) {
        let hit = point.flatMap(garment(at:))
        hoveredPart = hit?.part ?? .cloth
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
        let knot, cross, hotCross: Sprite
        let pin, hotPin, unpin, hotUnpin: Sprite
        let woodPin, redPin: PinArt

        init(width: CGFloat, scale: CGFloat) {
            self.width = width
            self.scale = scale
            knot = GarmentArt.knot(scale: scale)
            woodPin = PinArt(red: false, scale: scale)
            redPin = PinArt(red: true, scale: scale)
            cross = GarmentArt.crossButton(hot: false, scale: scale)
            hotCross = GarmentArt.crossButton(hot: true, scale: scale)
            pin = GarmentArt.pinButton(on: false, hot: false, scale: scale)
            hotPin = GarmentArt.pinButton(on: false, hot: true, scale: scale)
            unpin = GarmentArt.pinButton(on: true, hot: false, scale: scale)
            hotUnpin = GarmentArt.pinButton(on: true, hot: true, scale: scale)
        }

        /// La cuerda con la trenza corrida: al desplazarla se ve pasar. Se dibuja una vez por postura.
        private var ropes: [Int: Sprite] = [:]
        private static let turns = 8

        mutating func rope(at offset: CGFloat) -> Sprite {
            let part = offset / GarmentArt.braid
            let turn = Int(((part - part.rounded(.down)) * CGFloat(Self.turns)).rounded()) % Self.turns
            if let known = ropes[turn] { return known }
            let rope = GarmentArt.rope(width: width, scale: scale, shifted: GarmentArt.braid * CGFloat(turn) / CGFloat(Self.turns))
            ropes[turn] = rope
            return rope
        }
    }

    func render(in context: CGContext) {
        guard width > 0 else { return }
        if pieces?.width != width || pieces?.scale != scale { pieces = Pieces(width: width, scale: scale) }
        guard let rope = pieces?.rope(at: offset), let pieces else { return }
        context.interpolationQuality = .high
        // Donde la ventana es transparente los dedos moverían lo que hay detrás.
        if isLong { context.fill(CGPath(rect: CGRect(x: 0, y: 0, width: width, height: Self.grasp), transform: nil), rgb(0, 0, 0, Self.barelyThere)) }
        drawZone(context)
        context.draw(rope)
        if hangers.isEmpty && zone < 0.1 {
            draw(t("Aún no hay nada tendido. Haz una captura con ⌘⇧4, copia algo o suelta aquí un archivo.", "Encara no hi ha res estès. Fes una captura amb ⌘⇧4, copia alguna cosa o deixa anar aquí un fitxer.", "Nothing hanging yet. Take a screenshot with ⌘⇧4, copy something or drop a file here."), size: 12.5, at: CGPoint(x: width / 2, y: self.rope.height(at: width / 2) + 36), context)
        }
        drawKnot(pieces.knot, context)

        let loose = hangers.filter { !$0.garment.pinned && !$0.fallen && !$0.isGuest }
        for hanger in stack where !hanger.fallen {
            guard isInSight(hanger) else {
                hanger.painted = nil   // se vuelve a dibujar al asomar; mientras, no ocupa memoria
                hanger.cloth = nil
                continue
            }
            let garment = hanger.garment
            let paint = Paint(hovered: garment == hovered, selected: garment == selected, text: garment.text, title: garment.title,
                              kept: garment.kept, origin: garment.origin, hasPage: garment.page != nil, arriving: hanger.arriving, language: .current, scale: scale)
            if hanger.painted != paint {
                hanger.painted = paint
                hanger.cloth = GarmentArt.sprite(garment, hovered: paint.hovered || garment == carried, selected: paint.selected, arriving: paint.arriving, scale: scale)
            }
            context.saveGState()
            context.concatenate(placement(hanger))
            context.setAlpha(min(1, max(0, hanger.unroll.value * 2.5)))
            let pin = garment.pinned ? pieces.redPin : pieces.woodPin
            let offset = GarmentArt.pinOffset(garment)
            let open = 1 - hanger.clip.value
            let pins = (offset > 0 ? [-offset, offset] : [0]).map {
                CGAffineTransform(rotationAngle: 0.3 * open).concatenating(CGAffineTransform(translationX: $0 + 3 * open, y: -8 * open))
            }
            // Lo que cuelga va entre las dos palas de cada pinza.
            for posture in pins { pin.drawBack(in: context, posture: posture, open: open) }
            if let cloth = hanger.cloth { context.draw(cloth) }
            for posture in pins { pin.drawFront(in: context, posture: posture, open: open) }

            if garment == hovered && garment != carried {
                let onPin = hoveredPart == .pin
                context.draw(garment.pinned ? (onPin ? pieces.hotUnpin : pieces.unpin) : onPin ? pieces.hotPin : pieces.pin, at: GarmentArt.pinButton(garment))
                if !garment.pinned { context.draw(hoveredPart == .cross ? pieces.hotCross : pieces.cross, at: GarmentArt.cross(garment)) }
            }
            let foot = CGPoint(x: 0, y: GarmentArt.cloth(garment).maxY + 4)
            if let copied, copied.garment == garment, time < copied.until {
                draw(t("✓  Copiado", "✓  Copiat", "✓  Copied"), size: 11, at: foot, context)
            } else if showsNumbers, let number = loose.firstIndex(where: { $0 === hanger }), number < 9 {
                draw("⌘ \(number + 1)", size: 11, at: foot, context)
            }
            context.restoreGState()
        }
        drawOutOfSight(context)
        drawGuestCaption(context)
        if let message, time < message.until { draw(message.text, size: 11.5, at: CGPoint(x: width / 2, y: Self.height - 18), context) }
    }

    /// Hasta dónde se puede agarrar la cuerda cuando es larga: lo que ocupan las prendas.
    static let grasp: CGFloat = 156
    static let barelyThere: CGFloat = 0.012

    /// Cuántas esperan a cada lado, para que se sepa que hay más.
    private func drawOutOfSight(_ context: CGContext) {
        let (left, right) = outOfSight
        if left > 0 { draw("‹  \(left)", size: 11.5, at: CGPoint(x: 34, y: Self.height - 27), context) }
        if right > 0 { draw("\(right)  ›", size: 11.5, at: CGPoint(x: width - 34, y: Self.height - 27), context) }
    }

    /// Un paño claro cosido por el borde, con luz bajo el archivo. Hace falta además de adornar:
    /// macOS no deja soltar nada donde la ventana es transparente.
    private func drawZone(_ context: CGContext) {
        guard zone > 0.01 else { return }
        context.saveGState()
        context.setAlpha(zone)
        let area = CGRect(x: 10, y: -30, width: width - 20, height: Self.height + 24)
        context.saveGState()
        context.addPath(.rounded(area, 20))
        context.clip()
        context.gradient(from: theme.surface.copy(alpha: 0.72)!, at: .zero, to: theme.surface.copy(alpha: 0.42)!, at: CGPoint(x: 0, y: area.maxY))
        let light = hangers.first { $0.isGuest }.map { CGPoint(x: $0.x.value, y: rope.height(at: $0.x.value) + 45) } ?? CGPoint(x: width / 2, y: 70)
        context.glow(rgb(246, 190, 92, theme.dark ? 0.34 : 0.5), at: light, radius: 230)
        context.restoreGState()
        context.stroke(.rounded(area.insetBy(dx: 7, dy: 7), 14), rgb(176, 136, 82, 0.95), width: 1.6, dash: [7, 5.5])
        if !hangers.contains(where: \.isGuest) {
            draw(t("Trae aquí el archivo para tenderlo", "Porta aquí el fitxer per estendre’l", "Bring the file here to hang it"), size: 12.5, at: CGPoint(x: width / 2, y: Self.height - 27), context)
        }
        context.restoreGState()
    }

    /// Debajo de la hoja: qué pasa al soltarla, o qué se está haciendo con ella.
    private func drawGuestCaption(_ context: CGContext) {
        guard let guest, let hanger = hangers.first(where: { $0.garment == guest }) else { return }
        let text: String
        if guest == carried {
            text = t("Suéltalo para tenderlo aquí", "Deixa’l anar per estendre’l aquí", "Drop it to hang it here")
        } else if let working, time - working.since > 0.4 {
            text = working.text
        } else {
            return
        }
        draw(text, size: 12, at: CGPoint(x: min(width - 125, max(125, hanger.x.value)), y: Self.height - 27), context)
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
    private let cloth: Sprite
    private let pin: PinArt
    private let hanging: CGAffineTransform
    private let pinOffset: CGFloat

    init(_ garment: Garment, hanging: CGAffineTransform, scale: CGFloat) {
        cloth = GarmentArt.sprite(garment, scale: scale)
        pin = PinArt(red: garment.pinned, scale: scale)
        self.hanging = hanging
        pinOffset = GarmentArt.pinOffset(garment)
    }

    /// Dibuja el instante indicado, con el origen en el punto de la cuerda.
    func render(at time: CGFloat, in context: CGContext) {
        context.interpolationQuality = .high
        let pins = (pinOffset > 0 ? [false, true] : [false]).map { FallMotion.pin(at: time, right: $0, hanging: hanging, pinOffset: pinOffset) }
        // Se abren según se sueltan: la que aún sujeta sigue cerrada.
        func open(_ opacity: CGFloat) -> CGFloat { min(1, (1 - opacity) * 8) }
        for (posture, opacity) in pins { pin.drawBack(in: context, posture: posture, open: open(opacity), opacity: opacity) }
        context.draw(cloth, posture: FallMotion.cloth(at: time, hanging: hanging, pinOffset: pinOffset), opacity: FallMotion.clothOpacity(at: time))
        for (posture, opacity) in pins { pin.drawFront(in: context, posture: posture, open: open(opacity), opacity: opacity) }
    }
}
