import AppKit
import UniformTypeIdentifiers

/// Icono e imágenes de la documentación, dibujados con el mismo código que la app.
public enum DocumentationArt {
    /// Carpeta .iconset para `iconutil`.
    public static func writeIconSet(to folder: URL) throws {
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        for points in [16, 32, 128, 256, 512] {
            for factor in [1, 2] {
                let name = "icon_\(points)x\(points)\(factor == 2 ? "@2x" : "").png"
                try write(GarmentArt.appIcon(side: CGFloat(points * factor)), to: folder.appendingPathComponent(name))
            }
        }
    }

    public static func writePictures(to folder: URL) throws {
        Language.chosen = .spanish   // los de la web, sea cual sea el idioma del Mac
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        let garments = sample()

        let scene = LineScene()
        scene.width = 1440
        scene.show(garments)
        scene.selected = garments[1]
        for _ in 0..<60 { scene.advance(0.012) }
        // Se busca la cruz de la cuarta prenda recorriendo la escena, como haría el ratón.
        search: for x in stride(from: CGFloat(0), to: 1440, by: 4) {
            for y in stride(from: CGFloat(40), to: 90, by: 4) {
                if let hit = scene.garment(at: CGPoint(x: x, y: y)), hit.garment == garments[3], hit.part == .cross {
                    scene.pointerMoved(to: CGPoint(x: x, y: y))
                    break search
                }
            }
        }
        scene.markCopied(garments[4])
        for _ in 0..<20 { scene.advance(0.012) }
        try write(picture(width: 1440, height: LineScene.height) { scene.render(in: $0) }, to: folder.appendingPathComponent("cuerda.png"))

        let empty = LineScene()
        empty.width = 1440
        try write(picture(width: 1440, height: LineScene.height) { empty.render(in: $0) }, to: folder.appendingPathComponent("vacia.png"))

        let full = LineScene()
        full.width = 1440
        full.theme = Theme(dark: true)
        full.showsNumbers = true
        full.show(garments + sample().filter { !$0.pinned })
        full.advance(0.012)
        try write(picture(width: 1440, height: LineScene.height) { full.render(in: $0) }, to: folder.appendingPathComponent("llena.png"))

        // Las pinzas de la web, a tres veces su tamaño.
        for (name, pin) in [("pinza", PinArt(red: false, scale: 2)), ("pinza-roja", PinArt(red: true, scale: 2))] {
            try write(pin.front.image, to: folder.appendingPathComponent(name + "-delante.png"))
            try write(pin.back.image, to: folder.appendingPathComponent(name + "-detras.png"))
        }
        try writeDrop(to: folder.appendingPathComponent("soltar.png"))
        try writeEdges(to: folder.appendingPathComponent("bordes.png"))

        let falling = FallingArt(garments[3], hanging: CGAffineTransform(skew: 4 * .pi / 180), scale: 2)
        let moments: [CGFloat] = [0, 0.09, 0.17, 0.30, 0.42, 0.55, 0.68, 0.80]
        try write(picture(width: 250 * CGFloat(moments.count), height: 740) { context in
            for (index, moment) in moments.enumerated() {
                context.saveGState()
                context.translateBy(x: 250 * CGFloat(index) + 130, y: 56)
                falling.render(at: moment, in: context)
                context.restoreGState()
                let caption = Lettering(Double(moment).formatted(.number.precision(.fractionLength(2))) + " s", .systemFont(ofSize: 13), rgb(80, 80, 84))
                caption.draw(at: CGPoint(x: 250 * CGFloat(index) + 110, y: 6))
            }
        }, to: folder.appendingPathComponent("caida.png"))
    }

    /// El trackpad con lo que hace cada borde, y el aviso que sale al recorrerlo.
    private static func writeEdges(to file: URL) throws {
        let pad = CGRect(x: 60, y: 40, width: 488, height: 296), strip: CGFloat = 26
        try write(picture(width: 960, height: 376) { context in
            context.fill(CGPath.rounded(CGRect(x: 0, y: 0, width: 960, height: 376), 18), rgb(223, 232, 238))
            context.saveGState()
            context.addPath(CGPath.rounded(pad, 22))
            context.clip()
            context.fill(CGPath(rect: pad, transform: nil), rgb(250, 247, 240))
            for edge in [CGRect(x: pad.minX, y: pad.minY, width: strip, height: pad.height), CGRect(x: pad.maxX - strip, y: pad.minY, width: strip, height: pad.height),
                         CGRect(x: pad.minX, y: pad.minY, width: pad.width, height: strip), CGRect(x: pad.minX, y: pad.maxY - strip, width: pad.width, height: strip)] {
                context.fill(CGPath(rect: edge, transform: nil), rgb(62, 104, 164, 0.3))
            }
            context.restoreGState()
            context.stroke(CGPath.rounded(pad, 22), rgb(120, 112, 98), width: 1.5)

            func arrow(_ from: CGPoint, _ to: CGPoint) {
                context.stroke(CGPath.through([from, to], closed: false), Theme.accent, width: 3)
                for (tip, other) in [(from, to), (to, from)] {
                    let angle = atan2(other.y - tip.y, other.x - tip.x)
                    let sides = [angle - 0.6, angle + 0.6].map { CGPoint(x: tip.x + 9 * cos($0), y: tip.y + 9 * sin($0)) }
                    context.stroke(CGPath.through([sides[0], tip, sides[1]], closed: false), Theme.accent, width: 3)
                }
            }
            let half = strip / 2
            arrow(CGPoint(x: pad.minX + half, y: pad.minY + 50), CGPoint(x: pad.minX + half, y: pad.maxY - 50))
            arrow(CGPoint(x: pad.maxX - half, y: pad.minY + 50), CGPoint(x: pad.maxX - half, y: pad.maxY - 50))
            arrow(CGPoint(x: pad.minX + 70, y: pad.minY + half), CGPoint(x: pad.maxX - 70, y: pad.minY + half))
            arrow(CGPoint(x: pad.minX + 70, y: pad.maxY - half), CGPoint(x: pad.maxX - 70, y: pad.maxY - half))

            func label(_ control: EdgeControl, _ place: (CGSize) -> CGPoint) {
                let text = Lettering(control.title, .systemFont(ofSize: 15, weight: .semibold), rgb(47, 42, 35))
                text.draw(at: place(text.size))
            }
            let settings = EdgeSettings()
            label(settings.left) { CGPoint(x: pad.minX + strip + 14, y: pad.midY - $0.height / 2) }
            label(settings.right) { CGPoint(x: pad.maxX - strip - 14 - $0.width, y: pad.midY - $0.height / 2) }
            label(settings.top) { CGPoint(x: pad.midX - $0.width / 2, y: pad.minY + strip + 12) }
            label(settings.bottom) { CGPoint(x: pad.midX - $0.width / 2, y: pad.maxY - strip - 12 - $0.height) }

            let pin = PinArt(red: false, scale: 2)
            let notices = [LevelNotice(symbol: "speaker.wave.3.fill", text: "72 %", level: 0.72), LevelNotice(symbol: "sun.max.fill", text: "55 %", level: 0.55),
                           LevelNotice(symbol: "keyboard", text: "30 %", level: 0.3)]
            for (index, notice) in notices.enumerated() {
                context.saveGState()
                context.translateBy(x: 608, y: 64 + CGFloat(index) * 88)
                LevelArt(notice: notice, theme: Theme(), pin: pin).render(in: context)
                context.restoreGState()
            }
        }, to: file)
    }

    /// Un PDF en el aire, a punto de tenderse.
    private static func writeDrop(to file: URL) throws {
        let report = FileManager.default.temporaryDirectory.appendingPathComponent("Presupuesto.pdf")
        try Data().write(to: report)   // basta con que exista para que macOS dé su icono
        defer { try? FileManager.default.removeItem(at: report) }
        let garments = sample()
        let photo = shot(600, 400, rgb(250, 190, 90), rgb(40, 120, 170), "Playa")
        photo.title = "playa.jpg"
        photo.cameAsFile = true
        let scene = LineScene()
        scene.width = 1440
        scene.show([garments[1], garments[2], garments[7], photo, garments[4]])
        scene.awaitingDrop = true
        for _ in 0..<40 { scene.advance(0.012) }
        let guest = Garment(.file, title: report.lastPathComponent)
        guest.file = report
        scene.invite(guest, count: 1, at: 420)
        for step in 0..<40 {
            scene.carry(to: 420 + CGFloat(step) * 5)
            scene.advance(0.012)
        }
        for _ in 0..<25 { scene.advance(0.012) }
        try write(picture(width: 1440, height: LineScene.height) { scene.render(in: $0) }, to: file)
    }

    /// Una página de mentira, con sus renglones.
    private static func document(_ title: String) -> Garment {
        let garment = Garment(.file, title: title)
        garment.preview = Sprite(CGRect(x: 0, y: 0, width: 420, height: 594), scale: 1) { context in
            context.fill(CGPath(rect: CGRect(x: 0, y: 0, width: 420, height: 594), transform: nil), rgb(255, 255, 255))
            context.fill(CGPath(rect: CGRect(x: 44, y: 150, width: 210, height: 26), transform: nil), rgb(58, 88, 134))
            for row in 0..<13 {
                context.fill(CGPath(rect: CGRect(x: 44, y: 204 + CGFloat(row) * 25, width: row % 4 == 3 ? 200 : 332, height: 9), transform: nil), rgb(170, 172, 178))
            }
        }.image
        return garment
    }

    private static func picture(width: CGFloat, height: CGFloat, draw: (CGContext) -> Void) -> CGImage {
        let area = CGRect(x: 0, y: 0, width: width, height: height)
        return Sprite(area, scale: 1.5) { context in
            context.fill(CGPath(rect: area, transform: nil), rgb(214, 224, 232))
            draw(context)
        }.image
    }

    private static func write(_ image: CGImage, to file: URL) throws {
        guard let data = Pictures.encode(image) else { throw CocoaError(.fileWriteUnknown) }
        try data.write(to: file)
    }

    private static func sample() -> [Garment] {
        let wifi = Garment(.note, text: "Wifi de la oficina\nRed: Planta 2\nPedir la clave en recepción")
        wifi.pinned = true
        return [
            wifi,
            shot(763, 257, rgb(70, 130, 180), rgb(147, 112, 219), "Factura"),
            Garment(.link, title: "example.com", text: "https://example.com/recetas/pan-de-pueblo"),
            shot(683, 335, rgb(240, 128, 80), rgb(250, 205, 70), "Captura"),
            Garment(.note, text: "Un párrafo largo sin título, como casi todo lo que se copia de una página web o de un correo electrónico cualquiera."),
            shot(400, 620, rgb(46, 139, 87), rgb(152, 251, 152), "Móvil"),
            Garment(.note, text: "for prenda in cuerda {\n    prenda.tender()\n    guardar(prenda)\n}"),
            document("Contrato.pdf")
        ]
    }

    private static func shot(_ width: CGFloat, _ height: CGFloat, _ from: CGColor, _ to: CGColor, _ title: String) -> Garment {
        let garment = Garment(.picture, title: title)
        garment.picture = Sprite(CGRect(x: 0, y: 0, width: width, height: height), scale: 1) { context in
            context.gradient(from: from, at: .zero, to: to, at: CGPoint(x: width, y: height))
            context.fill(CGPath(rect: CGRect(x: width * 0.08, y: height * 0.2, width: width * 0.5, height: height * 0.14), transform: nil), rgb(255, 255, 255, 0.82))
            for row in 0..<4 {
                let bar = CGRect(x: width * 0.08, y: height * (0.42 + CGFloat(row) * 0.12), width: width * (0.8 - CGFloat(row) * 0.13), height: height * 0.05)
                context.fill(CGPath(rect: bar, transform: nil), rgb(255, 255, 255, 0.47))
            }
            Lettering(title, .systemFont(ofSize: height * 0.09), rgb(20, 20, 20), fitting: CGSize(width: width, height: height * 0.2)).draw(at: CGPoint(x: width * 0.1, y: height * 0.21))
        }.image
        return garment
    }
}
