import CoreGraphics
import Foundation

/// La curva de la cuerda: una catenaria de lado a lado de la pantalla.
struct RopeShape {
    private static let endHeight: CGFloat = 17
    private static let tension: CGFloat = 1.2

    private let width: CGFloat
    private let sag: CGFloat

    init(width: CGFloat) {
        self.width = max(1, width)
        sag = min(24, max(10, width / 80))
    }

    func height(at x: CGFloat) -> CGFloat {
        let u = x / width * 2 - 1
        return Self.endHeight + sag * (1 - (cosh(Self.tension * u) - 1) / (cosh(Self.tension) - 1))
    }

    /// Inclinación en radianes: cada prenda cuelga siguiendo la cuerda.
    func slope(at x: CGFloat) -> CGFloat {
        atan2(height(at: x + 1) - height(at: x - 1), 2)
    }
}
