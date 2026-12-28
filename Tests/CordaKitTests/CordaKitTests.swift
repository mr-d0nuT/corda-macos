import AppKit
import XCTest
@testable import CordaKit

final class CordaKitTests: XCTestCase {
    private var folder: URL!
    private var line: Clothesline!
    private var settings = Settings()
    private var intake: Intake!

    override func setUpWithError() throws {
        folder = FileManager.default.temporaryDirectory.appendingPathComponent("CordaTests-" + UUID().uuidString, isDirectory: true)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        settings = Settings()
        line = Clothesline()
        intake = Intake(line: line, folder: folder.appendingPathComponent("copias"),
                        vault: FileVault(folder: folder.appendingPathComponent("archivos"))) { [unowned self] in self.settings }
        intake.onArrival = { [unowned self] in self.line.hang($0, at: $1 ?? .first) }
    }

    override func tearDownWithError() throws {
        try FileManager.default.removeItem(at: folder)
    }

    // MARK: Capturas

    func testUnaCapturaCopiadaYGuardadaCuelgaUnaSolaPrenda() throws {
        let png = try XCTUnwrap(Pictures.encode(snip()))
        let tiff = try XCTUnwrap(Pictures.encode(snip(), as: .tiff))
        let file = folder.appendingPathComponent("Captura.png")
        try png.write(to: file)
        intake.picture(png)
        intake.picture(tiff)
        intake.picture(png, file: file)
        XCTAssertEqual(line.inOrder().count, 1)
        XCTAssertEqual(line.newest?.file, file)
        XCTAssertEqual(line.newest?.fileIsOwn, false)
    }

    func testDosCapturasQueDifierenEnUnPixelSonDosPrendas() throws {
        for variant in 0..<3 { intake.picture(try XCTUnwrap(Pictures.encode(snip(variant)))) }
        XCTAssertEqual(line.inOrder().count, 3)
    }

    func testUnaCapturaDescolgadaSePuedeVolverAColgar() {
        var filter = EchoFilter()
        let start = Date()
        XCTAssertFalse(filter.isEcho("a", hanging: false, newest: false, now: start))
        XCTAssertTrue(filter.isEcho("a", hanging: true, newest: false, now: start + 6))      // el archivo, tras la miniatura
        XCTAssertTrue(filter.isEcho("a", hanging: false, newest: false, now: start + 7))     // recién descolgada
        XCTAssertFalse(filter.isEcho("a", hanging: false, newest: false, now: start + 11))   // copiada otra vez a propósito
    }

    func testSoloSeCuelganLasCapturasDeLaCarpeta() throws {
        let inbox = ScreenshotInbox(folder: folder)
        var received: [String] = []
        let arrived = expectation(description: "captura")
        inbox.onScreenshot = { file, _ in
            received.append(file.lastPathComponent)
            arrived.fulfill()
        }
        inbox.start()
        defer { inbox.stop() }
        let png = try XCTUnwrap(Pictures.encode(snip()))
        try png.write(to: folder.appendingPathComponent("foto cualquiera.png"))
        // Como macOS: se escribe oculta, con su marca, y luego se le cambia el nombre.
        let hidden = folder.appendingPathComponent(".Captura.png")
        try png.write(to: hidden)
        let mark: [UInt8] = Array("bplist00".utf8)
        XCTAssertEqual(setxattr(hidden.path, "com.apple.metadata:kMDItemIsScreenCapture", mark, mark.count, 0, 0), 0)
        try FileManager.default.moveItem(at: hidden, to: folder.appendingPathComponent("Captura.png"))
        wait(for: [arrived], timeout: 5)
        XCTAssertEqual(received, ["Captura.png"])
    }

    // MARK: Portapapeles

    func testPortapapeles() throws {
        let board = NSPasteboard(name: .init("corda.pruebas." + UUID().uuidString))
        defer { board.releaseGlobally() }
        let inbox = ClipboardInbox(board: board)
        inbox.onPicture = { [unowned self] in intake.picture($0) }
        inbox.onText = { [unowned self] in intake.text($0) }
        func settle() { inbox.check(); inbox.check() }

        board.clearContents()
        board.setString("hola", forType: .string)
        settle()
        XCTAssertEqual(line.newest?.text, "hola")

        board.clearContents()
        board.setData(try XCTUnwrap(Pictures.encode(snip(), as: .tiff)), forType: .tiff)
        settle()
        let picture = try XCTUnwrap(line.newest)
        XCTAssertEqual(picture.kind, .picture)
        XCTAssertEqual(line.inOrder().count, 2)

        // Lo que se copia desde la cuerda no vuelve a colgarse.
        XCTAssertTrue(inbox.write(line.inOrder()[1]))
        settle()
        XCTAssertEqual(board.string(forType: .string), "hola")
        XCTAssertTrue(inbox.write(picture))
        settle()
        XCTAssertNotNil(board.data(forType: .png))
        XCTAssertNotNil(board.string(forType: .fileURL))
        XCTAssertEqual(line.inOrder().count, 2)

        // Una contraseña marcada como privada, tampoco.
        board.clearContents()
        board.setString("secreto", forType: .string)
        board.setString("", forType: .init("org.nspasteboard.ConcealedType"))
        settle()
        XCTAssertEqual(line.inOrder().count, 2)
    }

    func testTextosYEnlaces() {
        intake.text("hola")
        intake.text(" hola\n")
        intake.text("https://example.com/ruta")
        intake.text("mira https://example.com")
        XCTAssertEqual(line.inOrder().map(\.kind), [.note, .link, .note])
        settings.hangNotes = false
        intake.text("esto no")
        XCTAssertEqual(line.inOrder().count, 3)
    }

    // MARK: La cuerda

    func testDeshacerDevuelveCadaPrendaASuSitio() {
        let all = fill(5)
        let before = titles
        line.takeDown([all[1]])
        line.takeDown([all[0], all[2], all[4]])
        line.undo()
        line.undo()
        XCTAssertEqual(titles, before)
        line.togglePin(all[3])
        XCTAssertEqual(line.inOrder().first, all[3])
        line.undo()
        XCTAssertEqual(titles, before)
        XCTAssertFalse(line.undo())
    }

    func testMoverUnaPrendaYDeshacerlo() {
        let all = fill(4)   // a la vista: g3 g2 g1 g0
        line.togglePin(all[1])
        XCTAssertEqual(titles, ["g1", "g3", "g2", "g0"])
        XCTAssertTrue(line.move(all[3], before: all[0]))
        XCTAssertEqual(titles, ["g1", "g2", "g3", "g0"])
        XCTAssertTrue(line.move(all[2], before: nil))
        XCTAssertEqual(titles, ["g1", "g3", "g0", "g2"])
        XCTAssertFalse(line.move(all[2], before: nil), "ya estaba ahí")
        XCTAssertEqual(line.newest, all[3], "la más nueva no depende del sitio")
        line.undo()
        line.undo()
        XCTAssertEqual(titles, ["g1", "g3", "g2", "g0"])
    }

    func testNadaSeCaeSoloYVaciarRespetaLoFijado() {
        let all = fill(250)
        XCTAssertEqual(line.inOrder().count, 250)
        line.togglePin(all[3])
        line.takeDown(line.loose)
        XCTAssertEqual(line.inOrder(), [all[3]])
    }

    // MARK: Archivos

    func testArchivosCopiadosYSoltados() throws {
        let report = folder.appendingPathComponent("informe.txt")
        try Data("hola".utf8).write(to: report)
        let photo = folder.appendingPathComponent("foto.png")
        try XCTUnwrap(Pictures.encode(snip())).write(to: photo)

        let board = NSPasteboard(name: .init("corda.pruebas." + UUID().uuidString))
        defer { board.releaseGlobally() }
        let inbox = ClipboardInbox(board: board)
        inbox.onFiles = { [unowned self] in intake.files($0) }
        inbox.onText = { XCTFail("el nombre del archivo no es una nota: \($0)") }
        board.clearContents()
        XCTAssertTrue(board.writeObjects([report as NSURL, photo as NSURL]))
        inbox.check()
        inbox.check()
        XCTAssertEqual(line.inOrder().map(\.kind), [.file, .picture])
        XCTAssertEqual(titles, ["informe.txt", "foto.png"])

        drop([report, photo], as: .shortcut)
        XCTAssertEqual(line.inOrder().count, 2, "ya colgaban")

        // Copiarlo desde la cuerda da el archivo, y no vuelve a colgarse.
        XCTAssertTrue(inbox.write(line.inOrder()[0]))
        XCTAssertEqual(ClipboardInbox.files(in: board).map(\.lastPathComponent), ["informe.txt"])
        inbox.check()
        inbox.check()
        XCTAssertEqual(line.inOrder().count, 2)

        // Descolgarlo no lo borra. Desactivados en el menú, solo cuelgan los que se sueltan a mano.
        line.takeDown(line.inOrder())
        XCTAssertTrue(FileManager.default.fileExists(atPath: report.path))
        settings.hangFiles = false
        intake.files([report])
        XCTAssertEqual(line.inOrder().count, 0)
        drop([report], as: .shortcut)
        XCTAssertEqual(titles, ["informe.txt"])
    }

    func testMoverElOriginalYDevolverlo() throws {
        let report = folder.appendingPathComponent("informe.txt")
        try Data("hola".utf8).write(to: report)
        drop([report], as: .shortcut)
        drop([report], as: .move)
        XCTAssertEqual(line.inOrder().count, 1, "el acceso directo pasa a ser el original")
        let garment = try XCTUnwrap(line.newest)
        let moved = try XCTUnwrap(garment.file)
        XCTAssertFalse(FileManager.default.fileExists(atPath: report.path))
        XCTAssertEqual(try String(contentsOf: moved, encoding: .utf8), "hola")
        XCTAssertEqual(garment.origin, report)

        // Ni caerse, ni descolgarlo, ni reiniciar lo pierden.
        let storage = Storage(folder: folder.appendingPathComponent("datos"))
        storage.saveHung(line.inOrder())
        let restored = storage.loadHung()
        XCTAssertEqual(restored.map(\.origin), [report])
        XCTAssertEqual(restored.map(\.kept), [true])
        line.takeDown([garment])
        XCTAssertTrue(FileManager.default.fileExists(atPath: moved.path))

        // Si entre tanto hay otro con su nombre, no lo pisa.
        try Data("otro".utf8).write(to: report)
        let back = try FileVault(folder: folder.appendingPathComponent("archivos")).giveBack(moved, to: report)
        XCTAssertEqual(back.lastPathComponent, "informe 2.txt")
        XCTAssertEqual(try String(contentsOf: report, encoding: .utf8), "otro")
        XCTAssertEqual(try String(contentsOf: back, encoding: .utf8), "hola")
    }

    func testCopiarUnArchivoALaCordaDejaElOriginal() throws {
        let report = folder.appendingPathComponent("informe.txt")
        try Data("hola".utf8).write(to: report)
        drop([report], as: .copy)
        drop([report], as: .copy)
        XCTAssertEqual(titles, ["informe 2.txt", "informe.txt"])
        XCTAssertTrue(FileManager.default.fileExists(atPath: report.path))
        XCTAssertNil(line.newest?.origin)
        let missing = folder.appendingPathComponent("no existe.txt")
        XCTAssertEqual(drop([missing], as: .move), [missing])
        XCTAssertEqual(line.inOrder().count, 2)
    }

    func testCopiarMuchosArchivosNoVaciaLaCorda() throws {
        fill(3)
        let files = try (0..<30).map { number -> URL in
            let file = folder.appendingPathComponent("a\(number).txt")
            try Data().write(to: file)
            return file
        }
        intake.files(files)
        XCTAssertEqual(line.inOrder().count, 3 + Intake.filesAtOnce)
        XCTAssertEqual(titles.first, "a0.txt")
    }

    func testLosAjustesDeUnaVersionAnteriorSeConservan() throws {
        let old = Data(#"{"hangPictures":true,"hangNotes":false,"hangLinks":true,"askedAboutLogin":true}"#.utf8)
        let settings = try JSONDecoder().decode(Settings.self, from: old)
        XCTAssertFalse(settings.hangNotes)
        XCTAssertTrue(settings.askedAboutLogin)
        XCTAssertTrue(settings.hangFiles)
    }

    func testLoFijadoYLosAjustesSobrevivenAUnReinicio() throws {
        let storage = Storage(folder: folder.appendingPathComponent("datos"))
        storage.save(Settings(hangLinks: false))
        let png = try XCTUnwrap(Pictures.encode(snip()))
        let kept = storage.copies.appendingPathComponent("captura_vieja.png")
        let forgotten = storage.copies.appendingPathComponent("captura_olvidada.png")
        for file in [kept, forgotten] {
            try png.write(to: file)
            try FileManager.default.setAttributes([.modificationDate: Date(timeIntervalSinceNow: -9 * 24 * 3600)], ofItemAtPath: file.path)
        }
        let picture = Garment(.picture), lost = Garment(.picture)
        picture.file = kept
        picture.fileIsOwn = true
        lost.file = folder.appendingPathComponent("no existe.png")
        let note = Garment(.note, title: "ñandú", text: "ñandú")
        note.pinned = true
        storage.saveHung([note, picture, lost])

        let again = Storage(folder: folder.appendingPathComponent("datos"))
        XCTAssertFalse(again.loadSettings().hangLinks)
        let pinned = again.loadHung()
        XCTAssertEqual(pinned.map(\.pinned), [true, false])
        XCTAssertEqual(pinned.map(\.text), ["ñandú", ""])
        XCTAssertEqual(pinned[1].fingerprint, Pictures.fingerprint(snip()))
        again.cleanCopies(keeping: pinned)
        XCTAssertTrue(FileManager.default.fileExists(atPath: kept.path))
        XCTAssertFalse(FileManager.default.fileExists(atPath: forgotten.path))
    }

    func testTodoSigueColgadoAlReiniciar() throws {
        settings.hangFiles = true
        let shot = folder.appendingPathComponent("Captura.png"), photo = folder.appendingPathComponent("foto.png")
        try XCTUnwrap(Pictures.encode(snip(1))).write(to: shot)
        try XCTUnwrap(Pictures.encode(snip(2))).write(to: photo)
        intake.text("una nota")
        intake.text("https://example.com")
        intake.picture(try XCTUnwrap(Pictures.encode(snip(0))))
        intake.picture(try Data(contentsOf: shot), file: shot)
        intake.files([photo])
        let hung = line.inOrder()
        XCTAssertEqual(hung.count, 5)
        hung[1].recognizedText = "leído"
        hung[1].hungAt = Date(timeIntervalSinceNow: 60)
        let storage = Storage(folder: folder.appendingPathComponent("datos"))
        storage.saveHung(hung)

        // Aunque se borren los archivos de sus carpetas.
        try FileManager.default.removeItem(at: shot)
        try FileManager.default.removeItem(at: photo)
        XCTAssertTrue(hung[1].hasFile, "queda la copia de reserva")
        XCTAssertNotNil(hung[1].picture)
        let again = storage.loadHung()
        XCTAssertEqual(again.map(\.title), hung.map(\.title))
        XCTAssertEqual(again.map(\.kind), [.file, .picture, .picture, .link, .note], "la foto que ya no está conserva su sitio")
        XCTAssertEqual(again[1].recognizedText, "leído")
        XCTAssertNil(again[2].recognizedText)
        XCTAssertEqual(again[1].fingerprint, hung[1].fingerprint)
        let line = Clothesline()
        line.restore(again)
        XCTAssertEqual(line.newest, again[1], "la última en llegar sigue siéndolo")
    }

    func testLasCapturasSoloEnLaCuerdaNoSeQuedanEnElEscritorio() throws {
        final class Vault: FileVault {
            var thrown: [URL] = []
            override func trash(_ file: URL) throws -> URL { thrown.append(file); return file }
        }
        let vault = Vault(folder: folder.appendingPathComponent("archivos"))
        settings.screenshotsOnlyHere = true
        let intake = Intake(line: line, folder: folder.appendingPathComponent("copias"), vault: vault) { [unowned self] in self.settings }
        intake.onArrival = { [unowned self] in self.line.hang($0, at: $1 ?? .first) }
        func shoot(_ name: String, _ variant: Int = 0) throws -> (URL, Data) {
            let file = folder.appendingPathComponent(name), png = try XCTUnwrap(Pictures.encode(snip(variant)))
            try png.write(to: file)
            return (file, png)
        }
        let (first, png) = try shoot("Captura 1.png")
        intake.picture(png, file: first)
        let garment = try XCTUnwrap(line.newest)
        XCTAssertFalse(FileManager.default.fileExists(atPath: first.path))
        XCTAssertTrue(garment.onlyHere && garment.hasFile && !garment.isPaper)
        XCTAssertTrue(vault.contains(try XCTUnwrap(garment.file)))

        let (same, _) = try shoot("Captura 2.png")
        intake.picture(png, file: same)
        XCTAssertEqual(line.inOrder().count, 1)
        XCTAssertEqual(vault.thrown, [same], "repetida: ya cuelga")

        // Si además se copia, el archivo que llega después también se muda.
        let (late, other) = try shoot("Captura 3.png", 1)
        intake.picture(other)
        intake.picture(other, file: late)
        XCTAssertEqual(line.inOrder().count, 2)
        XCTAssertFalse(FileManager.default.fileExists(atPath: late.path))
        XCTAssertEqual(line.newest?.onlyHere, true)

        // Un archivo copiado en el Finder no es una captura: no se toca.
        let (photo, _) = try shoot("foto.png", 2)
        intake.files([photo])
        XCTAssertTrue(FileManager.default.fileExists(atPath: photo.path))

        let storage = Storage(folder: folder.appendingPathComponent("datos"))
        storage.saveHung(line.inOrder())
        XCTAssertEqual(storage.loadHung().map(\.onlyHere), [false, true, true])
    }

    func testLaBusquedaIgnoraMayusculasYTildes() {
        let garment = Garment(.note, text: "Camión azul")
        garment.recognizedText = "FACTURA nº 12"
        XCTAssertTrue(garment.matches("camion  factura"))
        XCTAssertFalse(garment.matches("camion rojo"))
    }

    func testLeeElTextoDeUnaCaptura() {
        let picture = Sprite(CGRect(x: 0, y: 0, width: 700, height: 200), scale: 2) { context in
            context.fill(CGPath(rect: CGRect(x: 0, y: 0, width: 700, height: 200), transform: nil), rgb(255, 255, 255))
            Lettering("Factura 2026", .systemFont(ofSize: 60), rgb(0, 0, 0), fitting: CGSize(width: 680, height: 150)).draw(at: CGPoint(x: 40, y: 50))
        }.image
        XCTAssertTrue(TextRecognizer.read(picture).contains("Factura 2026"))
    }

    // MARK: Movimiento

    func testLaPrendaDescolgadaCaeYDesaparece() {
        let hanging = CGAffineTransform(skew: 0.1).concatenating(CGAffineTransform(rotationAngle: 0.03))
        let point = CGPoint(x: 0, y: 50)
        let start = point.applying(FallMotion.cloth(at: 0, hanging: hanging, pinOffset: 60))
        XCTAssertEqual(start.x, point.applying(hanging).x, accuracy: 0.001)
        XCTAssertEqual(start.y, point.applying(hanging).y, accuracy: 0.001)

        var height = -CGFloat.infinity, opacity: CGFloat = 1
        for step in 0...40 {
            let time = FallMotion.duration * CGFloat(step) / 40
            let y = point.applying(FallMotion.cloth(at: time, hanging: hanging, pinOffset: 60)).y
            XCTAssertGreaterThanOrEqual(y, height - 0.5, "sube en \(time)")
            XCTAssertLessThanOrEqual(FallMotion.clothOpacity(at: time), opacity, "reaparece en \(time)")
            height = y
            opacity = FallMotion.clothOpacity(at: time)
        }
        XCTAssertGreaterThan(height, 400)
        XCTAssertLessThan(opacity, 0.001)
    }

    func testElHuecoQuedaAbiertoHastaApartarElRaton() throws {
        let all = Array(fill(4).reversed())
        let scene = LineScene()
        scene.width = 1200
        scene.show(all)
        let spot = try XCTUnwrap(scene.letGo(all[1])).rope
        scene.show([all[0], all[2], all[3]])
        for _ in 0..<100 { scene.advance(0.012) }
        XCTAssertTrue(scene.hasGaps)
        XCTAssertNil(scene.garment(at: CGPoint(x: spot.x, y: spot.y + 60)))
        XCTAssertNil(scene.letGo(all[1]), "no puede caer dos veces")
        // Al deshacer vuelve al mismo sitio.
        scene.show(all)
        XCTAssertFalse(scene.hasGaps)
        XCTAssertEqual(scene.garment(at: CGPoint(x: spot.x, y: spot.y + 60))?.garment, all[1])
        _ = scene.letGo(all[1])
        scene.show([all[0], all[2], all[3]])
        scene.closeGaps()
        for _ in 0..<200 { scene.advance(0.012) }
        XCTAssertNotNil(scene.garment(at: CGPoint(x: 600, y: spot.y + 60)))
    }

    func testAlMoverUnaPrendaLasDemasLeAbrenSitio() throws {
        let all = Array(fill(4).reversed())
        line.togglePin(all[0])
        let scene = LineScene()
        scene.width = 1200
        scene.show(all)
        func x(_ garment: Garment) -> CGFloat {
            for _ in 0..<150 { scene.advance(0.012) }
            return stride(from: CGFloat(0), to: 1200, by: 2).first { scene.garment(at: CGPoint(x: $0, y: 90))?.garment == garment } ?? -1
        }
        let first = x(all[1]), last = x(all[3])
        scene.pickUp(all[1], at: first)
        scene.carry(to: last + 20)
        XCTAssertLessThan(x(all[2]), last - 60, "la vecina ocupa el hueco")
        let end = try XCTUnwrap(scene.putDown())
        XCTAssertEqual(end.garment, all[1])
        XCTAssertNil(end.before)

        // No cruza el nudo: a su izquierda solo cuelga lo fijado.
        scene.pickUp(all[1], at: x(all[1]))
        scene.carry(to: 0)
        XCTAssertEqual(try XCTUnwrap(scene.putDown()).before, all[2])
        XCTAssertNil(scene.putDown())
    }

    func testElArchivoArrastradoSeHaceSitioYSeCuelgaAhi() throws {
        let all = Array(fill(3).reversed())
        let scene = LineScene()
        scene.width = 1200
        scene.show(all)
        func wait() { for _ in 0..<150 { scene.advance(0.012) } }
        func x(_ garment: Garment) -> CGFloat? {
            stride(from: CGFloat(0), to: 1200, by: 2).first { scene.garment(at: CGPoint(x: $0, y: 90))?.garment == garment }
        }
        wait()
        let start = try all.map { try XCTUnwrap(x($0)) }
        let guest = Garment(.file, title: "informe.pdf")
        scene.invite(guest, count: 1, at: 600)
        scene.carry(to: start[1] + 190)   // pasa por encima de la del medio, a su derecha
        wait()
        XCTAssertEqual(scene.guest, guest)
        XCTAssertLessThan(try XCTUnwrap(x(all[1])), start[1] - 20, "se aparta")
        XCTAssertNil(scene.garment(at: CGPoint(x: start[1] + 190, y: 90)), "aún no cuelga")

        // Lo que llega mientras tanto no la quita de en medio.
        scene.show(all + [Garment(.note, text: "otra")])
        XCTAssertEqual(scene.guest, guest)
        scene.show(all)

        XCTAssertEqual(scene.settleGuest(), .before(all[2]))
        wait()
        XCTAssertEqual(scene.guest, guest, "espera a que se elija")
        let hung = Garment(.file, title: "informe.pdf")
        scene.welcome(hung)
        line.hang(hung, at: .before(all[2]))
        XCTAssertEqual(line.inOrder(), [all[0], all[1], hung, all[2]])
        scene.show(line.inOrder())
        XCTAssertNil(scene.guest)
        wait()
        XCTAssertNotNil(x(hung))

        // Si se va sin soltarlo, todo vuelve a su sitio.
        line.takeDown([hung])
        scene.show(line.inOrder())
        scene.invite(guest, count: 2, at: 1100)
        wait()
        scene.dismissGuest(guest)
        wait()
        XCTAssertNil(scene.guest)
        for (garment, place) in zip(all, start) { XCTAssertEqual(try XCTUnwrap(x(garment)), place, accuracy: 6) }
    }

    func testVariosArchivosSeCuelganEnOrdenDondeSeSueltan() throws {
        let all = Array(fill(2).reversed())
        let files = try ["a.txt", "b.txt", "c.txt"].map { name -> URL in
            let file = folder.appendingPathComponent(name)
            try Data(name.utf8).write(to: file)
            return file
        }
        drop(files, as: .copy, at: .before(all[1]))
        XCTAssertEqual(titles, ["g1", "a.txt", "b.txt", "c.txt", "g0"])
        drop([files[0]], as: .copy, at: .last)
        XCTAssertEqual(titles.count, 6)
        XCTAssertEqual(titles.first, "g1")
        XCTAssertTrue(titles.last != "g0", "va detrás de todas")
    }

    func testLasFotosDelMovilSalenDerechas() throws {
        let data = NSMutableData()
        let target = try XCTUnwrap(CGImageDestinationCreateWithData(data, "public.jpeg" as CFString, 1, nil))
        CGImageDestinationAddImage(target, snip(), [kCGImagePropertyOrientation: 6] as CFDictionary)
        XCTAssertTrue(CGImageDestinationFinalize(target))
        let photo = try XCTUnwrap(Pictures.decode(data as Data))
        XCTAssertEqual([photo.width, photo.height], [200, 320])
    }

    func testLosArchivosSonHojasYLasCapturasTela() throws {
        let photo = folder.appendingPathComponent("foto.png"), report = folder.appendingPathComponent("informe.txt")
        try XCTUnwrap(Pictures.encode(snip())).write(to: photo)
        try Data(String(repeating: "hola\n", count: 40).utf8).write(to: report)
        intake.picture(try XCTUnwrap(Pictures.encode(snip(1))))
        drop([photo, report], as: .shortcut)
        let hung = line.inOrder()
        XCTAssertEqual(hung.map(\.isPaper), [true, true, false])
        XCTAssertLessThan(GarmentArt.cloth(hung[0]).width, GarmentArt.cloth(hung[2]).width)
        for garment in hung { garment.pinned = true }
        let storage = Storage(folder: folder.appendingPathComponent("datos"))
        storage.saveHung(hung)
        XCTAssertEqual(storage.loadHung().map(\.isPaper), [true, true, false])

        let seen = expectation(description: "primera página")
        PagePreview.make(for: report) { page in
            XCTAssertGreaterThan(page.height, 100)
            seen.fulfill()
        }
        wait(for: [seen], timeout: 15)
    }

    // MARK: Utilidades

    /// - Returns: los que no se han podido mover o copiar.
    @discardableResult
    private func drop(_ files: [URL], as way: Intake.Drop, at spot: Clothesline.Spot = .first) -> [URL] {
        let done = expectation(description: "archivos en su sitio")
        var failed: [URL] = []
        intake.drop(files, as: way, at: spot) {
            failed = $0
            done.fulfill()
        }
        wait(for: [done], timeout: 5)
        return failed
    }

    private var titles: [String] { line.inOrder().map(\.title) }

    @discardableResult
    private func fill(_ count: Int) -> [Garment] {
        let new = (0..<count).map { Garment(.note, title: "g\($0)", text: "g\($0)") }
        new.forEach { line.hang($0) }
        return new
    }

    /// Imagen de prueba; la variante cambia un único píxel.
    private func snip(_ variant: Int = 0) -> CGImage {
        let width = 320, height = 200
        var pixels = (0..<width * height * 4).map { $0 % 4 == 3 ? UInt8(255) : UInt8(truncatingIfNeeded: $0 * 7 / 13) }
        pixels[(77 * width + 31) * 4] = UInt8(200 + variant)
        return CGImage(width: width, height: height, bitsPerComponent: 8, bitsPerPixel: 32, bytesPerRow: width * 4,
                       space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGBitmapInfo(rawValue: CGImageAlphaInfo.noneSkipLast.rawValue),
                       provider: CGDataProvider(data: Data(pixels) as CFData)!, decode: nil, shouldInterpolate: false, intent: .defaultIntent)!
    }
}
