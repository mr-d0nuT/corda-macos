import AppKit

/// Enseña la escena en una ventana y convierte el ratón en intenciones.
@MainActor
final class LineView: NSView, NSDraggingSource {
    let scene = LineScene()

    var onCopy: (Garment) -> Void = { _ in }
    var onOpen: (Garment) -> Void = { _ in }
    var onTakeDown: (Garment) -> Void = { _ in }
    var onPin: (Garment) -> Void = { _ in }
    var onMenu: (Garment, NSEvent) -> Void = { _, _ in }
    /// Una prenda cambia de sitio: queda justo a la izquierda de la segunda, o la última.
    var onMove: (Garment, Garment?) -> Void = { _, _ in }
    /// Lo que se estaba moviendo sale de la cuerda: las demás vuelven a su sitio.
    var onCarryCancelled: () -> Void = {}
    var canMove: () -> Bool = { true }
    /// Archivos soltados, y en qué sitio de la cuerda.
    var onDrop: ([URL], Clothesline.Spot) -> Void = { _, _ in }
    /// Devuelve true si ha atendido la tecla.
    var onKey: (NSEvent) -> Bool = { _ in false }

    /// Bajar el puntero más de esto al mover una prenda la saca de la cuerda.
    private static let pullOut: CGFloat = 45

    private var pressed: (garment: Garment, at: NSPoint)?
    private var carriedFrom = NSPoint.zero
    /// Se está llevando una prenda a otra aplicación.
    private(set) var draggingOut = false

    override var isFlipped: Bool { true }
    override var acceptsFirstResponder: Bool { true }
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    override func setFrameSize(_ size: NSSize) {
        super.setFrameSize(size)
        scene.width = size.width
    }

    func syncAppearance() {
        scene.scale = max(2, window?.backingScaleFactor ?? 2)
        scene.theme = Theme(dark: effectiveAppearance.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua)
    }

    override func draw(_ dirtyRect: NSRect) {
        guard let context = NSGraphicsContext.current?.cgContext else { return }
        scene.render(in: context)
    }

    // MARK: Ratón

    override func updateTrackingAreas() {
        trackingAreas.forEach(removeTrackingArea)
        addTrackingArea(NSTrackingArea(rect: .zero, options: [.mouseMoved, .mouseEnteredAndExited, .activeAlways, .inVisibleRect], owner: self))
        super.updateTrackingAreas()
    }

    private func point(_ event: NSEvent) -> NSPoint { convert(event.locationInWindow, from: nil) }

    override func mouseMoved(with event: NSEvent) {
        scene.pointerMoved(to: point(event))
        (scene.hovered == nil ? NSCursor.arrow : NSCursor.pointingHand).set()
    }

    override func mouseExited(with event: NSEvent) {
        scene.pointerMoved(to: nil)
        NSCursor.arrow.set()
    }

    override func mouseDown(with event: NSEvent) {
        pressed = nil
        window?.makeKey()
        guard let hit = scene.garment(at: point(event)) else { return }
        if hit.part == .cross {
            onTakeDown(hit.garment)
        } else if hit.part == .pin {
            // Al fijarla cambia de sitio: el segundo clic de un doble clic caería en otra.
            if event.clickCount == 1 { onPin(hit.garment) }
        } else if event.clickCount == 2 {
            onOpen(hit.garment)
        } else {
            pressed = (hit.garment, point(event))
        }
    }

    override func mouseUp(with event: NSEvent) {
        if let (garment, neighbour) = scene.putDown() {
            NSCursor.pointingHand.set()
            onMove(garment, neighbour)
            return
        }
        guard let pressed else { return }
        self.pressed = nil
        onCopy(pressed.garment)
    }

    /// El gesto va a lo ancho; si empezó hacia arriba o hacia abajo no es para la cuerda.
    private var sideways: Bool?

    /// Dos dedos a lo ancho desplazan la cuerda, siempre hacia donde van ellos. Con ratón, la rueda.
    override func scrollWheel(with event: NSEvent) {
        guard !draggingOut else { return }
        let (x, y) = (event.scrollingDeltaX, event.scrollingDeltaY)
        guard event.hasPreciseScrollingDeltas else {
            scene.roll(by: (x != 0 ? x : y) * 60)
            return
        }
        // Con el desplazamiento natural desactivado, macOS lo cuenta al revés de como van los dedos.
        let distance = event.isDirectionInvertedFromDevice ? x : -x
        if !event.phase.isDisjoint(with: [.mayBegin, .began]) { sideways = nil }
        if sideways == nil, x != 0 || y != 0 { sideways = abs(x) >= abs(y) }
        if !event.phase.isDisjoint(with: [.ended, .cancelled]) {
            scene.panEnded()
        } else if sideways == true {
            if event.phase.isEmpty { scene.coast(by: distance) } else { scene.pan(by: distance) }
        }
        if scene.carried == nil { scene.pointerMoved(to: point(event)) }
    }

    override func rightMouseDown(with event: NSEvent) {
        if let hit = scene.garment(at: point(event)) { onMenu(hit.garment, event) }
    }

    override func mouseDragged(with event: NSEvent) {
        let now = point(event)
        if let carried = scene.carried {
            if staysOnLine(now) {
                scene.carry(to: now.x)
            } else {
                scene.cancelCarry()
                onCarryCancelled()
                dragOut(carried, event)
            }
            return
        }
        guard let pressed, hypot(now.x - pressed.at.x, now.y - pressed.at.y) > 8 else { return }
        self.pressed = nil
        carriedFrom = pressed.at
        if canMove(), staysOnLine(now) {
            NSCursor.closedHand.set()
            scene.pickUp(pressed.garment, at: pressed.at.x)
            scene.carry(to: now.x)
        } else {
            dragOut(pressed.garment, event)
        }
    }

    /// A lo largo de la cuerda, la prenda cambia de sitio; si se tira de ella hacia abajo, sale.
    private func staysOnLine(_ now: NSPoint) -> Bool {
        now.y - carriedFrom.y < Self.pullOut && now.x > 0 && now.x < bounds.width
    }

    private func dragOut(_ garment: Garment, _ event: NSEvent) {
        let now = point(event)
        let writer: NSPasteboardWriting
        if garment.kind == .note || garment.kind == .link {
            writer = garment.text as NSString
        } else if garment.hasFile, let file = garment.file {
            writer = file as NSURL
        } else if let picture = garment.picture {
            writer = NSImage(cgImage: picture, size: .zero)
        } else {
            return
        }
        let sprite = GarmentArt.sprite(garment, scale: scene.scale)
        let item = NSDraggingItem(pasteboardWriter: writer)
        item.setDraggingFrame(sprite.frame.offsetBy(dx: now.x, dy: now.y - 50), contents: NSImage(cgImage: sprite.image, size: sprite.frame.size))
        draggingOut = true
        beginDraggingSession(with: [item], event: event, source: self)
    }

    /// Solo copiar: si se permitiera mover, el Finder se llevaría la captura original.
    func draggingSession(_ session: NSDraggingSession, sourceOperationMaskFor context: NSDraggingContext) -> NSDragOperation { .copy }

    func draggingSession(_ session: NSDraggingSession, endedAt point: NSPoint, operation: NSDragOperation) { draggingOut = false }

    // MARK: Soltar archivos

    /// Lo que sale de la cuerda no se vuelve a colgar.
    private func files(_ drag: NSDraggingInfo) -> [URL] {
        drag.draggingSource is LineView ? [] : ClipboardInbox.files(in: drag.draggingPasteboard)
    }

    override func draggingEntered(_ sender: NSDraggingInfo) -> NSDragOperation {
        let files = files(sender)
        guard let first = files.first else { return [] }
        // Con el icono basta: abrir el archivo antes de que lo suelten podría hacer que macOS pidiera permiso.
        let guest = Garment(.file, title: files.count == 1 ? first.lastPathComponent : t("\(files.count) archivos", "\(files.count) fitxers", "\(files.count) files"))
        guest.file = first
        scene.invite(guest, count: files.count, at: convert(sender.draggingLocation, from: nil).x)
        // La hoja ya es el archivo: la imagen que trae el Finder la taparía. Al salir vuelve sola.
        sender.enumerateDraggingItems(options: .clearNonenumeratedImages, for: self, classes: [NSPasteboardItem.self], searchOptions: [:]) { item, _, _ in
            item.imageComponentsProvider = nil
        }
        return .copy
    }

    override func draggingUpdated(_ sender: NSDraggingInfo) -> NSDragOperation {
        guard let guest = scene.guest, guest == scene.carried else { return [] }
        scene.carry(to: convert(sender.draggingLocation, from: nil).x)
        return .copy
    }

    override func draggingExited(_ sender: NSDraggingInfo?) { dismissFlyingGuest() }
    override func draggingEnded(_ sender: NSDraggingInfo) { dismissFlyingGuest() }

    /// Lo que ya se ha soltado se queda, a la espera de lo que se elija.
    private func dismissFlyingGuest() {
        if let guest = scene.guest, guest == scene.carried { scene.dismissGuest(guest) }
    }

    override func performDragOperation(_ sender: NSDraggingInfo) -> Bool {
        let files = files(sender)
        guard !files.isEmpty else { return false }
        // Primero termina el arrastre: el Finder espera respuesta mientras el menú está abierto.
        let spot = scene.settleGuest()
        DispatchQueue.main.async { [weak self] in self?.onDrop(files, spot) }
        return true
    }

    // MARK: Teclado

    override func keyDown(with event: NSEvent) {
        if !onKey(event) { super.keyDown(with: event) }
    }

    override func flagsChanged(with event: NSEvent) {
        scene.showsNumbers = event.modifierFlags.intersection(.deviceIndependentFlagsMask) == .command
    }
}
