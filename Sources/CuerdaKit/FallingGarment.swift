import AppKit

/// La prenda descolgada mientras cae. Va en una ventana propia, transparente a los clics,
/// porque la de la cuerda es una franja estrecha y la cortaría.
@MainActor
final class FallingGarment {
    private static let around: CGFloat = 250
    private static let above: CGFloat = 16
    private static var falling: [FallingGarment] = []

    private final class Stage: NSView {
        let art: FallingArt
        var time: CGFloat = 0

        init(_ art: FallingArt, size: NSSize) {
            self.art = art
            super.init(frame: NSRect(origin: .zero, size: size))
        }

        required init?(coder: NSCoder) { nil }
        override var isFlipped: Bool { true }

        override func draw(_ dirtyRect: NSRect) {
            guard let context = NSGraphicsContext.current?.cgContext else { return }
            context.translateBy(x: FallingGarment.around, y: FallingGarment.above)
            art.render(at: time, in: context)
        }
    }

    private let panel: OverlayPanel
    private var clock: FrameClock?

    /// - Parameters:
    ///   - rope: punto de la cuerda del que colgaba, en coordenadas de pantalla.
    ///   - posture: postura que tenía respecto a ese punto.
    static func letGo(_ garment: Garment, from rope: NSPoint, posture: CGAffineTransform, scale: CGFloat) {
        falling.append(FallingGarment(garment, rope, posture, scale))
    }

    private init(_ garment: Garment, _ rope: NSPoint, _ posture: CGAffineTransform, _ scale: CGFloat) {
        let size = NSSize(width: Self.around * 2, height: Self.above + FallMotion.depth + 220)
        panel = OverlayPanel(NSRect(x: rope.x - Self.around, y: rope.y + Self.above - size.height, width: size.width, height: size.height))
        panel.ignoresMouseEvents = true
        let stage = Stage(FallingArt(garment, hanging: posture, scale: scale), size: size)
        panel.contentView = stage
        panel.orderFrontRegardless()
        panel.displayIfNeeded()
        clock = FrameClock(stage) { [weak self] elapsed in
            // Un fotograma perdido al empezar no debe comerse el principio de la caída.
            stage.time += min(0.05, elapsed)
            stage.needsDisplay = true
            if stage.time >= FallMotion.duration { self?.finish() }
        }
    }

    private func finish() {
        clock?.stop()
        panel.orderOut(nil)
        Self.falling.removeAll { $0 === self }
    }
}

/// Ventana sin marco, encima de las demás, que no activa la aplicación.
final class OverlayPanel: NSPanel {
    var onKeyEquivalent: (NSEvent) -> Bool = { _ in false }

    init(_ frame: NSRect) {
        super.init(contentRect: frame, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        level = .statusBar
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        hidesOnDeactivate = false
        isReleasedWhenClosed = false
        animationBehavior = .none
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
    }

    override var canBecomeKey: Bool { !ignoresMouseEvents }
    // Sin esto macOS recolocaría la ventana para que cupiera en la pantalla.
    override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect { frameRect }

    override func performKeyEquivalent(with event: NSEvent) -> Bool {
        onKeyEquivalent(event) || super.performKeyEquivalent(with: event)
    }
}
