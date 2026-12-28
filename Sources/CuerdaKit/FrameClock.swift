import AppKit

/// Avisa en cada fotograma de la pantalla en la que está la vista.
@MainActor
final class FrameClock: NSObject {
    private let tick: (CGFloat) -> Void
    private var last = CACurrentMediaTime()
    private var cancel: () -> Void = {}

    /// - Parameter tick: recibe los segundos transcurridos desde el fotograma anterior.
    init(_ view: NSView, tick: @escaping (CGFloat) -> Void) {
        self.tick = tick
        super.init()
        if #available(macOS 14.0, *) {
            let link = view.displayLink(target: self, selector: #selector(frame))
            link.add(to: .main, forMode: .common)
            cancel = { link.invalidate() }
        } else {
            let timer = Timer(timeInterval: 1 / 60, target: self, selector: #selector(frame), userInfo: nil, repeats: true)
            RunLoop.main.add(timer, forMode: .common)
            cancel = { timer.invalidate() }
        }
    }

    func stop() {
        cancel()
        cancel = {}
    }

    @objc private func frame() {
        let now = CACurrentMediaTime()
        let elapsed = now - last
        last = now
        tick(CGFloat(elapsed))
    }
}
