import AppKit

/// Un dibujo ya hecho, con el sitio que ocupa. Se repinta solo cuando cambia lo que muestra.
struct Sprite {
    let image: CGImage
    let frame: CGRect

    /// Dibuja con las coordenadas creciendo hacia abajo, como en las vistas de la cuerda.
    init(_ area: CGRect, scale: CGFloat, draw: (CGContext) -> Void) {
        let frame = area.integral
        let context = CGContext(data: nil,
                                width: max(1, Int((frame.width * scale).rounded(.up))),
                                height: max(1, Int((frame.height * scale).rounded(.up))),
                                bitsPerComponent: 8, bytesPerRow: 0,
                                space: CGColorSpace(name: CGColorSpace.sRGB)!,
                                bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
        context.scaleBy(x: scale, y: scale)
        context.translateBy(x: -frame.minX, y: frame.maxY)
        context.scaleBy(x: 1, y: -1)
        context.interpolationQuality = .high
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(cgContext: context, flipped: true)
        draw(context)
        NSGraphicsContext.restoreGraphicsState()
        image = context.makeImage()!
        self.frame = frame
    }
}

extension CGContext {
    /// CoreGraphics pinta las imágenes hacia arriba; en estas coordenadas hay que darles la vuelta.
    func drawUpright(_ image: CGImage, in area: CGRect) {
        saveGState()
        translateBy(x: area.minX, y: area.maxY)
        scaleBy(x: 1, y: -1)
        draw(image, in: CGRect(origin: .zero, size: area.size))
        restoreGState()
    }

    func draw(_ sprite: Sprite, at point: CGPoint = .zero) {
        drawUpright(sprite.image, in: sprite.frame.offsetBy(dx: point.x, dy: point.y))
    }

    func draw(_ sprite: Sprite, posture: CGAffineTransform, opacity: CGFloat = 1) {
        guard opacity > 0 else { return }
        saveGState()
        concatenate(posture)
        setAlpha(opacity)
        draw(sprite)
        restoreGState()
    }

    func fill(_ path: CGPath, _ color: CGColor) {
        addPath(path)
        setFillColor(color)
        fillPath()
    }

    func stroke(_ path: CGPath, _ color: CGColor, width: CGFloat, dash: [CGFloat] = [], phase: CGFloat = 0) {
        saveGState()
        addPath(path)
        setStrokeColor(color)
        setLineWidth(width)
        setLineCap(.round)
        setLineJoin(.round)
        setLineDash(phase: phase, lengths: dash)
        strokePath()
        restoreGState()
    }

    func gradient(from: CGColor, at start: CGPoint, to: CGColor, at end: CGPoint) {
        guard let gradient = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB), colors: [from, to] as CFArray, locations: nil) else { return }
        drawLinearGradient(gradient, start: start, end: end, options: [.drawsBeforeStartLocation, .drawsAfterEndLocation])
    }
}

extension CGContext {
    /// Un resplandor que se apaga hacia fuera.
    func glow(_ color: CGColor, at center: CGPoint, radius: CGFloat) {
        guard let clear = color.copy(alpha: 0),
              let gradient = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB), colors: [color, clear] as CFArray, locations: nil) else { return }
        drawRadialGradient(gradient, startCenter: center, startRadius: 0, endCenter: center, endRadius: radius, options: [])
    }
}

extension CGPath {
    static func rounded(_ area: CGRect, _ radius: CGFloat) -> CGPath {
        let radius = max(0, min(radius, area.width / 2, area.height / 2))
        return CGPath(roundedRect: area, cornerWidth: radius, cornerHeight: radius, transform: nil)
    }

    static func through(_ points: [CGPoint], closed: Bool) -> CGPath {
        let path = CGMutablePath()
        path.addLines(between: points)
        if closed { path.closeSubpath() }
        return path
    }
}

func rgb(_ red: Int, _ green: Int, _ blue: Int, _ alpha: CGFloat = 1) -> CGColor {
    CGColor(srgbRed: CGFloat(red) / 255, green: CGFloat(green) / 255, blue: CGFloat(blue) / 255, alpha: alpha)
}

/// Colores de avisos y ventanas. Las prendas no cambian: la tela es la misma de día y de noche.
struct Theme: Equatable {
    var dark = false

    static let accent = rgb(62, 104, 164)
    var surface: CGColor { dark ? rgb(44, 45, 50) : rgb(252, 250, 246) }
    var ink: CGColor { dark ? rgb(240, 238, 233) : rgb(40, 37, 33) }
    var outline: CGColor { dark ? rgb(255, 255, 255, 0.2) : rgb(40, 30, 10, 0.15) }
}

/// Un texto que se recorta con puntos suspensivos si no cabe.
struct Lettering {
    private let string: NSAttributedString
    let size: CGSize

    init(_ text: String, _ font: NSFont, _ color: CGColor, fitting: CGSize = CGSize(width: 900, height: 40), middle: Bool = false) {
        let style = NSMutableParagraphStyle()
        // En los nombres de archivo se quita lo del medio, para que se siga viendo la extensión.
        style.lineBreakMode = middle ? .byTruncatingMiddle : .byWordWrapping
        string = NSAttributedString(string: text, attributes: [
            .font: font, .foregroundColor: NSColor(cgColor: color) ?? .black, .paragraphStyle: style
        ])
        let needed = string.boundingRect(with: fitting, options: Self.options).size
        size = CGSize(width: min(fitting.width, ceil(needed.width)), height: min(fitting.height, ceil(needed.height)))
    }

    private static let options: NSString.DrawingOptions = [.usesLineFragmentOrigin, .truncatesLastVisibleLine]

    func draw(at point: CGPoint) {
        string.draw(with: CGRect(origin: point, size: size), options: Self.options)
    }
}
