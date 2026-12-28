import AppKit

/// Dibuja las prendas. El origen es el punto de la cuerda del que cuelgan: la tela se
/// dobla un poco por encima y dos pinzas de madera la sujetan por las esquinas.
enum GarmentArt {
    private static let maxPicture = CGSize(width: 150, height: 98)
    private static let minPicture = CGSize(width: 84, height: 50)
    private static let hem: CGFloat = 8
    private static let fold: CGFloat = 5
    private static let corner: CGFloat = 3.5
    private static let pinInset: CGFloat = 17

    private struct Fabric {
        let cloth, thread, ink, faint: CGColor
        static let linen = Fabric(cloth: rgb(250, 245, 234), thread: rgb(200, 184, 152), ink: rgb(52, 46, 38), faint: rgb(112, 102, 86))
        static let denim = Fabric(cloth: rgb(58, 88, 134), thread: rgb(222, 178, 108), ink: rgb(244, 246, 250), faint: rgb(190, 204, 226))
    }

    // MARK: Medidas

    /// La tela completa, dobladillo incluido.
    static func cloth(_ garment: Garment) -> CGRect {
        var size = maxPicture
        if let picture = garment.picture {
            let scale = min(size.width / CGFloat(picture.width), size.height / CGFloat(picture.height))
            size.width = max(minPicture.width, CGFloat(picture.width) * scale)
            size.height = max(minPicture.height, CGFloat(picture.height) * scale)
        }
        return CGRect(x: -size.width / 2 - hem, y: -fold, width: size.width + hem * 2, height: fold + size.height + hem * 2)
    }

    private static func inside(_ cloth: CGRect) -> CGRect {
        CGRect(x: cloth.minX + hem, y: hem, width: cloth.width - hem * 2, height: cloth.maxY - hem * 2)
    }

    /// Distancia de cada pinza al centro de la prenda.
    static func pinOffset(_ garment: Garment) -> CGFloat { cloth(garment).width / 2 - pinInset }

    static func cross(_ garment: Garment) -> CGPoint {
        let inside = Self.inside(Self.cloth(garment))
        return CGPoint(x: inside.maxX - 11, y: inside.minY + 21)
    }

    // MARK: Prendas

    static func sprite(_ garment: Garment, hovered: Bool = false, selected: Bool = false, scale: CGFloat) -> Sprite {
        let cloth = Self.cloth(garment)
        return Sprite(cloth.insetBy(dx: -24, dy: -24), scale: scale) { context in
            let inside = Self.inside(cloth)
            let fabric: Fabric = garment.kind == .link ? .denim : .linen
            let shape = Self.shape(cloth)

            // La sombra se mide en píxeles y con el eje vertical hacia arriba.
            context.saveGState()
            context.setShadow(offset: CGSize(width: 1.5 * scale, height: -5 * scale), blur: (hovered ? 17 : 13) * scale,
                              color: rgb(20, 14, 4, hovered ? 0.42 : 0.32))
            context.fill(shape, fabric.cloth)
            context.restoreGState()
            context.stroke(shape, rgb(40, 28, 8, 0.24), width: 0.7)

            switch garment.kind {
            case .picture: drawPicture(garment, inside, context)
            case .note: drawNote(garment, inside, fabric)
            case .link: drawLink(garment, inside, fabric, context)
            case .file: drawFile(garment, inside, fabric, context)
            }
            drawFolds(shape, cloth, pinOffset(garment), context)

            let seam = CGRect(x: cloth.minX + 3.6, y: 3.6, width: cloth.width - 7.2, height: cloth.maxY - 7.2)
            context.stroke(.rounded(seam, 2), fabric.thread, width: 0.9, dash: [3, 2.6])
            if selected { context.stroke(shape, Theme.accent, width: 2.6) }
        }
    }

    /// Un rectángulo que cede un poco entre las dos pinzas y por el bajo.
    private static func shape(_ r: CGRect) -> CGPath {
        let dip: CGFloat = 3
        let path = CGMutablePath()
        path.move(to: CGPoint(x: r.minX, y: r.minY + corner))
        path.addQuadCurve(to: CGPoint(x: r.minX + corner, y: r.minY), control: CGPoint(x: r.minX, y: r.minY))
        path.addLine(to: CGPoint(x: r.minX + pinInset, y: r.minY))
        path.addQuadCurve(to: CGPoint(x: r.maxX - pinInset, y: r.minY), control: CGPoint(x: r.midX, y: r.minY + dip * 2))
        path.addLine(to: CGPoint(x: r.maxX - corner, y: r.minY))
        path.addQuadCurve(to: CGPoint(x: r.maxX, y: r.minY + corner), control: CGPoint(x: r.maxX, y: r.minY))
        path.addLine(to: CGPoint(x: r.maxX, y: r.maxY - corner))
        path.addQuadCurve(to: CGPoint(x: r.maxX - corner, y: r.maxY), control: CGPoint(x: r.maxX, y: r.maxY))
        path.addCurve(to: CGPoint(x: r.minX + corner, y: r.maxY),
                      control1: CGPoint(x: r.width / 6, y: r.maxY - dip), control2: CGPoint(x: -r.width / 6, y: r.maxY + dip))
        path.addQuadCurve(to: CGPoint(x: r.minX, y: r.maxY - corner), control: CGPoint(x: r.minX, y: r.maxY))
        path.closeSubpath()
        return path
    }

    /// Pliegues suaves que nacen en cada pinza.
    private static func drawFolds(_ shape: CGPath, _ cloth: CGRect, _ pinOffset: CGFloat, _ context: CGContext) {
        let clear = rgb(30, 20, 0, 0)
        context.saveGState()
        context.addPath(shape)
        context.clip()
        for x in [-pinOffset, pinOffset] {
            let foot = x + (x < 0 ? 9 : -9)
            context.saveGState()
            context.addPath(.through([CGPoint(x: x, y: cloth.minY), CGPoint(x: foot + 7, y: cloth.maxY), CGPoint(x: foot - 7, y: cloth.maxY)], closed: true))
            context.clip()
            context.gradient(from: rgb(30, 20, 0, 0.08), at: CGPoint(x: 0, y: cloth.minY), to: clear, at: CGPoint(x: 0, y: cloth.maxY))
            context.restoreGState()
        }
        context.clip(to: CGRect(x: cloth.minX, y: 0, width: cloth.width, height: 12))
        context.gradient(from: rgb(30, 20, 0, 0.13), at: .zero, to: clear, at: CGPoint(x: 0, y: 12))
        context.restoreGState()
    }

    private static func drawPicture(_ garment: Garment, _ area: CGRect, _ context: CGContext) {
        let edge = CGPath.rounded(area, 2)
        if let picture = garment.picture {
            // Llena el hueco sin deformarse; lo que sobra se recorta por igual a cada lado.
            let scale = max(area.width / CGFloat(picture.width), area.height / CGFloat(picture.height))
            let size = CGSize(width: CGFloat(picture.width) * scale, height: CGFloat(picture.height) * scale)
            context.saveGState()
            context.addPath(edge)
            context.clip()
            context.drawUpright(picture, in: CGRect(x: area.midX - size.width / 2, y: area.midY - size.height / 2, width: size.width, height: size.height))
            context.restoreGState()
        }
        context.stroke(edge, rgb(40, 28, 8, 0.18), width: 0.6)
    }

    private static func drawNote(_ garment: Garment, _ r: CGRect, _ fabric: Fabric) {
        // Con lo que cabe sobra: medir un texto enorme sería lento.
        let text = String(garment.text.prefix(900)).trimmingCharacters(in: .whitespacesAndNewlines)
        let lines = text.split(separator: "\n", maxSplits: 1, omittingEmptySubsequences: true)
        let code = isCode(text)
        let titled = !code && lines.count == 2 && lines[0].count <= 48
        var y = r.minY + 9
        let limit = r.maxY - 15

        if titled {
            let title = Lettering(String(lines[0]), .systemFont(ofSize: 11.5, weight: .semibold), fabric.ink, fitting: CGSize(width: r.width - 8, height: 30))
            title.draw(at: CGPoint(x: r.minX + 4, y: y))
            y += title.size.height + 2
        }
        if limit - y > 12 {
            let body = titled ? String(lines[1]).trimmingCharacters(in: .whitespacesAndNewlines) : text
            let font: NSFont = code ? .monospacedSystemFont(ofSize: 8.6, weight: .regular) : .systemFont(ofSize: 10)
            Lettering(body, font, titled ? fabric.faint : fabric.ink, fitting: CGSize(width: r.width - 8, height: limit - y))
                .draw(at: CGPoint(x: r.minX + 4, y: y))
        }
        drawTime(garment, r, fabric)
    }

    private static func drawLink(_ garment: Garment, _ r: CGRect, _ fabric: Fabric, _ context: CGContext) {
        let address = URL(string: garment.text)
        let host = address?.host ?? garment.title
        let site = host.hasPrefix("www.") ? String(host.dropFirst(4)) : host
        let path = (address?.path ?? "").trimmingCharacters(in: CharacterSet(charactersIn: "/"))

        // Parche cosido con la inicial del sitio.
        let patch = CGRect(x: r.minX + 4, y: r.minY + 12, width: 26, height: 26)
        context.fill(.rounded(patch, 5), fabric.thread)
        context.stroke(.rounded(patch.insetBy(dx: 2.6, dy: 2.6), 3), rgb(92, 60, 14, 0.6), width: 0.7, dash: [1.6, 1.8])
        let initial = Lettering(site.prefix(1).uppercased(), .systemFont(ofSize: 14, weight: .semibold), rgb(62, 42, 16), fitting: patch.size)
        initial.draw(at: CGPoint(x: patch.midX - initial.size.width / 2, y: patch.midY - initial.size.height / 2))

        Lettering(site, .systemFont(ofSize: 12, weight: .semibold), fabric.ink, fitting: CGSize(width: r.width - 8, height: 17))
            .draw(at: CGPoint(x: r.minX + 4, y: r.minY + 44))
        if !path.isEmpty {
            Lettering(String(path.prefix(200)), .systemFont(ofSize: 9.5), fabric.faint, fitting: CGSize(width: r.width - 8, height: 26))
                .draw(at: CGPoint(x: r.minX + 4, y: r.minY + 60))
        }
        drawTime(garment, r, fabric)
    }

    private static func drawFile(_ garment: Garment, _ r: CGRect, _ fabric: Fabric, _ context: CGContext) {
        // El icono que le pone el Finder; el de un archivo que ya no está es una hoja en blanco.
        let icon = NSWorkspace.shared.icon(forFile: garment.file?.path ?? "")
        var area = CGRect(x: r.minX + 2, y: r.minY + 9, width: 40, height: 40)
        if let image = icon.cgImage(forProposedRect: &area, context: NSGraphicsContext.current, hints: [.interpolation: NSImageInterpolation.high.rawValue]) {
            context.drawUpright(image, in: CGRect(x: r.minX + 2, y: r.minY + 9, width: 40, height: 40))
        }
        Lettering(garment.title, .systemFont(ofSize: 11, weight: .semibold), fabric.ink, fitting: CGSize(width: r.width - 8, height: 28))
            .draw(at: CGPoint(x: r.minX + 4, y: r.minY + 52))
        // Dice si lo que cuelga es solo un acceso o el archivo está aquí.
        Lettering(garment.origin != nil ? "Original" : garment.kept ? "Copia" : "Acceso directo", .systemFont(ofSize: 8.2), fabric.faint)
            .draw(at: CGPoint(x: r.minX + 4, y: r.maxY - 12))
        drawTime(garment, r, fabric)
    }

    private static func drawTime(_ garment: Garment, _ r: CGRect, _ fabric: Fabric) {
        let time = Lettering(garment.hungAt.formatted(date: .omitted, time: .shortened), .systemFont(ofSize: 8.2), fabric.faint)
        time.draw(at: CGPoint(x: r.maxX - 4 - time.size.width, y: r.maxY - 12))
    }

    private static func isCode(_ text: String) -> Bool {
        text.contains("\n") && text.filter { "{}();=<>[]".contains($0) }.count > text.count / 22
    }

    // MARK: Pinzas

    /// Pinza de madera centrada en la cuerda. Las de lo fijado van pintadas de rojo.
    static func pin(red: Bool, scale: CGFloat) -> Sprite {
        let light = red ? rgb(224, 108, 84) : rgb(233, 200, 148)
        let dark = red ? rgb(168, 62, 44) : rgb(184, 138, 82)
        return Sprite(CGRect(x: -10, y: -16, width: 20, height: 38), scale: scale) { context in
            context.fill(.rounded(CGRect(x: -4.6, y: -11, width: 11, height: 29), 3), rgb(0, 0, 0, 0.2))
            for side: CGFloat in [-1, 1] {
                // Las dos palas se abren hacia arriba y se juntan sobre la tela.
                let leg = CGPath.through([CGPoint(x: side * 0.4, y: 16), CGPoint(x: side * 3.9, y: 15),
                                          CGPoint(x: side * 5, y: -12), CGPoint(x: side * 1.7, y: -12.6)], closed: true)
                context.saveGState()
                context.addPath(leg)
                context.clip()
                context.gradient(from: side < 0 ? light : dark, at: CGPoint(x: min(side * 0.4, side * 5), y: 0),
                                 to: side < 0 ? dark : light, at: CGPoint(x: max(side * 0.4, side * 5), y: 0))
                context.restoreGState()
                context.stroke(leg, rgb(70, 40, 10, 0.43), width: 0.5)
            }
            // El muelle
            context.fill(.rounded(CGRect(x: -5.2, y: -2.2, width: 10.4, height: 3.4), 1.7), rgb(150, 152, 158))
            context.fill(.rounded(CGRect(x: -4.4, y: -1.8, width: 8.8, height: 0.9), 0.45), rgb(255, 255, 255, 0.6))
        }
    }

    // MARK: Piezas comunes

    static func crossButton(hot: Bool, scale: CGFloat) -> Sprite {
        Sprite(CGRect(x: -14, y: -14, width: 28, height: 28), scale: scale) { context in
            func circle(_ radius: CGFloat, _ y: CGFloat = 0) -> CGPath {
                CGPath(ellipseIn: CGRect(x: -radius, y: y - radius, width: radius * 2, height: radius * 2), transform: nil)
            }
            context.fill(circle(10.6, 1), rgb(0, 0, 0, 0.24))
            context.fill(circle(9.6), hot ? rgb(206, 66, 48) : rgb(52, 46, 40))
            context.stroke(circle(9.6), rgb(255, 255, 255, 0.82), width: 1.1)
            for side: CGFloat in [-1, 1] {
                context.stroke(.through([CGPoint(x: -3.1 * side, y: -3.1), CGPoint(x: 3.1 * side, y: 3.1)], closed: false), rgb(255, 255, 255), width: 1.7)
            }
        }
    }

    /// Aviso corto, centrado en el origen.
    static func label(_ text: String, size: CGFloat, theme: Theme, scale: CGFloat) -> Sprite {
        let letters = Lettering(text, .systemFont(ofSize: size, weight: .semibold), theme.ink)
        let box = CGRect(x: -letters.size.width / 2 - 11, y: -letters.size.height / 2 - 4, width: letters.size.width + 22, height: letters.size.height + 8)
        return Sprite(box.insetBy(dx: -14, dy: -14), scale: scale) { context in
            context.saveGState()
            context.setShadow(offset: CGSize(width: 0, height: -3 * scale), blur: 9 * scale, color: rgb(0, 0, 0, 0.26))
            context.fill(.rounded(box, 7), theme.surface)
            context.restoreGState()
            context.stroke(.rounded(box, 7), theme.outline, width: 1)
            letters.draw(at: CGPoint(x: -letters.size.width / 2, y: -letters.size.height / 2))
        }
    }

    static func rope(width: CGFloat, scale: CGFloat) -> Sprite {
        let shape = RopeShape(width: width)
        let points = (0...90).map { step -> CGPoint in
            let x = -6 + (width + 12) * CGFloat(step) / 90
            return CGPoint(x: x, y: shape.height(at: x))
        }
        let path = CGPath.through(points, closed: false)
        return Sprite(CGRect(x: 0, y: 0, width: width, height: 60), scale: scale) { context in
            context.saveGState()
            context.translateBy(x: 0, y: 2)
            context.stroke(path, rgb(0, 0, 0, 0.13), width: 5.5)
            context.stroke(path, rgb(0, 0, 0, 0.2), width: 3.6)
            context.restoreGState()
            context.stroke(path, rgb(138, 104, 62), width: 3.8)
            context.stroke(path, rgb(196, 160, 108), width: 2.8)
            context.stroke(path, rgb(232, 206, 160), width: 1.7, dash: [2.2, 3.6])   // los cabos trenzados
        }
    }

    /// El nudo que separa lo fijado del resto.
    static func knot(scale: CGFloat) -> Sprite {
        Sprite(CGRect(x: -12, y: -10, width: 24, height: 30), scale: scale) { context in
            context.stroke(.through([CGPoint(x: -1, y: 2), CGPoint(x: -5, y: 14)], closed: false), rgb(196, 160, 108), width: 1.8)
            context.stroke(.through([CGPoint(x: 1, y: 2), CGPoint(x: 3.5, y: 16)], closed: false), rgb(196, 160, 108), width: 1.8)
            for angle: CGFloat in [32, -32] {
                context.saveGState()
                context.rotate(by: angle * .pi / 180)
                let loop = CGPath(ellipseIn: CGRect(x: -6.4, y: -4.2, width: 12.8, height: 8.4), transform: nil)
                context.fill(loop, rgb(214, 182, 132))
                context.stroke(loop, rgb(138, 104, 62), width: 0.9)
                context.restoreGState()
            }
        }
    }

    // MARK: Icono

    /// Una camiseta tendida, en un lienzo de 32 × 32.
    static func shirt(_ context: CGContext, cloth: CGColor, rope: CGColor, pin: CGColor, ropeFrom left: CGFloat = 0, to right: CGFloat = 32) {
        context.stroke(.through([CGPoint(x: left, y: 8), CGPoint(x: right, y: 8)], closed: false), rope, width: 2.2)
        let outline = [(8, 8), (13, 8), (16, 11), (19, 8), (24, 8), (30, 14), (26, 18), (23, 16), (23, 28), (9, 28), (9, 16), (6, 18), (2, 14)]
        context.fill(.through(outline.map { CGPoint(x: $0.0, y: $0.1) }, closed: true), cloth)
        for x: CGFloat in [8.5, 20.5] { context.fill(.rounded(CGRect(x: x, y: 3, width: 3, height: 9), 1), pin) }
    }

    static func appIcon(side: CGFloat) -> CGImage {
        Sprite(CGRect(x: 0, y: 0, width: 1024, height: 1024), scale: side / 1024) { context in
            // La plantilla de iconos de macOS deja 100 puntos de aire a cada lado.
            let tile = CGPath.rounded(CGRect(x: 100, y: 100, width: 824, height: 824), 185)
            context.saveGState()
            context.setShadow(offset: CGSize(width: 0, height: -12 * side / 1024), blur: 28 * side / 1024, color: rgb(0, 0, 0, 0.3))
            context.fill(tile, rgb(250, 245, 234))
            context.restoreGState()
            context.saveGState()
            context.addPath(tile)
            context.clip()
            context.gradient(from: rgb(201, 220, 232), at: CGPoint(x: 0, y: 100), to: rgb(250, 245, 234), at: CGPoint(x: 0, y: 924))
            context.translateBy(x: 192, y: 200)
            context.scaleBy(x: 20, y: 20)
            shirt(context, cloth: rgb(58, 88, 134), rope: rgb(176, 136, 82), pin: rgb(214, 160, 92), ropeFrom: -8, to: 40)
            context.restoreGState()
        }.image
    }
}
