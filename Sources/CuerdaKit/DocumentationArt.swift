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
                if let hit = scene.garment(at: CGPoint(x: x, y: y)), hit.garment == garments[3], hit.onCross {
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
            Garment(.note, text: "for prenda in cuerda {\n    prenda.tender()\n    guardar(prenda)\n}")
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
            Lettering(title, .systemFont(ofSize: height * 0.09), rgb(20, 20, 20)).draw(at: CGPoint(x: width * 0.1, y: height * 0.21))
        }.image
        return garment
    }
}
