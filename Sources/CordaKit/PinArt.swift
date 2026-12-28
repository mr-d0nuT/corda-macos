import AppKit

/// Una pinza de madera vista de frente y un poco de lado. Son dos palas unidas por un muelle:
/// la de atrás se dibuja antes que lo que sujeta y la de delante después, y así lo muerde.
///
/// El origen es el punto de la cuerda. Lo más lejano se ve más a la derecha.
struct PinArt {
    let back, front: Sprite

    private struct Wood {
        let light, face, shade, side, line: CGColor
        static let plain = Wood(light: rgb(250, 226, 182), face: rgb(229, 193, 138), shade: rgb(203, 160, 102), side: rgb(154, 109, 60), line: rgb(84, 52, 20, 0.6))
        /// Las de lo fijado van pintadas de rojo.
        static let red = Wood(light: rgb(245, 142, 116), face: rgb(218, 88, 64), shade: rgb(188, 64, 44), side: rgb(126, 36, 24), line: rgb(74, 16, 8, 0.6))
    }

    private static let top: CGFloat = -17
    private static let spring: CGFloat = -7.5
    private static let tip: CGFloat = 16

    init(red: Bool, scale: CGFloat) {
        let wood: Wood = red ? .red : .plain
        // Con más detalle del que cabe, porque se balancean y se vuelven a muestrear.
        let scale = scale * 1.5
        let area = CGRect(x: -14, y: -26, width: 34, height: 52)
        back = Sprite(area, scale: scale) { Self.drawBack(wood, $0) }
        front = Sprite(area, scale: scale) { Self.drawFront(wood, scale, $0) }
    }

    /// - Parameter open: 0 cerrada, 1 abierta: las palas se separan.
    func drawBack(in context: CGContext, posture: CGAffineTransform, open: CGFloat = 0, opacity: CGFloat = 1) {
        context.draw(back, posture: CGAffineTransform(translationX: 3 * open, y: -open).concatenating(posture), opacity: opacity)
    }

    func drawFront(in context: CGContext, posture: CGAffineTransform, open: CGFloat = 0, opacity: CGFloat = 1) {
        context.draw(front, posture: CGAffineTransform(translationX: -2 * open, y: open).concatenating(posture), opacity: opacity)
    }

    /// De la pala de atrás solo asoma el mango: lo demás queda tapado por lo que sujeta.
    private static func drawBack(_ wood: Wood, _ context: CGContext) {
        let face = CGPath.through([CGPoint(x: 2.6, y: top - 1.6), CGPoint(x: 8.6, y: top - 2.2), CGPoint(x: 5.2, y: tip - 2), CGPoint(x: 0, y: tip - 2)], closed: true)
        let side = CGPath.through([CGPoint(x: 8.6, y: top - 2.2), CGPoint(x: 11.2, y: top - 3.4), CGPoint(x: 7.2, y: tip - 3), CGPoint(x: 5.2, y: tip - 2)], closed: true)
        let cap = CGPath.through([CGPoint(x: 2.6, y: top - 1.6), CGPoint(x: 5.2, y: top - 2.9), CGPoint(x: 11.2, y: top - 3.4), CGPoint(x: 8.6, y: top - 2.2)], closed: true)
        context.fill(face, wood.shade)
        // Más oscura hacia el muelle, donde la pala de delante le quita la luz.
        context.saveGState()
        context.addPath(face)
        context.clip()
        context.gradient(from: rgb(40, 22, 4, 0), at: CGPoint(x: 0, y: top), to: rgb(40, 22, 4, 0.5), at: CGPoint(x: 0, y: spring))
        context.restoreGState()
        context.fill(side, wood.side)
        context.fill(cap, wood.light)
        for path in [face, side, cap] { context.stroke(path, wood.line, width: 0.45) }
    }

    private static func drawFront(_ wood: Wood, _ scale: CGFloat, _ context: CGContext) {
        // El rollo del muelle, entre las dos palas.
        for (index, x) in [CGFloat(7.2), 6, 4.8].enumerated() {
            let ring = CGPath(ellipseIn: CGRect(x: x - 1.9, y: spring - 3, width: 3.8, height: 6), transform: nil)
            context.stroke(ring, rgb(70, 72, 78), width: 1.5)
            context.stroke(ring, index == 2 ? rgb(226, 228, 233) : rgb(168, 171, 178), width: 0.8)
        }

        // La cara de delante: el mango se echa un poco hacia quien mira y la punta muerde.
        let face = CGMutablePath()
        face.move(to: CGPoint(x: -5.4, y: top + 1.6))
        face.addQuadCurve(to: CGPoint(x: -4.2, y: top + 0.3), control: CGPoint(x: -5.4, y: top + 0.4))
        face.addLine(to: CGPoint(x: 2.4, y: top - 0.2))
        face.addLine(to: CGPoint(x: 3.3, y: spring))
        face.addLine(to: CGPoint(x: 2.9, y: tip - 1.2))
        face.addQuadCurve(to: CGPoint(x: 1.7, y: tip), control: CGPoint(x: 2.8, y: tip))
        face.addLine(to: CGPoint(x: -2.4, y: tip + 0.3))
        face.addQuadCurve(to: CGPoint(x: -3.6, y: tip - 1), control: CGPoint(x: -3.5, y: tip + 0.2))
        face.addLine(to: CGPoint(x: -4.4, y: spring))
        face.closeSubpath()
        let side = CGMutablePath()
        side.move(to: CGPoint(x: 2.4, y: top - 0.2))
        side.addLine(to: CGPoint(x: 5, y: top - 1.4))
        side.addLine(to: CGPoint(x: 5.9, y: spring))
        side.addLine(to: CGPoint(x: 5.5, y: 1))
        side.addQuadCurve(to: CGPoint(x: 5.3, y: 5.6), control: CGPoint(x: 3.7, y: 3.3))   // la muesca para la cuerda
        side.addLine(to: CGPoint(x: 4.3, y: tip - 2.2))
        side.addLine(to: CGPoint(x: 1.9, y: tip))
        side.addLine(to: CGPoint(x: 2.9, y: tip - 1.2))
        side.addLine(to: CGPoint(x: 3.3, y: spring))
        side.closeSubpath()
        let cap = CGPath.through([CGPoint(x: -4.4, y: top + 0.4), CGPoint(x: -1.7, y: top - 0.9), CGPoint(x: 5, y: top - 1.4), CGPoint(x: 2.4, y: top - 0.2)], closed: true)

        // La sombra cae sobre lo que sujeta.
        context.saveGState()
        context.setShadow(offset: CGSize(width: 2 * scale, height: -1.6 * scale), blur: 3.4 * scale, color: rgb(20, 12, 2, 0.5))
        context.beginTransparencyLayer(auxiliaryInfo: nil)
        context.fill(side, wood.side)
        context.fill(face, wood.face)
        context.endTransparencyLayer()
        context.restoreGState()

        context.saveGState()
        context.addPath(face)
        context.clip()
        context.gradient(from: wood.light, at: CGPoint(x: -5, y: 0), to: wood.shade, at: CGPoint(x: 3.4, y: 0))
        for (x, bend) in [(CGFloat(-2.6), CGFloat(0.7)), (-0.4, -0.5), (1.5, 0.5)] {   // las vetas
            let grain = CGMutablePath()
            grain.move(to: CGPoint(x: x - 0.6, y: top))
            grain.addQuadCurve(to: CGPoint(x: x, y: tip), control: CGPoint(x: x + bend * 2, y: 0))
            context.stroke(grain, wood.line.copy(alpha: 0.2)!, width: 0.4)
        }
        // La punta va rebajada para entrar mejor.
        context.gradient(from: rgb(255, 255, 255, 0), at: CGPoint(x: 0, y: tip - 5), to: rgb(255, 250, 235, 0.42), at: CGPoint(x: 0, y: tip - 1))
        context.restoreGState()
        context.fill(cap, wood.light)
        for path in [face, side, cap] as [CGPath] { context.stroke(path, wood.line, width: 0.45) }

        // El alambre abraza la pala y sigue por el canto.
        for y in [spring - 1.5, spring + 1.1] {
            let wire = CGPath.through([CGPoint(x: -4.9, y: y + 0.5), CGPoint(x: 3.2, y: y), CGPoint(x: 6, y: y - 1.1)], closed: false)
            context.stroke(wire, rgb(52, 40, 24, 0.55), width: 2)
            context.stroke(wire, rgb(150, 153, 160), width: 1.35)
            context.stroke(CGPath.through([CGPoint(x: -4.7, y: y + 0.2), CGPoint(x: 3, y: y - 0.3)], closed: false), rgb(250, 251, 253), width: 0.5)
        }
    }
}
