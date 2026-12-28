import CoreGraphics
import Foundation

/// Cómo cae una prenda al descolgarla. Primero se abre la pinza de la derecha y la tela
/// gira colgada de la otra; al soltarse también esa, cae por su peso, dando vueltas y
/// ondeando, y se desvanece antes de llegar abajo.
///
/// Las coordenadas crecen hacia abajo y parten del punto de la cuerda.
enum FallMotion {
    private static let swingTime: CGFloat = 0.17
    private static let dropTime: CGFloat = 0.68
    static let duration = swingTime + dropTime

    private static let swingAngle: CGFloat = 24 * .pi / 180   // al abrirse la segunda pinza
    private static let gravity: CGFloat = 2350                // puntos/s²
    private static let pinTime: CGFloat = 0.24

    /// Lo más abajo que llega el punto de cuelgue.
    static let depth = 0.5 * gravity * dropTime * dropTime

    /// - Parameters:
    ///   - hanging: postura que tenía colgada; el movimiento parte justo de ella.
    ///   - pinOffset: distancia de las pinzas al centro.
    static func cloth(at time: CGFloat, hanging: CGAffineTransform, pinOffset: CGFloat) -> CGAffineTransform {
        let swing = min(1, time / swingTime)
        let falling = max(0, time - swingTime)
        // Sigue girando con la velocidad que llevaba, cada vez menos por el aire.
        let spin = 2 * swingAngle / swingTime
        let angle = swingAngle * swing * swing + spin * 0.22 * (1 - exp(-falling / 0.22))
        let flutter = sin(falling * 15) * 8 * min(1, falling * 5) * .pi / 180

        let held = CGPoint(x: -pinOffset, y: 0).applying(hanging)
        return CGAffineTransform(skew: flutter)
            .concatenating(hanging)
            .concatenating(CGAffineTransform(translationX: -held.x, y: -held.y))
            .concatenating(CGAffineTransform(rotationAngle: angle))
            .concatenating(CGAffineTransform(translationX: held.x, y: held.y))
            .concatenating(CGAffineTransform(translationX: -46 * falling + 9 * sin(falling * 8),
                                             y: 0.5 * gravity * falling * falling))
    }

    static func clothOpacity(at time: CGFloat) -> CGFloat {
        let k = min(1, max(0, (time - swingTime - dropTime * 0.45) / (dropTime * 0.55)))
        return 1 - k * k * (3 - 2 * k)
    }

    /// Cada pinza da un saltito al abrirse y desaparece.
    static func pin(at time: CGFloat, right: Bool, hanging: CGAffineTransform, pinOffset: CGFloat) -> (CGAffineTransform, opacity: CGFloat) {
        let progress = min(1, max(0, (time - (right ? 0 : swingTime)) / pinTime))
        let side: CGFloat = right ? 1 : -1
        let posture = CGAffineTransform(rotationAngle: side * 26 * .pi / 180 * progress)
            .concatenating(CGAffineTransform(translationX: side * (pinOffset + 5 * progress), y: -9 * sin(progress * .pi)))
            .concatenating(hanging)
        return (posture, 1 - progress * progress)
    }
}

extension CGAffineTransform {
    /// Tela que se balancea: lo de arriba se queda y lo de abajo se desplaza.
    init(skew angle: CGFloat) {
        self.init(a: 1, b: 0, c: tan(angle), d: 1, tx: 0, ty: 0)
    }
}
