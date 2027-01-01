import AppKit
import XCTest
@testable import CordaKit

/// Los gestos que graba cada uno: entenderlos, encadenarlos, guardarlos y elegir qué hacen.
final class GestureTests: XCTestCase {
    /// Una mano sobre un trackpad de 130 × 80 mm, a cien fotogramas por segundo.
    private struct Hand {
        var reader = StepReader()
        var time = 10.0
        var events: [StepReader.Event] = []

        private static let offsets = [(0.0, 0.0), (16.0, 5.0), (32.0, 3.0), (47.0, -6.0), (-14.0, -12.0)]

        /// - Parameters:
        ///   - route: por dónde va el primer dedo; los demás lo acompañan.
        ///   - spread: cuánto se separan al final, de 1 en adelante, o se juntan, de 1 hacia abajo.
        mutating func move(_ fingers: Int, _ route: [(Double, Double)], lasting: Double, spread: Double = 1, palm: Bool = false) {
            let frames = max(3, Int(lasting * 100))
            for frame in 0...frames {
                let part = Double(frame) / Double(frames) * Double(route.count - 1), leg = min(Int(part), max(0, route.count - 2))
                let from = route[leg], to = route[min(leg + 1, route.count - 1)], along = part - Double(leg)
                let x = from.0 + (to.0 - from.0) * along, y = from.1 + (to.1 - from.1) * along
                let scale = 1 + (spread - 1) * Double(frame) / Double(frames)
                // No se apoyan ni se levantan todos a la vez, y tiemblan un poco.
                let down = min(fingers, 1 + frame, 1 + frames - frame)
                let center = (16.0, 0.0)
                feed(Self.offsets.prefix(down).enumerated().map { index, offset in
                    Touch(id: Int32(index), x: x + center.0 + (offset.0 - center.0) * scale + 0.15 * sin(time * 90 + Double(index)), y: y + offset.1 * scale, size: palm && index == 0 ? 30 : index == 4 ? 17 : 8)
                })
            }
            feed([])
        }

        mutating func feed(_ touches: [Touch]) {
            time += 0.01
            events += reader.feed(touches, at: time)
        }

        mutating func tap(_ fingers: Int) { move(fingers, [(40, 40)], lasting: 0.12) }

        /// Lo entendido desde la última vez.
        mutating func said() -> [String] {
            defer { events = [] }
            return events.compactMap {
                switch $0 {
                case .began: return nil
                case .step(let step): return step.code
                case .other: return "otra cosa"
                case .unclear: return "?"
                }
            }
        }
    }

    private static func circle(_ sign: Double, turn: Double = 1) -> [(Double, Double)] {
        (0...24).map { let angle = sign * Double($0) / 24 * 2 * .pi * turn; return (45 + 14 * cos(angle), 40 + 14 * sin(angle)) }
    }

    func testCadaGestoSeEntiende() {
        var hand = Hand()
        for fingers in 3...5 {
            hand.tap(fingers)
            XCTAssertEqual(hand.said(), ["\(fingers):tap"])
            hand.move(fingers, [(40, 40)], lasting: 0.9)
            XCTAssertEqual(hand.said(), ["\(fingers):hold"])
            hand.move(fingers, [(40, 60), (40, 25)], lasting: 0.3)
            XCTAssertEqual(hand.said(), ["\(fingers):D"])
            hand.move(fingers, [(30, 40), (62, 44)], lasting: 0.3)
            XCTAssertEqual(hand.said(), ["\(fingers):R"], "un poco torcido también vale")
            hand.move(fingers, [(40, 62), (40, 30), (70, 30)], lasting: 0.6)
            XCTAssertEqual(hand.said(), ["\(fingers):DR"])
            hand.move(fingers, [(40, 30), (40, 60), (40, 30)], lasting: 0.6)
            XCTAssertEqual(hand.said(), ["\(fingers):UD"])
            hand.move(fingers, Self.circle(1), lasting: 0.8)
            XCTAssertEqual(hand.said(), ["\(fingers):ccw"])
            hand.move(fingers, Self.circle(-1), lasting: 0.8)
            XCTAssertEqual(hand.said(), ["\(fingers):cw"])
            hand.move(fingers, [(40, 40)], lasting: 0.5, spread: 2.2)
            XCTAssertEqual(hand.said(), ["\(fingers):spread"])
            hand.move(fingers, [(40, 40)], lasting: 0.5, spread: 0.3)
            XCTAssertEqual(hand.said(), ["\(fingers):pinch"])
        }
    }

    func testUsarElTrackpadConNormalidadNoEsUnGesto() {
        var hand = Hand()
        hand.tap(1)
        hand.move(1, [(20, 20), (80, 60)], lasting: 0.5)
        hand.tap(2)
        hand.move(2, [(40, 60), (40, 20)], lasting: 0.4)
        hand.move(2, Self.circle(1), lasting: 1)
        XCTAssertEqual(Set(hand.said()), ["otra cosa"])
        hand.move(4, [(40, 40)], lasting: 0.12, palm: true)
        XCTAssertEqual(hand.said(), ["?"], "con la palma apoyada no cuenta")
        hand.move(3, [(40, 40)], lasting: 0.47)
        XCTAssertEqual(hand.said(), ["?"], "ni toque ni mantener")
        hand.move(3, [(20, 20), (50, 50)], lasting: 0.3)
        XCTAssertEqual(hand.said(), ["?"], "en diagonal no está claro")
        hand.reader.isBusy = { true }
        hand.tap(4)
        XCTAssertEqual(hand.said(), ["?"], "escribiendo o con un botón pulsado, tampoco")
    }

    /// Mientras solo hay uno o dos dedos se dice enseguida, para no dejar esperando a un gesto ya hecho.
    func testEnseguidaSeSabeQueNoEsUnGesto() {
        var hand = Hand()
        for _ in 0..<14 { hand.feed([Touch(id: 1, x: 40, y: 40)]) }
        XCTAssertEqual(hand.said(), ["otra cosa"])
        for _ in 0..<50 { hand.feed([Touch(id: 1, x: 40, y: 40)]) }
        hand.feed([])
        XCTAssertEqual(hand.said(), [], "y una sola vez")
    }

    private func steps(_ codes: String) -> [GestureStep] { codes.split(separator: " ").compactMap { GestureStep(code: String($0)) } }

    func testCadenas() {
        let tap = steps("4:tap")[0], down = steps("3:D")[0], other = steps("5:hold")[0]
        var chain = GestureChain([steps("4:tap"), steps("4:tap 4:tap"), steps("4:tap 3:D"), steps("5:hold 3:D")])
        XCTAssertEqual(chain.add(tap), .wait, "podría ser el doble")
        XCTAssertEqual(chain.settle(), .found(0))
        XCTAssertEqual(chain.settle(), .none)
        XCTAssertEqual(chain.add(tap), .wait)
        XCTAssertEqual(chain.add(tap), .found(1), "nada más largo: no hay que esperar")
        XCTAssertEqual(chain.add(tap), .wait)
        XCTAssertEqual(chain.add(down), .found(2))
        XCTAssertEqual(chain.add(down), .none)
        XCTAssertEqual(chain.add(other), .wait)
        XCTAssertEqual(chain.settle(), .none, "a medias no es nada")
        XCTAssertEqual(chain.add(other), .wait)
        XCTAssertEqual(chain.add(tap), .wait, "lo de antes no encajaba, pero esto empieza otro")
        XCTAssertEqual(chain.add(down), .found(2))
    }

    func testGrabarPideRepetirlo() {
        var recorder = GestureRecorder()
        XCTAssertEqual(recorder.settle(), .nothing)
        steps("4:tap 4:tap").forEach { recorder.add($0) }
        XCTAssertEqual(recorder.settle(), .heard)
        recorder.add(steps("4:tap")[0])
        XCTAssertEqual(recorder.settle(), .different)
        XCTAssertEqual(recorder.stage, .first)
        XCTAssertEqual(recorder.steps, [])
        for _ in 0..<2 {
            steps("4:tap 3:DR").forEach { recorder.add($0) }
            _ = recorder.settle()
        }
        XCTAssertEqual(recorder.stage, .done)
        XCTAssertEqual(recorder.steps, steps("4:tap 3:DR"))
        recorder.add(steps("4:tap")[0])
        XCTAssertEqual(recorder.settle(), .nothing, "ya grabado, no cambia solo")
        var long = GestureRecorder()
        for _ in 0..<9 { long.add(steps("3:tap")[0]) }
        XCTAssertEqual(long.attempt.count, GestureRecorder.longest)
    }

    func testSeGuardanYLoDesconocidoNoEstropeaElResto() throws {
        var settings = Settings()
        settings.gestures.save(CustomGesture(steps: steps("4:tap 4:tap"), action: .showDesktop))
        settings.gestures.save(CustomGesture(steps: steps("3:DR 5:hold 3:cw 4:spread"), action: .openWeb, detail: "https://example.com", enabled: false))
        let data = try JSONEncoder().encode(settings)
        XCTAssertEqual(try JSONDecoder().decode(Settings.self, from: data), settings)
        XCTAssertEqual(settings.gestures.active.count, 1)

        let future = try XCTUnwrap(String(data: data, encoding: .utf8)).replacingOccurrences(of: "showDesktop", with: "volar")
        XCTAssertEqual(try JSONDecoder().decode(Settings.self, from: Data(future.utf8)).gestures.all, [settings.gestures.all[1]])
        XCTAssertEqual(try JSONDecoder().decode(Settings.self, from: Data("{}".utf8)).gestures.all, [])
        XCTAssertNil(GestureStep(code: "2:tap"))
        XCTAssertNil(GestureStep(code: "3:DX"))

        // El mismo gesto no puede hacer dos cosas.
        settings.gestures.save(CustomGesture(steps: steps("4:tap 4:tap"), action: .wifi))
        XCTAssertEqual(settings.gestures.all.map(\.action), [.openWeb, .wifi])
        var changed = settings.gestures.all[0]
        changed.action = .darkMode
        settings.gestures.save(changed)
        XCTAssertEqual(settings.gestures.all.map(\.action), [.darkMode, .wifi])
    }

    func testAvisaSiChocaConMacOS() {
        let mine: [String: Int] = ["TrackpadThreeFingerTapGesture": 0, "TrackpadThreeFingerHorizSwipeGesture": 2, "TrackpadFourFingerVertSwipeGesture": 2,
                                   "TrackpadThreeFingerVertSwipeGesture": 0, "TrackpadFourFingerPinchGesture": 2, "TrackpadThreeFingerDrag": 0]
        func clash(_ codes: String) -> Bool { SystemGestures.clash(steps(codes)) { mine[$0] } }
        XCTAssertFalse(clash("3:tap 4:tap 5:tap 4:hold"))
        XCTAssertTrue(clash("4:tap 4:D"))
        XCTAssertFalse(clash("3:DR"), "en este Mac, hacia abajo con tres no hace nada")
        XCTAssertTrue(clash("3:RD"))
        XCTAssertTrue(clash("4:pinch"))
        XCTAssertFalse(clash("3:pinch"))
        XCTAssertTrue(SystemGestures.clash(steps("3:tap")) { _ in 2 })
    }

    func testTodasLasFuncionesSePuedenElegir() {
        defer { Language.chosen = nil }
        let listed = GestureAction.groups.flatMap(\.actions)
        XCTAssertEqual(listed.count, GestureAction.allCases.count)
        XCTAssertEqual(Set(listed), Set(GestureAction.allCases))
        XCTAssertGreaterThan(listed.count, 20)
        for language in Language.allCases {
            Language.chosen = language
            XCTAssertEqual(Set(listed.map(\.title)).count, listed.count, "sin repetir nombres")
        }
        XCTAssertEqual(CustomGesture.webAddress(" example.com/a ")?.absoluteString, "https://example.com/a")
        XCTAssertEqual(CustomGesture.webAddress("http://localhost:8080")?.absoluteString, "http://localhost:8080")
        for bad in ["", "hola", "file:///etc/hosts", "javascript:alert(1)", "dos palabras.com"] { XCTAssertNil(CustomGesture.webAddress(bad), bad) }
        XCTAssertEqual(GestureRunner.hex(NSColor(srgbRed: 1, green: 0.5, blue: 0, alpha: 1)), "#FF8000")
    }

    /// Del dedo a la ventana y de la ventana a los ajustes.
    @MainActor
    func testLaVentanaGrabaYGuarda() throws {
        _ = NSApplication.shared
        var listening: [Bool] = [], saved: CustomGesture?
        let window = GestureWindow(nil, known: [])
        window.onListen = { listening.append($0) }
        window.onSave = { saved = $0 }
        window.show()
        let panel = try XCTUnwrap(NSApp.windows.first { $0.delegate === window })
        func views(_ view: NSView) -> [NSView] { [view] + view.subviews.flatMap(views) }
        let all = try views(XCTUnwrap(panel.contentView))
        let menu = try XCTUnwrap(all.compactMap { $0 as? NSPopUpButton }.first { $0.itemArray.contains { $0.representedObject as? String == "showDesktop" } })
        let save = try XCTUnwrap(all.compactMap { $0 as? NSButton }.first { $0.keyEquivalent == "\r" })
        func wait(_ seconds: Double) { RunLoop.main.run(until: Date() + seconds) }
        func doIt() {
            for _ in 0..<2 {
                window.handle(.gesture(.began))
                window.handle(.fingers([Touch(id: 1, x: 40, y: 40), Touch(id: 2, x: 60, y: 42), Touch(id: 3, x: 80, y: 40)], width: 130, height: 80))
                window.handle(.gesture(.step(GestureStep(fingers: 4, move: .tap))))
            }
            wait(GestureRecorder.pause + 0.2)
        }
        XCTAssertFalse(menu.isEnabled)
        doIt()
        XCTAssertEqual(window.recorder.stage, .again)
        doIt()
        XCTAssertEqual(window.recorder.stage, .done)
        XCTAssertEqual(listening, [true, false], "grabado, deja de escuchar")
        XCTAssertTrue(menu.isEnabled)
        XCTAssertFalse(save.isEnabled, "falta elegir qué hace")
        func pick(_ action: GestureAction) {
            menu.select(menu.itemArray.first { $0.representedObject as? String == action.rawValue })
            _ = menu.target?.perform(menu.action)
        }
        pick(.openWeb)
        XCTAssertFalse(save.isEnabled, "falta la dirección")
        pick(.timer)
        XCTAssertTrue(save.isEnabled)
        _ = save.target?.perform(save.action)
        XCTAssertEqual(saved?.steps, steps("4:tap 4:tap"))
        XCTAssertEqual(saved?.action, .timer)
        XCTAssertEqual(saved?.detail, "5")
        XCTAssertFalse(panel.isVisible)
    }

    @MainActor
    func testElMenuApagaYBorra() throws {
        var gestures = CustomGestures([CustomGesture(steps: steps("4:tap"), action: .wifi), CustomGesture(steps: steps("5:tap"), action: .darkMode)])
        var edited: [CustomGesture?] = []
        func menu() throws -> NSMenu { try XCTUnwrap(GestureMenu(gestures: gestures.all, change: { $0(&gestures) }, edit: { edited.append($0) }).item().submenu) }
        func press(_ item: NSMenuItem?) { _ = item?.target?.perform(item?.action) }
        press(try menu().items.first)
        press(try menu().items[2].submenu?.items[1])
        XCTAssertEqual(edited.map { $0?.action }, [nil, .wifi])
        press(try menu().items[2].submenu?.items[0])
        XCTAssertEqual(gestures.active.map(\.action), [.darkMode])
        press(try menu().items[2].submenu?.items.last)
        XCTAssertEqual(gestures.all.map(\.action), [.darkMode])
    }
}
