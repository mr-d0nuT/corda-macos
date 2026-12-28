import AppKit

/// Los archivos no son tela: cuelgan como una hoja de papel, más pequeña, de una sola pinza,
/// con su primera página a la vista y una etiqueta con el nombre. Las fotos, como una copia en
/// papel: enteras, más grandes y sin nada que las tape.
extension GarmentArt {
    private static let largestPage = CGSize(width: 104, height: 94)
    private static let smallestPage = CGSize(width: 58, height: 52)
    private static let largestPhoto = CGSize(width: 146, height: 92)
    private static let photoBorder: CGFloat = 3.5
    private static let blankPage = CGSize(width: 74, height: 94)
    private static let label = CGSize(width: 98, height: 27)
    private static let above: CGFloat = 6
    private static let dogEar: CGFloat = 13

    private static let ink = rgb(62, 46, 24)

    static func page(_ garment: Garment) -> CGRect {
        var size = blankPage
        if let photo = garment.picture {
            let scale = min(largestPhoto.width / CGFloat(photo.width), largestPhoto.height / CGFloat(photo.height))
            size.width = max(44, CGFloat(photo.width) * scale) + photoBorder * 2
            size.height = max(44, CGFloat(photo.height) * scale) + photoBorder * 2
        } else if let page = garment.page {
            let scale = min(largestPage.width / CGFloat(page.width), largestPage.height / CGFloat(page.height))
            size.width = max(smallestPage.width, CGFloat(page.width) * scale)
            size.height = max(smallestPage.height, CGFloat(page.height) * scale)
        }
        return CGRect(x: -size.width / 2, y: -above, width: size.width, height: size.height)
    }

    /// La etiqueta pisa el bajo de la hoja, pero en las fotos solo el borde.
    private static func label(_ garment: Garment) -> CGRect {
        CGRect(x: -label.width / 2, y: page(garment).maxY - (garment.picture == nil ? 9 : 2), width: label.width, height: label.height)
    }

    /// Lo que ocupa la hoja con su etiqueta.
    static func paper(_ garment: Garment) -> CGRect { page(garment).union(label(garment)) }

    /// - Parameter arriving: cuántos archivos se están arrastrando, o 0 si ya cuelga.
    static func paperSprite(_ garment: Garment, hovered: Bool, selected: Bool, arriving: Int, scale: CGFloat) -> Sprite {
        let page = Self.page(garment), label = Self.label(garment), photo = garment.picture != nil
        // Las fotos se dibujan con más detalle del que cabe: al balancearse se vuelven a muestrear y así no se emborronan.
        let scale = photo ? scale * 1.5 : scale
        return Sprite(paper(garment).insetBy(dx: -26, dy: -24), scale: scale) { context in
            // Si llegan varios, asoman otras hojas por detrás.
            for angle in [CGFloat(-7), 6].prefix(max(0, arriving - 1)) {
                context.saveGState()
                context.rotate(by: angle * .pi / 180)
                context.fill(.rounded(page.offsetBy(dx: 0, dy: 1), 1.5), rgb(236, 233, 226))
                context.stroke(.rounded(page.offsetBy(dx: 0, dy: 1), 1.5), rgb(40, 28, 8, 0.28), width: 0.7)
                context.restoreGState()
            }

            let sheet = photo ? CGPath.rounded(page, 1.5) : .through([CGPoint(x: page.minX, y: page.minY), CGPoint(x: page.maxX - dogEar, y: page.minY),
                                        CGPoint(x: page.maxX, y: page.minY + dogEar), CGPoint(x: page.maxX, y: page.maxY),
                                        CGPoint(x: page.minX, y: page.maxY)], closed: true)
            context.saveGState()
            context.setShadow(offset: CGSize(width: 1.5 * scale, height: -4 * scale), blur: (hovered ? 15 : 10) * scale, color: rgb(20, 14, 4, hovered ? 0.42 : 0.32))
            context.fill(sheet, rgb(255, 255, 254))
            context.restoreGState()

            context.saveGState()
            context.addPath(sheet)
            context.clip()
            if let image = garment.page {
                // Las hojas se leen desde arriba: lo que no quepa se recorta por el bajo. Las fotos se ven enteras.
                let area = photo ? page.insetBy(dx: photoBorder, dy: photoBorder) : page
                let across = area.width / CGFloat(image.width), down = area.height / CGFloat(image.height)
                let fit = photo ? min(across, down) : max(across, down)
                let size = CGSize(width: CGFloat(image.width) * fit, height: CGFloat(image.height) * fit)
                context.drawUpright(image, in: CGRect(x: area.midX - size.width / 2, y: photo ? area.midY - size.height / 2 : area.minY, width: size.width, height: size.height))
            } else {
                drawIcon(garment, CGRect(x: -24, y: 21, width: 48, height: 48), context)
            }
            // La luz resbala por el papel desde la pinza.
            if !photo { context.gradient(from: rgb(30, 20, 0, 0.12), at: CGPoint(x: 0, y: page.minY), to: rgb(30, 20, 0, 0), at: CGPoint(x: 0, y: page.minY + 24)) }
            context.restoreGState()
            context.stroke(sheet, rgb(40, 28, 8, 0.3), width: 0.7)

            if !photo { drawDogEar(page, scale, context) }
            if selected { context.stroke(sheet, Theme.accent, width: 2.6) }
            drawLabel(garment, label, arriving: arriving > 0, selected: selected, scale, context)
            if arriving > 1 { drawCount(arriving, at: CGPoint(x: page.maxX - 1, y: page.minY + 16), context) }
        }
    }

    private static func drawDogEar(_ page: CGRect, _ scale: CGFloat, _ context: CGContext) {
        let ear = CGPath.through([CGPoint(x: page.maxX - dogEar, y: page.minY), CGPoint(x: page.maxX, y: page.minY + dogEar),
                                  CGPoint(x: page.maxX - dogEar, y: page.minY + dogEar)], closed: true)
        context.saveGState()
        context.setShadow(offset: CGSize(width: -1 * scale, height: -1 * scale), blur: 2.5 * scale, color: rgb(20, 14, 4, 0.35))
        context.fill(ear, rgb(228, 223, 212))
        context.restoreGState()
        context.stroke(ear, rgb(40, 28, 8, 0.26), width: 0.6)
    }

    /// El icono que le pone el Finder; el de un archivo que ya no está es una hoja en blanco.
    private static func drawIcon(_ garment: Garment, _ area: CGRect, _ context: CGContext) {
        let icon = NSWorkspace.shared.icon(forFile: garment.file?.path ?? "")
        var needed = area
        guard let image = icon.cgImage(forProposedRect: &needed, context: NSGraphicsContext.current, hints: [.interpolation: NSImageInterpolation.high.rawValue]) else { return }
        context.drawUpright(image, in: area)
    }

    /// El nombre y si lo que cuelga es un acceso, una copia o el original.
    private static func drawLabel(_ garment: Garment, _ area: CGRect, arriving: Bool, selected: Bool, _ scale: CGFloat, _ context: CGContext) {
        context.saveGState()
        context.setShadow(offset: CGSize(width: 0, height: -1.5 * scale), blur: 4 * scale, color: rgb(20, 14, 4, 0.3))
        context.fill(.rounded(area, 4), rgb(232, 209, 168))
        context.restoreGState()
        context.stroke(.rounded(area.insetBy(dx: 2.2, dy: 2.2), 2.6), rgb(150, 112, 62, 0.75), width: 0.7, dash: [2.4, 2.2])
        if selected { context.stroke(.rounded(area, 4), Theme.accent, width: 1.6) }

        let name = Lettering(garment.title, .systemFont(ofSize: 9.6, weight: .semibold), ink, fitting: CGSize(width: area.width - 12, height: 13), middle: true)
        guard !arriving else { return name.draw(at: CGPoint(x: area.midX - name.size.width / 2, y: area.midY - name.size.height / 2)) }
        name.draw(at: CGPoint(x: area.midX - name.size.width / 2, y: area.minY + 3))
        let faint = rgb(112, 86, 50)
        let original = garment.origin != nil
        Lettering(original ? "Original" : garment.kept ? t("Copia", "Còpia", "Copy") : t("Acceso directo", "Accés directe", "Shortcut"),
                  .systemFont(ofSize: 7.8, weight: original ? .bold : .regular), original ? rgb(158, 52, 34) : faint)
            .draw(at: CGPoint(x: area.minX + 6, y: area.maxY - 13))
        let time = Lettering(garment.hungAt.formatted(date: .omitted, time: .shortened), .systemFont(ofSize: 7.8), faint)
        time.draw(at: CGPoint(x: area.maxX - 6 - time.size.width, y: area.maxY - 13))
    }

    private static func drawCount(_ count: Int, at center: CGPoint, _ context: CGContext) {
        let number = Lettering("\(count)", .systemFont(ofSize: 11, weight: .bold), rgb(255, 255, 255))
        let width = max(20, number.size.width + 11)
        let circle = CGPath.rounded(CGRect(x: center.x - width / 2, y: center.y - 10, width: width, height: 20), 10)
        context.fill(circle, rgb(206, 66, 48))
        context.stroke(circle, rgb(255, 255, 255, 0.9), width: 1.4)
        number.draw(at: CGPoint(x: center.x - number.size.width / 2, y: center.y - number.size.height / 2))
    }
}
