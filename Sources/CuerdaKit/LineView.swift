import AppKit

/// Enseña la escena en una ventana y convierte el ratón en intenciones.
@MainActor
final class LineView: NSView, NSDraggingSource {
    let scene = LineScene()

    var onCopy: (Garment) -> Void = { _ in }
    var onOpen: (Garment) -> Void = { _ in }
    var onTakeDown: (Garment) -> Void = { _ in }
    var onMenu: (Garment, NSEvent) -> Void = { _, _ in }
    /// Devuelve true si ha atendido la tecla.
    var onKey: (NSEvent) -> Bool = { _ in false }

    private var pressed: (garment: Garment, at: NSPoint)?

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
        if hit.onCross {
            onTakeDown(hit.garment)
        } else if event.clickCount == 2 {
            onOpen(hit.garment)
        } else {
            pressed = (hit.garment, point(event))
        }
    }

    override func mouseUp(with event: NSEvent) {
        guard let pressed else { return }
        self.pressed = nil
        onCopy(pressed.garment)
    }

    override func rightMouseDown(with event: NSEvent) {
        if let hit = scene.garment(at: point(event)) { onMenu(hit.garment, event) }
    }

    override func mouseDragged(with event: NSEvent) {
        let now = point(event)
        guard let pressed, hypot(now.x - pressed.at.x, now.y - pressed.at.y) > 8 else { return }
        self.pressed = nil
        let garment = pressed.garment
        let writer: NSPasteboardWriting
        if garment.kind != .picture {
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
        beginDraggingSession(with: [item], event: event, source: self)
    }

    /// Solo copiar: si se permitiera mover, el Finder se llevaría la captura original.
    func draggingSession(_ session: NSDraggingSession, sourceOperationMaskFor context: NSDraggingContext) -> NSDragOperation { .copy }

    // MARK: Teclado

    override func keyDown(with event: NSEvent) {
        if !onKey(event) { super.keyDown(with: event) }
    }

    override func flagsChanged(with event: NSEvent) {
        scene.showsNumbers = event.modifierFlags.intersection(.deviceIndependentFlagsMask) == .command
    }
}
