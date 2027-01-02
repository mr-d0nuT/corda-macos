import AppKit
import XCTest
@testable import CordaKit

/// La cuerda más larga que la pantalla: desplazarla, sus extremos y lo que ocupa.
final class LongLineTests: XCTestCase {
    private let garments = (0..<40).map { Garment(.note, title: "g\($0)", text: "g\($0)") }

    private func scene(_ count: Int = 40, width: CGFloat = 1200) -> LineScene {
        let scene = LineScene()
        scene.width = width
        scene.show(Array(garments.prefix(count)))
        scene.visible = true
        wait(scene)
        return scene
    }

    private func wait(_ scene: LineScene, _ seconds: CGFloat = 1.5) {
        for _ in 0..<Int(seconds / 0.012) { scene.advance(0.012) }
    }

    /// Las que se ven, de izquierda a derecha, y dónde empieza cada una.
    private func seen(_ scene: LineScene) -> [(garment: Garment, x: CGFloat)] {
        var found: [(Garment, CGFloat)] = []
        for x in stride(from: CGFloat(0), to: scene.width, by: 2) {
            if let hit = scene.garment(at: CGPoint(x: x, y: 90)), found.last?.0 != hit.garment { found.append((hit.garment, x)) }
        }
        return found
    }

    func testNoSeApretujanYSePuedeLlegarATodas() {
        let scene = scene()
        XCTAssertTrue(scene.isLong)
        let start = seen(scene)
        XCTAssertEqual(start.first?.garment, garments[0])
        XCTAssertGreaterThan(start[2].x - start[1].x, GarmentArt.cloth(garments[1]).width, "una al lado de otra, sin solaparse")
        var reached = Set(start.map(\.garment.title))
        for _ in 0..<60 {
            scene.pan(by: -150)
            scene.panEnded()
            wait(scene, 0.3)
            reached.formUnion(seen(scene).map(\.garment.title))
        }
        XCTAssertEqual(reached.count, 40)
        XCTAssertEqual(seen(scene).last?.garment, garments[39])
        XCTAssertEqual(scene.outOfSight.right, 0)
        XCTAssertGreaterThan(scene.outOfSight.left, 30)
    }

    func testVaConLosDedos() {
        let scene = scene()
        scene.pan(by: -400)
        let before = scene.offset
        XCTAssertEqual(before, 400, accuracy: 0.01)
        scene.pan(by: 130)
        XCTAssertEqual(scene.offset, before - 130, accuracy: 0.01, "a la derecha, la cuerda va a la derecha")
        scene.panEnded()
        wait(scene)
        XCTAssertEqual(scene.offset, before - 130, accuracy: 0.01, "se queda donde se deja")
        scene.coast(by: -50)
        XCTAssertEqual(scene.offset, before - 80, accuracy: 0.01)
    }

    func testLosExtremosCedenYVuelven() {
        let scene = scene()
        for _ in 0..<20 { scene.pan(by: 60) }
        XCTAssertLessThan(scene.offset, -40, "cede")
        XCTAssertGreaterThan(scene.offset, -400, "pero cada vez menos")
        wait(scene, 0.5)
        XCTAssertLessThan(scene.offset, -40, "mientras siguen los dedos no vuelve")
        scene.panEnded()
        wait(scene)
        XCTAssertEqual(scene.offset, 0, accuracy: 0.5)
        for _ in 0..<400 { scene.coast(by: -90) }
        let end = scene.offset
        wait(scene)
        XCTAssertEqual(seen(scene).last?.garment, garments[39], "la inercia no se la lleva más allá")
        XCTAssertLessThan(abs(end - scene.offset), 91)
    }

    func testSiCabenTodasNoSeDesplaza() {
        let scene = scene(3)
        XCTAssertFalse(scene.isLong)
        let start = seen(scene).map(\.x)
        scene.pan(by: -200)
        scene.panEnded()
        wait(scene)
        for (now, before) in zip(seen(scene).map(\.x), start) { XCTAssertEqual(now, before, accuracy: 4) }
    }

    func testTraerAlaVistaYVolver() {
        let scene = scene()
        scene.reveal(garments[30])
        wait(scene)
        XCTAssertTrue(seen(scene).contains { $0.garment == garments[30] })
        let place = scene.offset
        scene.reveal(garments[30])
        wait(scene)
        XCTAssertEqual(scene.offset, place, accuracy: 0.5, "si ya se ve no se mueve")
        scene.rewind()
        wait(scene)
        XCTAssertEqual(seen(scene).first?.garment, garments[0])
    }

    func testAlDescolgarLasUltimasNoQuedaVacia() {
        let scene = scene()
        scene.reveal(garments[39])
        wait(scene)
        scene.show(Array(garments.prefix(12)))
        wait(scene, 2.5)
        XCTAssertEqual(seen(scene).last?.garment, garments[11])
        scene.show(Array(garments.prefix(2)))
        wait(scene, 2.5)
        XCTAssertEqual(seen(scene).map(\.garment), Array(garments.prefix(2)))
        XCTAssertEqual(scene.offset, 0, accuracy: 0.5)
    }

    func testLlevarUnaPrendaAlBordeDesplazaLaCuerda() throws {
        let scene = scene()
        let from = seen(scene)[1]
        scene.pickUp(from.garment, at: from.x + 20)
        scene.carry(to: 1190)
        wait(scene, 2)
        XCTAssertGreaterThan(scene.offset, 1000)
        XCTAssertEqual(scene.garment(at: CGPoint(x: 1180, y: 90))?.garment, from.garment, "sigue con el ratón")
        let end = try XCTUnwrap(scene.putDown())
        let next = try XCTUnwrap(end.before.flatMap(garments.firstIndex(of:)))
        XCTAssertGreaterThan(next, 8, "queda mucho más allá de lo que cabía en la pantalla")
    }

    func testLaQueNoSeVeNoCae() {
        let scene = scene()
        XCTAssertNil(scene.letGo(garments[39]), "caería en la pantalla de al lado")
        XCTAssertFalse(scene.hasGaps)
        XCTAssertNotNil(scene.letGo(garments[1]))
    }

    /// Dibujarla llena cuesta casi lo mismo que con las que caben: las demás no se pintan.
    func testDibujarLaCuerdaLlenaNoCuestaMas() {
        func cost(_ scene: LineScene, _ image: CGContext) -> TimeInterval {
            let start = Date()
            for _ in 0..<20 { scene.advance(0.012); scene.render(in: image) }
            return Date().timeIntervalSince(start)
        }
        let scenes = [scene(40), scene(7)]
        let images = scenes.map { _ in
            CGContext(data: nil, width: 2400, height: 400, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
                      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
        }
        for (scene, image) in zip(scenes, images) { scene.render(in: image) }
        // Por turnos y quedándose con lo mejor: si la máquina va cargada, les toca a las dos.
        var best = [TimeInterval.infinity, .infinity]
        for _ in 0..<5 { for index in 0..<2 { best[index] = min(best[index], cost(scenes[index], images[index])) } }
        XCTAssertLessThan(best[0], best[1] * 2.5)
    }

    // MARK: Memoria

    func testLasImagenesAntiguasSeAligeranYSeRecuperan() throws {
        let folder = FileManager.default.temporaryDirectory.appendingPathComponent("CordaTests-" + UUID().uuidString, isDirectory: true)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: folder) }
        let line = Clothesline(), count = Clothesline.wholePictures + 2
        for number in 0..<count {
            let garment = Garment(.picture, title: "\(number)")
            let context = CGContext(data: nil, width: 1600, height: 1000, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue)!
            context.setFillColor(CGColor(gray: CGFloat(number) / 20, alpha: 1))
            context.fill(CGRect(x: 0, y: 0, width: 1600, height: 1000))
            garment.picture = context.makeImage()
            garment.fingerprint = Pictures.fingerprint(try XCTUnwrap(garment.picture))
            garment.file = folder.appendingPathComponent("\(number).png")
            // La primera se queda sin archivo: esa no se puede aligerar, porque no habría de dónde recuperarla.
            if number > 0 { try XCTUnwrap(Pictures.encode(try XCTUnwrap(garment.picture))).write(to: try XCTUnwrap(garment.file)) }
            line.hang(garment)
        }
        let all = line.inOrder()   // la más nueva, la primera
        XCTAssertTrue(all.prefix(Clothesline.wholePictures).allSatisfy(\.isWhole))
        XCTAssertTrue(all[count - 1].isWhole, "sin archivo se conserva entera")
        let old = all[count - 2]
        XCTAssertFalse(old.isWhole)
        XCTAssertEqual(old.look?.width, 640)
        XCTAssertEqual(old.picture?.width, 1600, "al copiarla o guardarla vuelve entera")
        XCTAssertEqual(Pictures.fingerprint(try XCTUnwrap(old.picture)), old.fingerprint)
        XCTAssertEqual(GarmentArt.cloth(old).width, GarmentArt.cloth(all[0]).width, accuracy: 0.5, "y no cambia de tamaño")
        try FileManager.default.removeItem(at: try XCTUnwrap(old.file))
        XCTAssertNil(old.picture)
        XCTAssertNotNil(old.look, "aunque falte el archivo, sigue colgada")
    }
}
