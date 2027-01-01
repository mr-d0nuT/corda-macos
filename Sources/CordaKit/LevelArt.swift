import AppKit

/// El aviso de nivel: una cuerda corta con una pinza que se corre al subir y bajar.
struct LevelArt {
    static let size = CGSize(width: 292, height: 72)
    private static let rope: ClosedRange<CGFloat> = 66...212

    let notice: LevelNotice
    let theme: Theme
    let pin: PinArt

    func render(in context: CGContext) {
        let area = CGRect(origin: .zero, size: Self.size).insetBy(dx: 1, dy: 1)
        let plate = CGPath.rounded(area, 20)
        context.fill(plate, theme.surface)
        context.stroke(plate, theme.outline, width: 1)
        drawSymbol(in: context)

        let font = NSFont.monospacedDigitSystemFont(ofSize: 14, weight: .semibold)
        guard let level = notice.level else {
            let text = Lettering(notice.text, .systemFont(ofSize: 13, weight: .medium), theme.ink, fitting: CGSize(width: 212, height: 36))
            text.draw(at: CGPoint(x: 62, y: Self.size.height / 2 - text.size.height / 2))
            return
        }
        drawRope(level, in: context)
        let text = Lettering(notice.text, font, theme.ink, fitting: CGSize(width: 64, height: 20))
        text.draw(at: CGPoint(x: Self.size.width - 14 - text.size.width, y: Self.size.height / 2 - text.size.height / 2))
    }

    private func drawRope(_ level: Double, in context: CGContext) {
        let from = Self.rope.lowerBound, to = Self.rope.upperBound, middle = Self.size.height / 2
        let x = from + (to - from) * CGFloat(level)
        // La pinza pesa: la cuerda baja un poco donde está.
        let dip = 5 * sin(.pi * CGFloat(level))
        let place = CGPoint(x: x, y: middle + dip)
        let whole = CGPath.through([CGPoint(x: from, y: middle), place, CGPoint(x: to, y: middle)], closed: false)
        context.stroke(whole, theme.dark ? rgb(120, 116, 108) : rgb(196, 184, 162), width: 3)
        if level > 0 {
            let done = CGPath.through([CGPoint(x: from, y: middle), place], closed: false)
            context.stroke(done, theme.dark ? rgb(120, 164, 226) : Theme.accent, width: 3.5)
        }
        let posture = CGAffineTransform(scaleX: 0.9, y: 0.9).concatenating(CGAffineTransform(translationX: place.x, y: place.y))
        pin.drawBack(in: context, posture: posture)
        pin.drawFront(in: context, posture: posture)
    }

    private func drawSymbol(in context: CGContext) {
        let look = NSImage.SymbolConfiguration(pointSize: 19, weight: .medium)
            .applying(.init(paletteColors: [NSColor(cgColor: theme.ink) ?? .labelColor]))
        guard let image = NSImage(systemSymbolName: notice.symbol, accessibilityDescription: nil)?.withSymbolConfiguration(look) else { return }
        let size = image.size
        image.draw(in: CGRect(x: 34 - size.width / 2, y: Self.size.height / 2 - size.height / 2, width: size.width, height: size.height),
                   from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil)
    }
}

/// La ventanita que lo enseña, abajo y en el centro. No recibe clics ni quita el foco a nadie.
@MainActor
final class LevelPanel {
    private final class Canvas: NSView {
        var art: LevelArt?
        override var isFlipped: Bool { true }
        override func draw(_ dirtyRect: NSRect) {
            guard let context = NSGraphicsContext.current?.cgContext else { return }
            art?.render(in: context)
        }
    }

    private let canvas = Canvas(frame: CGRect(origin: .zero, size: LevelArt.size))
    private let pin = PinArt(red: false, scale: 2)
    private lazy var panel: NSPanel = {
        let panel = NSPanel(contentRect: canvas.frame, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: true)
        panel.isOpaque = false
        panel.backgroundColor = .clear
        panel.hasShadow = true
        panel.ignoresMouseEvents = true
        panel.hidesOnDeactivate = false
        panel.isReleasedWhenClosed = false
        panel.level = .screenSaver
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        panel.contentView = canvas
        return panel
    }()
    private var hiding: DispatchWorkItem?

    func show(_ notice: LevelNotice, for seconds: TimeInterval = 1.1) {
        let dark = NSApp.effectiveAppearance.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua
        canvas.art = LevelArt(notice: notice, theme: Theme(dark: dark), pin: pin)
        canvas.needsDisplay = true
        if !panel.isVisible || hiding == nil {
            let screen = NSScreen.screens.first { NSMouseInRect(NSEvent.mouseLocation, $0.frame, false) } ?? NSScreen.main
            if let area = screen?.visibleFrame {
                panel.setFrameOrigin(CGPoint(x: (area.midX - LevelArt.size.width / 2).rounded(), y: area.minY + 90))
            }
        }
        panel.alphaValue = 1
        panel.orderFrontRegardless()
        panel.invalidateShadow()
        hiding?.cancel()
        let work = DispatchWorkItem { [weak self] in MainActor.assumeIsolated { self?.hide() } }
        hiding = work
        DispatchQueue.main.asyncAfter(deadline: .now() + seconds, execute: work)
    }

    private func hide() {
        hiding = nil
        NSAnimationContext.runAnimationGroup({
            $0.duration = 0.25
            panel.animator().alphaValue = 0
        }, completionHandler: { [weak self] in
            MainActor.assumeIsolated {
                guard let self, self.hiding == nil else { return }
                self.panel.orderOut(nil)
            }
        })
    }
}
