import AppKit
import Carbon.HIToolbox
import XCTest
@testable import CordaKit

/// La cuerda de verdad, en su ventana, manejada con ratón y teclado.
@MainActor
final class LineControllerTests: XCTestCase {
    func testLaCruzSueltaLaPrendaCaeYDeshacerLaDevuelve() throws {
        let scene = try Stage(notes: 3)
        defer { scene.end() }
        let middle = scene.line.inOrder()[1]
        let before = scene.titles
        try scene.click(scene.spot(middle, on: .cross))
        XCTAssertEqual(scene.line.inOrder().count, 2)
        XCTAssertFalse(scene.line.inOrder().contains(middle))
        if !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion {
            XCTAssertTrue(scene.view.scene.hasGaps, "el hueco se queda abierto")
            XCTAssertEqual(scene.falling, 1)
            scene.wait(FallMotion.duration + 0.6)
            XCTAssertEqual(scene.falling, 0, "la prenda acaba de caer y su ventana se cierra")
        }
        XCTAssertTrue(scene.shortcut("z", kVK_ANSI_Z))
        XCTAssertEqual(scene.titles, before)
    }

    func testLaChinchetaFijaYQuitaLaCruz() throws {
        let scene = try Stage(notes: 3)   // n2 n1 n0
        defer { scene.end() }
        let middle = scene.line.inOrder()[1]
        try scene.click(scene.spot(middle, on: .pin))
        XCTAssertTrue(middle.pinned)
        XCTAssertEqual(scene.titles, ["n1", "n2", "n0"])
        XCTAssertNil(scene.copied, "no es un clic en la prenda")
        scene.wait(1.2)
        XCTAssertNil(scene.find(middle, .cross), "lo fijado no tiene cruz")
        scene.controller.takeDown(scene.line.loose)
        XCTAssertEqual(scene.titles, ["n1"])
        try scene.click(scene.spot(middle, on: .pin))
        XCTAssertFalse(middle.pinned)
        _ = try scene.spot(middle, on: .cross)
    }

    func testDosDedosDesplazanLaCuerda() throws {
        let scene = try Stage(notes: 30)
        defer { scene.end() }
        XCTAssertTrue(scene.view.scene.isLong)
        XCTAssertEqual(scene.view.scene.offset, 0, accuracy: 1, "lo último que llega queda a la vista")
        scene.swipe(200, 0)
        XCTAssertEqual(scene.view.scene.offset, 200 * 5, accuracy: 1)
        scene.swipe(0, 90)
        XCTAssertEqual(scene.view.scene.offset, 1000, accuracy: 1, "arriba y abajo no es para la cuerda")
        scene.swipe(-200, 10)
        scene.wait(0.6)
        XCTAssertEqual(scene.view.scene.offset, 0, accuracy: 1)

        // Entre dos prendas también se agarra: si no, los dedos moverían la ventana de detrás.
        let gap = try XCTUnwrap(stride(from: CGFloat(200), to: 1000, by: 1).first { scene.view.scene.garment(at: NSPoint(x: $0, y: 90)) == nil })
        let place = scene.panel.convertPoint(toScreen: scene.view.convert(NSPoint(x: gap + 8, y: 90), to: nil))
        XCTAssertEqual(NSWindow.windowNumber(at: place, belowWindowWithWindowNumber: 0), scene.panel.windowNumber)

        for _ in 0..<20 { scene.key(kVK_RightArrow) }
        scene.wait(1)
        XCTAssertGreaterThan(scene.view.scene.offset, 1000, "con las flechas la cuerda acompaña")
        scene.key(kVK_Return)
        XCTAssertEqual(scene.copied, "n10")
    }

    func testTeclado() throws {
        let scene = try Stage(notes: 4)   // n3 n2 n1 n0
        defer { scene.end() }
        XCTAssertTrue(scene.shortcut("2", kVK_ANSI_2))
        XCTAssertEqual(scene.copied, "n2")
        scene.key(kVK_RightArrow)
        scene.key(kVK_RightArrow)
        scene.key(kVK_RightArrow)
        scene.key(kVK_Return)
        XCTAssertEqual(scene.copied, "n1")
        scene.key(kVK_Delete)
        XCTAssertEqual(scene.titles, ["n3", "n2", "n0"])
        scene.key(kVK_Escape)
        XCTAssertFalse(scene.controller.isOpen)
        scene.wait(0.8)
        XCTAssertFalse(scene.panel.isVisible)
    }

    func testClicCopiaYArrastrarCambiaDeSitio() throws {
        let scene = try Stage(notes: 3)   // n2 n1 n0
        defer { scene.end() }
        let all = scene.line.inOrder()
        try scene.click(scene.spot(all[2]))
        XCTAssertEqual(scene.copied, "n0")

        let from = try scene.spot(all[0]), to = try scene.spot(all[2])
        scene.mouse(.leftMouseDown, from)
        for step in 1...10 {
            scene.mouse(.leftMouseDragged, NSPoint(x: from.x + (to.x + 40 - from.x) * CGFloat(step) / 10, y: from.y))
        }
        scene.mouse(.leftMouseUp, NSPoint(x: to.x + 40, y: from.y))
        XCTAssertEqual(scene.titles, ["n1", "n0", "n2"])
        XCTAssertEqual(scene.copied, "n0", "mover no copia")
        XCTAssertTrue(scene.shortcut("z", kVK_ANSI_Z))
        XCTAssertEqual(scene.titles, ["n2", "n1", "n0"])
    }

    func testBuscarYCopiarElPrimerResultado() throws {
        let scene = try Stage(notes: 3)
        defer { scene.end() }
        scene.controller.open(search: true, onPurpose: true)
        let field = try XCTUnwrap(scene.panel.contentView?.subviews.first?.subviews.compactMap { $0 as? NSSearchField }.first)
        field.stringValue = "N1"
        scene.controller.controlTextDidChange(Notification(name: NSControl.textDidChangeNotification, object: field))
        XCTAssertTrue(scene.controller.control(field, textView: NSTextView(), doCommandBy: #selector(NSResponder.insertNewline(_:))))
        XCTAssertEqual(scene.copied, "n1")
    }

    func testDescolgarUnOriginalPreguntaAntes() throws {
        let folder = FileManager.default.temporaryDirectory.appendingPathComponent("CordaTests-" + UUID().uuidString, isDirectory: true)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: folder) }
        let origin = folder.appendingPathComponent("informe.txt")
        try Data("hola".utf8).write(to: origin)
        let vault = FileVault(folder: folder.appendingPathComponent("archivos"))
        let scene = try Stage(notes: 1, vault: vault)
        defer { scene.end() }
        let garment = Garment(.file, title: "informe.txt")
        let kept = try vault.keep(origin, moving: true)
        garment.file = kept
        garment.kept = true
        garment.origin = origin
        scene.controller.hang(garment)
        scene.wait(0.5)

        var asked = 0
        var answer = LineController.OriginalsChoice.cancel
        scene.controller.askAboutOriginals = { originals in
            XCTAssertEqual(originals, [garment])
            asked += 1
            return answer
        }
        try scene.click(scene.spot(garment, on: .cross))
        XCTAssertEqual(asked, 1)
        XCTAssertTrue(scene.line.inOrder().contains(garment), "cancelar no toca nada")
        XCTAssertTrue(FileManager.default.fileExists(atPath: kept.path))

        answer = .trash
        try scene.click(scene.spot(garment, on: .cross))
        XCTAssertFalse(scene.line.inOrder().contains(garment))
        XCTAssertFalse(FileManager.default.fileExists(atPath: kept.path))
        XCTAssertTrue(scene.shortcut("z", kVK_ANSI_Z))
        XCTAssertTrue(scene.line.inOrder().contains(garment))
        XCTAssertEqual(try String(contentsOf: kept, encoding: .utf8), "hola", "deshacer lo saca de la papelera")

        answer = .giveBack
        scene.wait(0.5)
        try scene.click(scene.spot(garment, on: .cross))
        XCTAssertFalse(scene.line.inOrder().contains(garment))
        XCTAssertEqual(try String(contentsOf: origin, encoding: .utf8), "hola")

        // Con el resto de prendas no se pregunta.
        scene.controller.takeDown(scene.line.inOrder())
        XCTAssertEqual(asked, 3)
    }

    func testArrastrarUnArchivoYElegirEnElMenu() throws {
        let folder = FileManager.default.temporaryDirectory.appendingPathComponent("CordaTests-" + UUID().uuidString, isDirectory: true)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: folder) }
        let file = folder.appendingPathComponent("informe.txt")
        try Data("hola".utf8).write(to: file)
        let vault = FileVault(folder: folder.appendingPathComponent("archivos"))
        let scene = try Stage(notes: 2, vault: vault)   // n1 n0
        defer { scene.end() }
        let intake = Intake(line: scene.line, folder: folder, vault: vault) { Settings() }
        intake.onArrival = { scene.controller.hang($0, at: $1) }
        scene.controller.onDrop = { intake.drop($0, as: $1, at: $2, then: $3) }
        var choice: Int?
        scene.controller.showDropMenu = { menu, _, _ in
            guard let choice else { return false }
            menu.performActionForItem(at: choice)
            return true
        }
        let drag = Drag(file, over: scene.view)
        defer { drag.draggingPasteboard.releaseGlobally() }

        // Pasa de largo.
        XCTAssertEqual(scene.view.draggingEntered(drag), .copy)
        XCTAssertNotNil(scene.view.scene.guest)
        scene.view.draggingExited(drag)
        XCTAssertNil(scene.view.scene.guest)

        // Se suelta entre las dos y se cierra el menú sin elegir.
        func dropInTheMiddle() {
            _ = scene.view.draggingEntered(drag)
            drag.x = scene.view.bounds.width / 2
            XCTAssertEqual(scene.view.draggingUpdated(drag), .copy)
            XCTAssertTrue(scene.view.performDragOperation(drag))
            scene.view.draggingEnded(drag)
            XCTAssertNotNil(scene.view.scene.guest, "la hoja espera a que se elija")
            scene.wait(1)
            XCTAssertNil(scene.view.scene.guest)
        }
        dropInTheMiddle()
        XCTAssertEqual(scene.titles, ["n1", "n0"])

        choice = 4   // hacer una copia
        dropInTheMiddle()
        XCTAssertEqual(scene.titles, ["n1", "informe.txt", "n0"])
        XCTAssertTrue(scene.line.inOrder()[1].kept)
        XCTAssertTrue(FileManager.default.fileExists(atPath: file.path))
    }

    /// Un archivo que llega arrastrado desde otra aplicación.
    @MainActor
    private final class Drag: NSObject, NSDraggingInfo {
        let draggingPasteboard = NSPasteboard(name: .init("corda.pruebas." + UUID().uuidString))
        let view: NSView
        var x: CGFloat = 40

        init(_ file: URL, over view: NSView) {
            self.view = view
            super.init()
            draggingPasteboard.clearContents()
            draggingPasteboard.writeObjects([file as NSURL])
        }

        var draggingLocation: NSPoint { view.convert(NSPoint(x: x, y: 90), to: nil) }
        var draggingDestinationWindow: NSWindow? { view.window }
        var draggingSourceOperationMask: NSDragOperation { .copy }
        var draggedImageLocation: NSPoint { draggingLocation }
        var draggedImage: NSImage? { nil }
        var draggingSource: Any? { nil }
        var draggingSequenceNumber: Int { 1 }
        var draggingFormation: NSDraggingFormation = .default
        var animatesToDestination = false
        var numberOfValidItemsForDrop = 1
        var springLoadingHighlight: NSSpringLoadingHighlight { .none }
        func slideDraggedImage(to screenPoint: NSPoint) {}
        func resetSpringLoading() {}
        func enumerateDraggingItems(options: NSDraggingItemEnumerationOptions, for view: NSView?, classes: [AnyClass],
                                    searchOptions: [NSPasteboard.ReadingOptionKey: Any], using block: (NSDraggingItem, Int, UnsafeMutablePointer<ObjCBool>) -> Void) {}
    }

    func testTirarDesdeElTrackpad() throws {
        let scene = try Stage(notes: 2)
        defer { scene.end() }
        scene.controller.isCovered = { _ in true }
        scene.controller.pull(down: false)
        XCTAssertFalse(scene.controller.isOpen)
        scene.wait(0.8)
        XCTAssertFalse(scene.panel.isVisible)
        scene.controller.open(onPurpose: false)
        XCTAssertFalse(scene.controller.isOpen, "a pantalla completa no baja al acercar el puntero")

        scene.controller.pull(down: true)
        XCTAssertTrue(scene.controller.isOpen, "con el gesto, sí")
        XCTAssertFalse(scene.panel.isKeyWindow, "sin quitarle el teclado a nadie")
        scene.wait(1.2)
        XCTAssertTrue(scene.panel.isVisible)
        XCTAssertTrue(scene.controller.isOpen, "y se queda, aunque el puntero esté lejos")
        scene.controller.pull(down: true)
        XCTAssertTrue(scene.controller.isOpen)
        scene.controller.pull(down: false)
        scene.wait(0.8)
        XCTAssertFalse(scene.panel.isVisible)
        scene.controller.isCovered = { _ in false }
    }

    func testReconoceUnaAplicacionAPantallaCompleta() {
        let notched = CGRect(x: 0, y: 0, width: 1470, height: 956)
        XCTAssertTrue(LineController.fills(CGRect(x: 0, y: 33, width: 1470, height: 923), notched, notch: 32))
        XCTAssertFalse(LineController.fills(CGRect(x: 0, y: 34, width: 1470, height: 922), notched, notch: 32), "solo ampliada")
        let plain = CGRect(x: 0, y: 0, width: 1920, height: 1080)
        XCTAssertTrue(LineController.fills(plain, plain, notch: 0))
        XCTAssertFalse(LineController.fills(CGRect(x: 0, y: 25, width: 1920, height: 1055), plain, notch: 0))
    }

    /// Una cuerda abierta con unas cuantas notas y un portapapeles propio.
    @MainActor
    private final class Stage {
        let line = Clothesline()
        let board = NSPasteboard(name: .init("corda.pruebas." + UUID().uuidString))
        let controller: LineController
        let panel: OverlayPanel
        let view: LineView

        init(notes: Int, vault: FileVault = FileVault(folder: FileManager.default.temporaryDirectory.appendingPathComponent("cuerda-sin-usar"))) throws {
            _ = NSApplication.shared
            let known = NSApp.windows
            controller = LineController(line: line, clipboard: ClipboardInbox(board: board), vault: vault)
            controller.open(onPurpose: true)
            panel = try XCTUnwrap(NSApp.windows.compactMap { $0 as? OverlayPanel }.first { !known.contains($0) })
            view = try XCTUnwrap(panel.contentView?.subviews.first?.subviews.compactMap { $0 as? LineView }.first)
            for number in 0..<notes { controller.hang(Garment(.note, title: "n\(number)", text: "n\(number)")) }
            wait(1.5)   // baja la cuerda y las prendas se desenrollan
        }

        var titles: [String] { line.inOrder().map(\.title) }
        var copied: String? { board.string(forType: .string) }
        var falling: Int { NSApp.windows.filter { $0 is OverlayPanel && $0.isVisible && $0.ignoresMouseEvents }.count }

        func wait(_ seconds: TimeInterval) { RunLoop.main.run(until: Date() + seconds) }

        func end() {
            controller.close()
            wait(0.6)
            board.releaseGlobally()
        }

        /// Un punto de la prenda, o de su cruz, recorriendo la escena como haría el ratón.
        func spot(_ garment: Garment, on part: GarmentPart = .cloth) throws -> NSPoint {
            try XCTUnwrap(find(garment, part), "no se encuentra \(garment.title)")
        }

        func find(_ garment: Garment, _ part: GarmentPart) -> NSPoint? {
            for y in stride(from: CGFloat(40), to: 150, by: 4) {
                for x in stride(from: CGFloat(0), to: view.bounds.width, by: 4) {
                    if let hit = view.scene.garment(at: NSPoint(x: x, y: y)), hit.garment == garment, hit.part == part { return NSPoint(x: x + 2, y: y + 2) }
                }
            }
            return nil
        }

        func mouse(_ type: NSEvent.EventType, _ point: NSPoint) {
            guard let event = NSEvent.mouseEvent(with: type, location: view.convert(point, to: nil), modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime,
                                                 windowNumber: panel.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1) else { return }
            panel.sendEvent(event)
        }

        /// Cinco pasos de dos dedos; con el desplazamiento de fábrica de los eventos creados, al revés que los dedos.
        func swipe(_ x: Int32, _ y: Int32) {
            for (step, phase) in [Int64(1), 2, 2, 2, 2, 4].enumerated() {
                let last = step == 5
                guard let event = CGEvent(scrollWheelEvent2Source: nil, units: .pixel, wheelCount: 2, wheel1: last ? 0 : y, wheel2: last ? 0 : x, wheel3: 0) else { continue }
                event.setIntegerValueField(.scrollWheelEventIsContinuous, value: 1)
                event.setIntegerValueField(.scrollWheelEventScrollPhase, value: phase)
                if let event = NSEvent(cgEvent: event) { view.scrollWheel(with: event) }
            }
        }

        func click(_ point: NSPoint) {
            mouse(.leftMouseDown, point)
            mouse(.leftMouseUp, point)
        }

        private func press(_ code: Int, _ characters: String, _ flags: NSEvent.ModifierFlags) -> NSEvent {
            NSEvent.keyEvent(with: .keyDown, location: .zero, modifierFlags: flags, timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: panel.windowNumber,
                             context: nil, characters: characters, charactersIgnoringModifiers: characters, isARepeat: false, keyCode: UInt16(code))!
        }

        func key(_ code: Int) { panel.sendEvent(press(code, "", [])) }
        func shortcut(_ character: String, _ code: Int) -> Bool { panel.performKeyEquivalent(with: press(code, character, .command)) }
    }
}
